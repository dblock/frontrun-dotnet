using Frontrun.Core;

namespace Frontrun.Tests;

[Collection(nameof(LogCollection))]
public sealed class RunTests : IDisposable
{
    private readonly TempRepo _repo = new();
    private readonly Settings _settings;
    private readonly StringWriter _log = new();

    public RunTests()
    {
        _repo.Write(".gitignore", "obj/\n").Write("A.cs", "a\n");
        _repo.Commit();
        _settings = new Settings(_repo.Root);
        Log.Reset();
        Log.Writer = _log;
    }

    public void Dispose()
    {
        Log.Writer = Console.Error;
        Log.Reset();
        _repo.Dispose();
    }

    private Run Run(Settings? settings = null, bool instrumented = true) => new(settings ?? _settings, "xunit", new Git(_repo.Root), () => instrumented);

    private static Dictionary<string, int[]> Lines() => new() { ["A.cs"] = [1] };

    [Fact]
    public void RecordsAFullPassingRun()
    {
        var run = Run();
        run.Start(full: true);
        Assert.True(run.Recording);
        run.Covered("T1", "T.cs", Lines());
        run.Result("T1", "T.cs", passed: true, duration: 0.5);
        run.Finish(complete: true, passed: true);

        var store = new Store(_settings.DataPath);
        Assert.Equal(_repo.Git("rev-parse", "HEAD").Trim(), store.Baseline!.Sha);
        Assert.Equal([1], store.Coverage!["T1"].Lines["A.cs"]);
        Assert.Equal([true], store.History["T1"].Passed);
        Assert.Equal("", _log.ToString());
    }

    [Fact]
    public void MergesCoverageRecordedMoreThanOnce()
    {
        var run = Run();
        run.Start(full: true);
        run.Covered("T1", "T.cs", new() { ["A.cs"] = [3, 1] });
        run.Covered("T1", null, new() { ["A.cs"] = [2, 3], ["B.cs"] = [4] });
        run.Finish(complete: true, passed: true);
        var coverage = new Store(_settings.DataPath).Coverage!["T1"];
        Assert.Equal("T.cs", coverage.File);
        Assert.Equal([1, 2, 3], coverage.Lines["A.cs"]);
        Assert.Equal([4], coverage.Lines["B.cs"]);
    }

    [Fact]
    public void RecordsResultsOnlyForPartialRuns()
    {
        var run = Run();
        run.Start(full: false);
        Assert.False(run.Recording);
        run.Covered("T1", "T.cs", Lines());
        run.Result("T1", "T.cs", passed: false, duration: 0.5);
        run.Finish(complete: false, passed: false);
        var store = new Store(_settings.DataPath);
        Assert.Null(store.Baseline);
        Assert.Equal([false], store.History["T1"].Passed);
    }

    [Fact]
    public void SkipsCoverageForFailingRuns()
    {
        var run = Run();
        run.Start(full: true);
        run.Result("T1", "T.cs", passed: false, duration: 0.5);
        run.Finish(complete: true, passed: false);
        Assert.Null(new Store(_settings.DataPath).Baseline);
    }

    [Fact]
    public void SkipsCoverageWhenHeadMoves()
    {
        var run = Run();
        run.Start(full: true);
        _repo.Commit("Move.");
        run.Finish(complete: true, passed: true);
        Assert.Null(new Store(_settings.DataPath).Baseline);
    }

    [Fact]
    public void SkipsCoverageForADirtyTree()
    {
        _repo.Write("A.cs", "changed\n");
        var run = Run();
        run.Start(full: true);
        run.Start(full: true);
        Assert.False(run.Recording);
        Assert.Equal("frontrun: the working tree has changes, so no coverage is recorded.\n", _log.ToString().ReplaceLineEndings("\n"));
    }

    [Fact]
    public void SkipsCoverageWithoutInstrumentation()
    {
        var run = Run(instrumented: false);
        run.Start(full: true);
        run.Finish(complete: true, passed: true);
        Assert.Null(new Store(_settings.DataPath).Baseline);
        Assert.Equal("frontrun: no instrumented code was found, so no coverage is recorded.\n", _log.ToString().ReplaceLineEndings("\n"));
    }

    [Fact]
    public void SkipsCoverageWhenRecordingIsOff()
    {
        var settings = new Settings(_repo.Root);
        settings.ApplyEnvironment(new Dictionary<string, string> { ["FRONTRUN_RECORD"] = "0" });
        var run = Run(settings);
        run.Start(full: true);
        Assert.False(run.Recording);
    }

    [Fact]
    public void SkipsCoverageWithoutGit()
    {
        using var folder = new TempRepo(init: false);
        var run = new Run(new Settings(folder.Root), "xunit", new Git(folder.Root), () => true);
        run.Start(full: true);
        Assert.False(run.Recording);
    }

    [Fact]
    public void CombinesRepeatedResults()
    {
        var run = Run();
        run.Result("T1", null, passed: false, duration: 1);
        run.Result("T1", null, passed: true, duration: 2);
        run.Finish(complete: true, passed: true);
        var entry = new Store(_settings.DataPath).History["T1"];
        Assert.Equal([false], entry.Passed);
        Assert.Equal(3, entry.Duration);
    }

    [Fact]
    public void ForgetsTestsThatAreGoneAfterACompleteRun()
    {
        var run = Run();
        run.Result("T1", null, passed: true, duration: 1);
        run.Result("T2", null, passed: true, duration: 1);
        run.Finish(complete: true, passed: true);
        run = Run();
        run.Result("T1", null, passed: true, duration: 1);
        run.Finish(complete: true, passed: true);
        Assert.Equal(["T1"], new Store(_settings.DataPath).History.Keys);
    }
}

[CollectionDefinition(nameof(LogCollection), DisableParallelization = true)]
public sealed class LogCollection;
