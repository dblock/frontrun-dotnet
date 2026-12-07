using Frontrun.Core;
using Mono.Cecil;

namespace Frontrun.Tests;

[Collection(nameof(LogCollection))]
public sealed class InstrumenterTests : IDisposable
{
    private readonly InstrumentedSample _sample = new();

    public void Dispose() => _sample.Dispose();

    private static int[] Lines(Action action)
    {
        var scope = Recorder.Begin();
        action();
        var lines = Recorder.End(scope, InstrumentedSample.Relative);
        return lines.GetValueOrDefault(InstrumentedSample.Shop, []);
    }

    [Fact]
    public void RecordsTheLinesThatRan()
    {
        Assert.Null(_sample.Skipped);
        var large = Lines(() => Assert.Equal(15m, _sample.Call("Discount", 150m)));
        Assert.Contains(9, large);
        Assert.Contains(11, large);
        Assert.DoesNotContain(14, large);
        var small = Lines(() => Assert.Equal(0m, _sample.Call("Discount", 50m)));
        Assert.Contains(9, small);
        Assert.Contains(14, small);
        Assert.DoesNotContain(11, small);
        Assert.True(Recorder.Instrumented);
    }

    [Fact]
    public void FollowsAwaitAndTaskRun()
    {
        var lines = Lines(() => Assert.Equal(2, ((Task<int>)_sample.Call("CountAsync", 2)!).GetAwaiter().GetResult()));
        Assert.Superset(new HashSet<int> { 21, 22, 24, 25, 28 }, lines.ToHashSet());
    }

    [Fact]
    public void KeepsExceptionHandlers()
    {
        var thrown = Lines(() => Assert.Equal("none", _sample.Call("Safe", [null])));
        Assert.Superset(new HashSet<int> { 35, 39, 43 }, thrown.ToHashSet());
        var trimmed = Lines(() => Assert.Equal("text", _sample.Call("Safe", " text ")));
        Assert.Contains(35, trimmed);
        Assert.DoesNotContain(39, trimmed);
    }

    [Fact]
    public void KeepsSwitches()
    {
        Assert.Equal("small", _sample.Call("Size", 1));
        Assert.Equal("medium", _sample.Call("Size", 50));
        Assert.Equal("large", _sample.Call("Size", 500));
    }

    [Fact]
    public void KeepsSwitchTables()
    {
        var lines = Lines(() => Assert.Equal("tuesday", _sample.Call("Day", 2)));
        Assert.Contains(71, lines);
        Assert.DoesNotContain(67, lines);
        Assert.Equal("later", _sample.Call("Day", 9));
    }

