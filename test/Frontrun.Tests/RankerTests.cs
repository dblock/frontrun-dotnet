using Frontrun.Core;

namespace Frontrun.Tests;

public sealed class RankerTests : IDisposable
{
    private readonly TempRepo _repo = new();
    private readonly Changes _changes;
    private readonly Dictionary<string, HistoryEntry> _history = new()
    {
        ["Affected.Failed"] = new("A.cs", [false], 1),
        ["Affected"] = new("A.cs", [true], 1),
        ["Failed"] = new("A.cs", [false, true], 2),
        ["FailedLongAgo"] = new("A.cs", [false, true, true], 3),
        ["Slow"] = new("A.cs", [true], 5),
        ["NoResults"] = new("A.cs", null!, 0.5),
    };

    public RankerTests()
    {
        _repo.Write("A.cs", "a\n");
        _repo.Commit();
        var settings = new Settings(_repo.Root);
        _changes = new Changes(settings, new Store(settings.DataPath), new Git(_repo.Root), new HashSet<string>(), Environment.Version.Major);
        _changes.Affected.UnionWith(["Affected.Failed", "Affected"]);
        _changes.TestFiles.Add("Changed.cs");
    }

    public void Dispose() => _repo.Dispose();

    [Fact]
    public void PutsTestsInTiers()
    {
        var ranker = new Ranker(_history, _changes, failedRuns: 2);
        Assert.Equal(1, ranker.Tier("Affected.Failed", "A.cs"));
        Assert.Equal(2, ranker.Tier("Affected", "Changed.cs"));
        Assert.Equal(2, ranker.Tier(null, "Changed.cs"));
        Assert.Equal(3, ranker.Tier("Affected", "A.cs"));
        Assert.Equal(4, ranker.Tier("Failed", "A.cs"));
        Assert.Equal(5, ranker.Tier("FailedLongAgo", "A.cs"));
        Assert.Equal(5, ranker.Tier("NoResults", "A.cs"));
        Assert.Equal(5, ranker.Tier("Unknown", null));
        Assert.Equal(5, ranker.Tier(null, null));
        Assert.Equal(4, new Ranker(_history, _changes, failedRuns: 3).Tier("FailedLongAgo", "A.cs"));
        Assert.Equal(5, new Ranker(_history, _changes, failedRuns: 1).Tier("Failed", "A.cs"));
    }

    [Fact]
    public void DescribesTiers()
    {
        Assert.Equal("covers a changed line and failed recently", Ranker.Reason(1));
        Assert.Equal("no reason to run early", Ranker.Reason(5));
    }

    [Fact]
    public void OrdersByTierThenDurationThenSeed()
    {
        var ranker = new Ranker(_history, _changes, failedRuns: 2, seed: 42);
        Assert.Equal((5, 5.0, Crc32.Compute("42:Slow")), ranker.SortKey("Slow", "A.cs"));
        Assert.Equal((5, 0.0, Crc32.Compute("42:id")), ranker.SortKey("Unknown", null, "id"));
        string[] keys = ["Slow", "Failed", "Unknown", "Affected"];
        Assert.Equal(["Affected", "Failed", "Unknown", "Slow"], keys.OrderBy(key => ranker.SortKey(key, "A.cs")));
        Assert.Equal(42, ranker.Seed);
    }

    [Fact]
    public void OrdersGroupsByTheirBestTest()
    {
        var ranker = new Ranker(_history, _changes, failedRuns: 1);
        Assert.Equal((3, 6.0, Crc32.Compute("0:G")), ranker.GroupKey("G", [("Affected", "A.cs"), ("Slow", "A.cs")]));
        Assert.Equal((2, 0.0, Crc32.Compute("0:E")), ranker.GroupKey("E", [], "Changed.cs"));
    }
}
