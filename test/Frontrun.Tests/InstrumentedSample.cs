using System.Reflection;
using System.Runtime.Loader;
using Frontrun.Build;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Frontrun.Tests;

/// <summary>An instrumented copy of the Sample fixture, loaded in its own load context.</summary>
internal sealed class InstrumentedSample : IDisposable
{
    public const string Shop = "test/Fixtures/Sample/Shop.cs";

    private readonly AssemblyLoadContext _context = new("Sample", isCollectible: true);
    private readonly Type _shop;

    public InstrumentedSample(bool embedded = false)
    {
        Folder = Path.Combine(Path.GetTempPath(), "frontrun-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Folder);
        Assembly = Copy(Folder, embedded);
        Skipped = Instrument(Assembly);
        using var assembly = File.OpenRead(Assembly);
        using var symbols = embedded ? null : File.OpenRead(Path.ChangeExtension(Assembly, ".pdb"));
        _shop = _context.LoadFromStream(assembly, symbols).GetType("Sample.Shop")!;
    }

    /// <summary>Gets the repository root, which holds Frontrun.slnx.</summary>
    public static string Root { get; } = FindRoot();

    public string Folder { get; }

    public string Assembly { get; }

    public string? Skipped { get; }

    public static string? Relative(string path) =>
        path.StartsWith(Root, StringComparison.Ordinal) ? Path.GetRelativePath(Root, path).Replace('\\', '/') : null;

    /// <summary>Copies the Sample assembly and its PDB, optionally embedding the PDB in the assembly.</summary>
    public static string Copy(string folder, bool embedded = false)
    {
        var source = typeof(Sample.Shop).Assembly.Location;
        var path = Path.Combine(folder, "Sample.dll");
        if (embedded)
        {
            using var assembly = AssemblyDefinition.ReadAssembly(source, new ReaderParameters { ReadSymbols = true, InMemory = true });
            assembly.Write(path, new WriterParameters { WriteSymbols = true, SymbolWriterProvider = new EmbeddedPortablePdbWriterProvider() });
        }
        else
        {
            File.Copy(source, path);
            File.Copy(Path.ChangeExtension(source, ".pdb"), Path.ChangeExtension(path, ".pdb"));
        }

        return path;
    }

    public static string? Instrument(string path) =>
        new Instrumenter(typeof(Coverage).Assembly.Location, [new(Root + Path.DirectorySeparatorChar, "/_/")]).Instrument(path);

    public object? Call(string name, params object?[] args)
    {
        return _shop.GetMethod(name)!.Invoke(null, BindingFlags.DoNotWrapExceptions, null, args, null);
    }

    public void Dispose()
    {
        _context.Unload();
        try
        {
            Directory.Delete(Folder, recursive: true);
        }
        catch (IOException)
        {
            // Windows may still hold the files.
        }
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "Frontrun.slnx")))
        {
            directory = directory.Parent!;
        }

        return Core.Git.RealPath(directory.FullName);
    }
}