    [Fact]
    public void KeepsStackTraceLines()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _sample.Call("Throw"));
        Assert.Contains("Shop.cs:line 55", error.StackTrace, StringComparison.Ordinal);
    }

    [Fact]
    public void CreditsCodeOutsideTestsToRunningTests()
    {
        Recorder.TakeAmbient(InstrumentedSample.Relative);
        var lines = Lines(() =>
        {
            using (ExecutionContext.SuppressFlow())
            {
                Task.Run(() => _sample.Call("Size", 500)).Wait();
            }
        });
        Assert.Contains(51, lines);
        Assert.DoesNotContain(InstrumentedSample.Shop, Recorder.TakeAmbient(InstrumentedSample.Relative).Keys);
    }

    [Fact]
    public void KeepsCodeOutsideAnyTestAsAmbient()
    {
        Recorder.TakeAmbient(InstrumentedSample.Relative);
        _sample.Call("Size", 1);
        Assert.Contains(49, Recorder.TakeAmbient(InstrumentedSample.Relative)[InstrumentedSample.Shop]);
        Assert.Empty(Recorder.TakeAmbient(InstrumentedSample.Relative));
    }

    [Fact]
    public void LeavesOutFilesOutsideTheRepository()
    {
        var scope = Recorder.Begin();
        _sample.Call("Size", 1);
        Assert.Empty(Recorder.End(scope, _ => null));
    }

    [Fact]
    public void RewritesEmbeddedSymbols()
    {
        using var sample = new InstrumentedSample(embedded: true);
        Assert.Null(sample.Skipped);
        Assert.False(File.Exists(Path.ChangeExtension(sample.Assembly, ".pdb")));
        Assert.Contains("Shop.cs:line 55", Assert.Throws<InvalidOperationException>(() => sample.Call("Throw")).StackTrace, StringComparison.Ordinal);
    }

    [Fact]
    public void SkipsInstrumentedAssemblies()
    {
        Assert.Equal("it is already instrumented", InstrumentedSample.Instrument(_sample.Assembly));
    }

    [Fact]
    public void SkipsAssembliesWithoutSymbols()
    {
        var folder = Path.Combine(_sample.Folder, "plain");
        Directory.CreateDirectory(folder);
        var path = InstrumentedSample.Copy(folder);
        File.Delete(Path.ChangeExtension(path, ".pdb"));
        Assert.Equal("it has no portable PDB", InstrumentedSample.Instrument(path));
    }

    [Fact]
    public void SkipsTheRuntime()
    {
        Assert.Equal("it is the Frontrun runtime", InstrumentedSample.Instrument(Path.Combine(_sample.Folder, "Frontrun.dll")));
    }

    [Fact]
    public void RejectsAnotherRuntime()
    {
        var folder = Path.Combine(_sample.Folder, "other");
        Directory.CreateDirectory(folder);
        var path = InstrumentedSample.Copy(folder);
        var instrumenter = new Build.Instrumenter(typeof(Sample.Shop).Assembly.Location, []);
        var error = Assert.Throws<InvalidOperationException>(() => instrumenter.Instrument(path));
        Assert.EndsWith("has no Frontrun.Coverage.Register.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReplacesTheFilesInsteadOfWritingThroughThem()
    {
        var folder = Path.Combine(_sample.Folder, "copy");
        Directory.CreateDirectory(folder);
        var path = InstrumentedSample.Copy(folder);
        var link = Path.Combine(folder, "Linked.dll");
        HardLink(path, link);
        Assert.Null(InstrumentedSample.Instrument(path));
        using (var original = ModuleDefinition.ReadModule(link))
        {
            Assert.Null(original.GetType(Build.Instrumenter.ModuleType));
        }

        using var instrumented = ModuleDefinition.ReadModule(path);
        Assert.NotNull(instrumented.GetType(Build.Instrumenter.ModuleType));
        Assert.False(Directory.Exists(Path.Combine(folder, ".frontrun")));
    }

    // Links a file as an incremental build's copy can, with the system's command.
    private static void HardLink(string target, string link)
    {
        var start = OperatingSystem.IsWindows()
            ? new System.Diagnostics.ProcessStartInfo("cmd", ["/c", "mklink", "/H", link, target])
            : new System.Diagnostics.ProcessStartInfo("ln", [target, link]);
        start.RedirectStandardOutput = true;
        using var process = System.Diagnostics.Process.Start(start)!;
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    [Theory]
    [InlineData("C:\\repo\\A.cs")]
    [InlineData("/repo/\"quoted\".cs")]
    [InlineData("/repo/tab\t.cs")]
    [InlineData("/repo/é.cs")]
    public void QuotesPaths(string path)
    {
        using var json = System.Text.Json.JsonDocument.Parse(Build.Instrumenter.Points.Quote(path));
        Assert.Equal(path, json.RootElement.GetString());
    }

    [Theory]
    [InlineData("/_/src/A.cs", "/repo/src/A.cs")]
    [InlineData("/_/lib/src/B.cs", "/lib/src/B.cs")]
    [InlineData("/other/C.cs", "/other/C.cs")]
    public void MapsSourceRoots(string document, string expected)
    {
        var instrumenter = new Build.Instrumenter("", [new("/repo/", "/_/"), new("/lib/", "/_/lib/"), new("/empty/", "")]);
        Assert.Equal(expected, instrumenter.LocalPath(document).Replace('\\', '/'));
    }
}
