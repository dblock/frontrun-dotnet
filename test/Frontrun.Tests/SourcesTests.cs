using System.Reflection;
using System.Runtime.Loader;
using Frontrun.Core;

namespace Frontrun.Tests;

[Collection(nameof(LogCollection))]
public sealed class SourcesTests : IDisposable
{
    private readonly StringWriter _log = new();

    public SourcesTests()
    {
        Log.Reset();
        Log.Writer = _log;
    }

    public void Dispose()
    {
        Log.Writer = Console.Error;
        Log.Reset();
    }

    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "Sample.dll");

    private static string This([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;

    [Fact]
    public void FindsTheFilesOfMethodsAndClasses()
    {
        var sources = Sources.Load(typeof(SourcesTests).Assembly);
        Assert.Equal(This(), sources.File(typeof(SourcesTests).GetMethod(nameof(FindsTheFilesOfMethodsAndClasses))));
        Assert.Equal(This(), sources.File(typeof(SourcesTests)));
        Assert.Equal(This(), sources.File(typeof(Nested)));

        // An async method's lines are in its state machine, so its file is its class's.
        Assert.Equal(This(), sources.File(typeof(Nested).GetMethod(nameof(Nested.RunAsync))));
        Assert.Null(sources.File((MethodInfo?)null));
        Assert.Null(sources.File((Type?)null));
        Assert.Null(sources.File(typeof(object)));
        Assert.Null(sources.File(typeof(object).GetMethod(nameof(ToString))));
        Assert.Equal("", _log.ToString());
    }

    [Fact]
    public void FindsNoFilesWithoutSymbols()
    {
        var context = new AssemblyLoadContext(nameof(FindsNoFilesWithoutSymbols), isCollectible: true);
        try
        {
            // An assembly loaded from bytes has no location.
            var loaded = context.LoadFromStream(File.OpenRead(Sample));
            Assert.Null(Sources.Load(loaded).File(loaded.GetType("Sample.Shop")));

            // The runtime's assemblies have no symbols.
            Assert.Null(Sources.Load(typeof(object).Assembly).File(typeof(object)));
            Assert.Equal("", _log.ToString());
        }
        finally
        {
            context.Unload();
        }
    }

    [Fact]
    public void WarnsWhenSymbolsCannotBeRead()
    {
        var folder = Path.Combine(Path.GetTempPath(), "frontrun-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var context = new AssemblyLoadContext(nameof(WarnsWhenSymbolsCannotBeRead), isCollectible: true);
        try
        {
            var path = Path.Combine(folder, "Sample.dll");
            File.Copy(Sample, path);
            var loaded = context.LoadFromStream(new MemoryStream(File.ReadAllBytes(path)));
            File.WriteAllText(path, "not an assembly");
            var sources = Sources.Load(new Located(loaded, path));
            Assert.Null(sources.File(loaded.GetType("Sample.Shop")));
            Assert.StartsWith("frontrun: the sources of Sample could not be read: ", _log.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            context.Unload();
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>An assembly that reports another location, such as a file that changed after it loaded.</summary>
    private sealed class Located(Assembly assembly, string location) : Assembly
    {
        public override string Location => location;

        public override Module ManifestModule => assembly.ManifestModule;

        public override AssemblyName GetName() => assembly.GetName();
    }

    private static class Nested
    {
        public static async Task RunAsync() => await Task.Yield();
    }
}
