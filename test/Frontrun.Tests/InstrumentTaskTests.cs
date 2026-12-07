using System.Collections;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Frontrun.Tests;

public sealed class InstrumentTaskTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "frontrun-tests", Guid.NewGuid().ToString("N"));
    private readonly Engine _engine = new();

    public InstrumentTaskTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private bool Execute(params string[] assemblies) => new Build.Instrument
    {
        BuildEngine = _engine,
        Assemblies = [.. assemblies.Select(path => new TaskItem(path))],
        Runtime = typeof(Coverage).Assembly.Location,
        SourceRoots = [new TaskItem(InstrumentedSample.Root + Path.DirectorySeparatorChar, new Dictionary<string, string> { ["MappedPath"] = "/_/" })],
    }.Execute();

    [Fact]
    public void InstrumentsAndSkipsAssemblies()
    {
        var path = InstrumentedSample.Copy(_folder);
        Assert.True(Execute(path, path));
        Assert.True(Execute(path));
        Assert.Equal([$"frontrun: instrumented {path}.", $"frontrun: skipped {path}, because it is already instrumented."], _engine.Messages);
        Assert.Empty(_engine.Warnings);
    }

    [Fact]
    public void WarnsInsteadOfFailingTheBuild()
    {
        var path = Path.Combine(_folder, "Missing.dll");
        Assert.True(Execute(path));
        var warning = Assert.Single(_engine.Warnings);
        Assert.Equal("FRONTRUN1", warning.Code);
        Assert.Equal(path, warning.File);
        Assert.StartsWith($"frontrun: could not instrument {path}: ", warning.Message, StringComparison.Ordinal);
    }

    private sealed class Engine : IBuildEngine
    {
        public List<string> Messages { get; } = [];

        public List<BuildWarningEventArgs> Warnings { get; } = [];

        public bool ContinueOnError => false;

        public int LineNumberOfTaskNode => 0;

        public int ColumnNumberOfTaskNode => 0;

        public string ProjectFileOfTaskNode => "";

        public bool BuildProjectFile(string projectFileName, string[] targetNames, IDictionary globalProperties, IDictionary targetOutputs) => false;

        public void LogCustomEvent(CustomBuildEventArgs e)
        {
        }

        public void LogErrorEvent(BuildErrorEventArgs e) => throw new InvalidOperationException(e.Message);

        public void LogMessageEvent(BuildMessageEventArgs e) => Messages.Add(e.Message!);

        public void LogWarningEvent(BuildWarningEventArgs e) => Warnings.Add(e);
    }
}
