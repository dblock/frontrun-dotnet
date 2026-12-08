using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace Frontrun.Core;

/// <summary>Finds the source files of a test assembly's methods and classes from its portable PDB, for frameworks that do not report them.</summary>
internal sealed class Sources
{
    private readonly Module? _module;
    private readonly Dictionary<int, string> _methods = [];
    private readonly Dictionary<int, string> _types = [];

    private Sources(Module? module) => _module = module;

    /// <summary>Reads an assembly's PDB, next to it or embedded, or finds no sources when it has none.</summary>
    public static Sources Load(Assembly assembly)
    {
        var sources = new Sources(assembly.ManifestModule);
        try
        {
            sources.Read(assembly.Location);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or BadImageFormatException or InvalidOperationException)
        {
            Log.WarnOnce($"the sources of {assembly.GetName().Name} could not be read: {e.Message}");
        }

        return sources;
    }

    /// <summary>Gets the file of a method, or of its class when the method has no lines of its own, such as an async method.</summary>
    public string? File(MethodInfo? method) =>
        method is null || method.Module != _module ? null : _methods.GetValueOrDefault(method.MetadataToken) ?? File(method.DeclaringType);

    /// <summary>Gets the file of a class: the file of its first method with lines.</summary>
    public string? File(Type? type) => type is null || type.Module != _module ? null : _types.GetValueOrDefault(type.MetadataToken);

    private void Read(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        using var pe = new PEReader(System.IO.File.OpenRead(path));
        if (!pe.TryOpenAssociatedPortablePdb(path, pdbPath => System.IO.File.Exists(pdbPath) ? System.IO.File.OpenRead(pdbPath) : null, out var provider, out _) || provider is null)
        {
            return;
        }

        using (provider)
        {
            var pdb = provider.GetMetadataReader();
            var metadata = pe.GetMetadataReader();
            foreach (var handle in pdb.MethodDebugInformation)
            {
                var info = pdb.GetMethodDebugInformation(handle);

                // A method with no lines, such as an async method's stub, has no sequence points.
                if (info.SequencePointsBlob.IsNil)
                {
                    continue;
                }

                var file = pdb.GetString(pdb.GetDocument(info.GetSequencePoints().First().Document).Name);
                var method = handle.ToDefinitionHandle();
                _methods[MetadataTokens.GetToken(method)] = file;

                // A class's file also counts for the classes it is nested in, such as an async method's state machine.
                for (var type = metadata.GetMethodDefinition(method).GetDeclaringType(); !type.IsNil; type = metadata.GetTypeDefinition(type).GetDeclaringType())
                {
                    _types.TryAdd(MetadataTokens.GetToken(type), file);
                }
            }
        }
    }
}
