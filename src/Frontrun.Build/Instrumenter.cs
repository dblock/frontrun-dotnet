using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

namespace Frontrun.Build;

/// <summary>Puts a coverage probe at each sequence point of an assembly, and rewrites its PDB.</summary>
internal sealed class Instrumenter
{
    /// <summary>The type that each instrumented module gets, which registers the module with the runtime.</summary>
    public const string ModuleType = "<Frontrun>Module";

    private readonly string _runtime;
    private readonly IReadOnlyList<KeyValuePair<string, string>> _sourceRoots;

    /// <param name="runtime">The path of <c>Frontrun.dll</c>, whose <c>Frontrun.Coverage</c> the probes call.</param>
    /// <param name="sourceRoots">Local folders by the path they are mapped to in PDBs, such as <c>/_/</c>.</param>
    public Instrumenter(string runtime, IReadOnlyList<KeyValuePair<string, string>> sourceRoots)
    {
        _runtime = runtime;
        _sourceRoots = sourceRoots.OrderByDescending(root => root.Value.Length).ToList();
    }

    /// <summary>Instruments an assembly in place.</summary>
    /// <returns>Null when it was instrumented, or why it was skipped.</returns>
    public string? Instrument(string path)
    {
        if (string.Equals(Path.GetFileNameWithoutExtension(path), "Frontrun", StringComparison.OrdinalIgnoreCase))
        {
            return "it is the Frontrun runtime";
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(directory);
        var reading = new ReaderParameters
        {
            AssemblyResolver = resolver,
            InMemory = true,
            ReadSymbols = true,
            SymbolReaderProvider = new DefaultSymbolReaderProvider(throwIfNoSymbol: false),
        };

        using var assembly = AssemblyDefinition.ReadAssembly(path, reading);
        var module = assembly.MainModule;
        if (!module.HasSymbols)
        {
            return "it has no portable PDB";
        }

        if (module.GetType(ModuleType) is not null)
        {
            return "it is already instrumented";
        }

        var embedded = module.GetDebugHeader().Entries.Any(entry => entry.Directory.Type == ImageDebugType.EmbeddedPortablePdb);
        using var runtime = ModuleDefinition.ReadModule(_runtime, new ReaderParameters { InMemory = true });
        var points = new Points(this);
        var id = AddModuleType(module, module.ImportReference(RuntimeMethod(runtime, "Register")), out var setPoints);
        var hit = module.ImportReference(RuntimeMethod(runtime, "Hit"));
        foreach (var type in module.GetTypes().Where(type => type.Name != ModuleType).ToList())
        {
            foreach (var method in type.Methods.Where(method => method.HasBody && method.DebugInformation.HasSequencePoints))
            {
                Instrument(method, id, hit, points);
            }
        }

        setPoints.Operand = points.ToJson();
        Write(assembly, path, embedded);
        return null;
    }

    private static void Instrument(MethodDefinition method, FieldReference id, MethodReference hit, Points points)
    {
        var body = method.Body;
        var debug = method.DebugInformation;
        body.SimplifyMacros();
        var il = body.GetILProcessor();
        var byOffset = new Dictionary<int, Instruction>();
        foreach (var instruction in body.Instructions)
        {
            byOffset[instruction.Offset] = instruction;
        }

        var moved = new Dictionary<Instruction, Instruction>();
        var sequencePoints = new List<SequencePoint>();
        foreach (var point in debug.SequencePoints)
        {
            if (point.IsHidden || !byOffset.TryGetValue(point.Offset, out var target))
            {
                sequencePoints.Add(point);
                continue;
            }

            var first = il.Create(OpCodes.Ldsfld, id);
            il.InsertBefore(target, first);
            il.InsertBefore(target, il.Create(OpCodes.Ldc_I4, points.Add(point)));
            il.InsertBefore(target, il.Create(OpCodes.Call, hit));
            if (!moved.ContainsKey(target))
            {
                moved[target] = first;
            }

            sequencePoints.Add(new SequencePoint(first, point.Document)
            {
                StartLine = point.StartLine,
                StartColumn = point.StartColumn,
                EndLine = point.EndLine,
                EndColumn = point.EndColumn,
            });
        }

        Retarget(body, moved);
        debug.SequencePoints.Clear();
        foreach (var point in sequencePoints)
        {
            debug.SequencePoints.Add(point);
        }

        body.OptimizeMacros();
    }

    // Branches and exception handlers that pointed at an instruction now point at its probe.
    private static void Retarget(MethodBody body, Dictionary<Instruction, Instruction> moved)
    {
        Instruction Map(Instruction instruction) => instruction is not null && moved.TryGetValue(instruction, out var probe) ? probe : instruction!;

        foreach (var instruction in body.Instructions)
        {
            switch (instruction.Operand)
            {
                case Instruction target:
                    instruction.Operand = Map(target);
                    break;
                case Instruction[] targets:
                    instruction.Operand = targets.Select(Map).ToArray();
                    break;
            }
        }

        foreach (var handler in body.ExceptionHandlers)
        {
            handler.TryStart = Map(handler.TryStart);
            handler.TryEnd = Map(handler.TryEnd);
            handler.HandlerStart = Map(handler.HandlerStart);
            handler.HandlerEnd = Map(handler.HandlerEnd);
            handler.FilterStart = Map(handler.FilterStart);
        }
    }

    // Adds a static class whose Id field holds the module's number, assigned by Frontrun.Coverage.Register.
    private static FieldDefinition AddModuleType(ModuleDefinition module, MethodReference register, out Instruction setPoints)
    {
        var type = new TypeDefinition("", ModuleType, TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit | TypeAttributes.Class, module.TypeSystem.Object);
        var id = new FieldDefinition("Id", FieldAttributes.Assembly | FieldAttributes.Static | FieldAttributes.InitOnly, module.TypeSystem.Int32);
        type.Fields.Add(id);
        var constructor = new MethodDefinition(".cctor", MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
        var il = constructor.Body.GetILProcessor();
        setPoints = il.Create(OpCodes.Ldstr, "");
        il.Append(setPoints);
        il.Append(il.Create(OpCodes.Call, register));
        il.Append(il.Create(OpCodes.Stsfld, id));
        il.Append(il.Create(OpCodes.Ret));
        type.Methods.Add(constructor);
        module.Types.Add(type);
        return id;
    }

    private MethodDefinition RuntimeMethod(ModuleDefinition runtime, string name)
    {
        return runtime.GetType("Frontrun.Coverage")?.Methods.FirstOrDefault(method => method.Name == name)
            ?? throw new InvalidOperationException($"{_runtime} has no Frontrun.Coverage.{name}.");
    }

    // Writes next to the original, then replaces it, so that a hard link to the original is not changed.
    private static void Write(AssemblyDefinition assembly, string path, bool embedded)
    {
        var temporary = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, ".frontrun");
        Directory.CreateDirectory(temporary);
        try
        {
            var output = Path.Combine(temporary, Path.GetFileName(path));
            ISymbolWriterProvider symbols = embedded ? new EmbeddedPortablePdbWriterProvider() : new PortablePdbWriterProvider();
            assembly.Write(output, new WriterParameters { WriteSymbols = true, SymbolWriterProvider = symbols });
            Replace(output, path);
            if (!embedded)
            {
                Replace(Path.ChangeExtension(output, ".pdb"), Path.ChangeExtension(path, ".pdb"));
            }
        }
        finally
        {
            Directory.Delete(temporary, recursive: true);
        }
    }

    private static void Replace(string source, string destination)
    {
        File.Delete(destination);
        File.Move(source, destination);
    }

    /// <summary>Maps a PDB document path back to a local path.</summary>
    internal string LocalPath(string document)
    {
        foreach (var root in _sourceRoots)
        {
            if (root.Value.Length > 0 && document.StartsWith(root.Value, StringComparison.Ordinal))
            {
                return Path.Combine(root.Key, document.Substring(root.Value.Length));
            }
        }

        return document;
    }

    // The files and line ranges of a module's probes, which the runtime reads when the module registers.
    internal sealed class Points(Instrumenter instrumenter)
    {
        private readonly Dictionary<string, int> _files = new(StringComparer.Ordinal);
        private readonly List<string> _paths = [];
        private readonly List<int> _points = [];

        public int Add(SequencePoint point)
        {
            var path = instrumenter.LocalPath(point.Document.Url);
            if (!_files.TryGetValue(path, out var file))
            {
                _files[path] = file = _paths.Count;
                _paths.Add(path);
            }

            _points.Add(file);
            _points.Add(point.StartLine);
            _points.Add(Math.Max(point.StartLine, point.EndLine));
            return _points.Count / 3 - 1;
        }

        public string ToJson()
        {
            var json = new StringBuilder("{\"files\":[");
            json.Append(string.Join(",", _paths.Select(Quote)));
            json.Append("],\"points\":[");
            json.Append(string.Join(",", _points.Select(point => point.ToString(CultureInfo.InvariantCulture))));
            return json.Append("]}").ToString();
        }

        internal static string Quote(string text)
        {
            var quoted = new StringBuilder("\"");
            foreach (var c in text)
            {
                quoted.Append(c switch
                {
                    '"' => "\\\"",
                    '\\' => "\\\\",
                    < ' ' => "\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture),
                    _ => c.ToString(),
                });
            }

            return quoted.Append('"').ToString();
        }
    }
}
