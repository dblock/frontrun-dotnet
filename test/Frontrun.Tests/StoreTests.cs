using Frontrun.Core;

namespace Frontrun.Tests;

public sealed class StoreTests : IDisposable
{
    private readonly TempRepo _repo = new(init: false);

    public void Dispose() => _repo.Dispose();

    private Store Store() => new(_repo.PathOf("data"));

    private static Dictionary<string, TestCoverage> Coverage() => new()
    {
        ["A.Test"] = new TestCoverage("test/ATests.cs", new() { ["src/A.cs"] = [1, 2] }),
    };

    [Fact]
    public void StartsEmpty()
    {
        var store = Store();
        Assert.Null(store.Baseline);
        Assert.Null(store.Coverage);
        Assert.Empty(store.History);
        Assert.Equal("there is no baseline yet", store.BaselineProblem(10));
    }

    [Fact]
    public void WritesAndReadsTheBaseline()
    {
        Store().WriteBaseline("abc", "xunit", 10, Coverage());
        var store = Store();
        Assert.Equal("abc", store.Baseline!.Sha);
        Assert.Equal("xunit", store.Baseline.Framework);
        Assert.Equal(1, store.Baseline.Tests);
        Assert.Equal(Core.Store.Format, store.Baseline.Format);
        Assert.Equal([1, 2], store.Coverage!["A.Test"].Lines["src/A.cs"]);
        Assert.Equal("test/ATests.cs", store.Coverage["A.Test"].File);
        Assert.Null(store.BaselineProblem(10));
        Assert.Equal("the baseline was recorded with .NET 10", store.BaselineProblem(11));
        Assert.Equal(["baseline.json", "coverage.json.gz"], Directory.GetFiles(store.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void RejectsOtherFormats()
    {
        _repo.Write("data/baseline.json", """{ "format": 99, "sha": "abc", "dotnet": 10 }""");
        Assert.Equal("the baseline has another data format", Store().BaselineProblem(10));
    }

    [Fact]
    public void RequiresTheCoverageMap()
    {
        _repo.Write("data/baseline.json", """{ "format": 1, "sha": "abc", "dotnet": 10 }""");
        Assert.Equal("the coverage map is missing", Store().BaselineProblem(10));
    }

    [Fact]
    public void IgnoresCorruptFiles()
    {
        _repo.Write("data/baseline.json", "{").Write("data/coverage.json.gz", "not gzip").Write("data/history.json", "[");
        var store = Store();
        Assert.Null(store.Baseline);
        Assert.Null(store.Coverage);
        Assert.Empty(store.History);
    }

    [Fact]
    public void KeepsRecentResults()
    {
        var store = Store();
        for (var i = 0; i < 12; i++)
        {
            store.UpdateHistory(new Dictionary<string, TestResult> { ["A"] = new("a.cs", i % 2 == 0, 0.1234567) });
        }

        var entry = Store().History["A"];
        Assert.Equal(Core.Store.HistorySize, entry.Passed.Count);
        Assert.False(entry.Passed[^1]);
        Assert.True(entry.Passed[^2]);
        Assert.Equal(0.123457, entry.Duration);
        Assert.Equal("a.cs", entry.File);
    }

    [Fact]
    public void ForgetsTestsThatAreGone()
    {
        var store = Store();
        store.UpdateHistory(new Dictionary<string, TestResult> { ["A"] = new(null, true, 1), ["B"] = new(null, true, 1) });
        store.UpdateHistory(new Dictionary<string, TestResult> { ["A"] = new(null, false, 1) });
        Assert.Equal(["A", "B"], Store().History.Keys.Order(StringComparer.Ordinal));
        store.UpdateHistory(new Dictionary<string, TestResult> { ["A"] = new(null, true, 1) }, new HashSet<string> { "A" });
        Assert.Equal(["A"], Store().History.Keys);
        Assert.Equal([true, false, true], Store().History["A"].Passed);
    }

    [Fact]
    public void ToleratesHistoryWithoutResults()
    {
        _repo.Write("data/history.json", """{ "A": { "duration": 2 } }""");
        var store = Store();
        store.UpdateHistory(new Dictionary<string, TestResult> { ["A"] = new(null, true, 1) });
        Assert.Equal([true], Store().History["A"].Passed);
    }
}
