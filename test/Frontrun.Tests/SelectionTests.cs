using Frontrun.Core;

namespace Frontrun.Tests;

public sealed class SelectionTests : IDisposable
{
    private readonly TempRepo _repo = new();
    private readonly Settings _settings;

    public SelectionTests()
    {
        _repo.Write(".gitignore", "obj/\n").Write("A.cs", "a\nb\n");
        var sha = _repo.Commit();
        _settings = new Settings(_repo.Root);
        var store = new Store(_settings.DataPath);
        store.WriteBaseline(sha, "xunit", Environment.Version.Major, new()
        {
            ["Lines1"] = new("T.cs", new() { ["A.cs"] = [1] }),
            ["Lines2"] = new("T.cs", new() { ["A.cs"] = [1] }),
        });
        store.UpdateHistory(new Dictionary<string, TestResult> { ["Failed"] = new("T.cs", false, 1), ["Lines1"] = new("T.cs", true, 1) });
    }

    public void Dispose() => _repo.Dispose();

    private Plan Plan(params string[] testFiles) => Core.Plan.Load(_settings, new Git(_repo.Root), testFiles.ToHashSet(StringComparer.Ordinal), seed: 1);

    private static readonly (string Key, string? File)[] Tests =
        [("Lines1", "T.cs"), ("Lines2", "T.cs"), ("Changed", "Changed.cs"), ("Failed", "T.cs"), ("Other", "T.cs")];

    [Fact]
    public void SelectsLikelyTests()
    {
        _repo.Write("A.cs", "changed\nb\n").Write("Changed.cs", "x");
        var plan = Plan("Changed.cs");
        Assert.True(plan.HasData);
        Assert.Null(plan.FullReason);
        var selection = new Selection(plan, "likely");
        Assert.Equal("likely", selection.Scope);
        Assert.Equal(["Lines1", "Lines2", "Changed", "Failed"], Tests.Where(test => selection.Includes(test.Key, test.File)).Select(test => test.Key));
        Assert.Equal("running 4 of 5 tests: 2 cover changed lines, 1 is in a changed test file, 1 failed recently.", selection.Summary(Tests));
    }

    [Fact]
    public void SelectsAffectedTests()
    {
        _repo.Write("A.cs", "changed\nb\n");
        var selection = new Selection(Plan("Changed.cs"), "affected");
        Assert.Equal(["Lines1", "Lines2"], Tests.Where(test => selection.Includes(test.Key, test.File)).Select(test => test.Key));
        Assert.Equal("running 1 of 1 tests: 1 covers a changed line.", selection.Summary([("Lines1", "T.cs")]));
    }

    [Fact]
    public void DescribesChangedTestFiles()
    {
        var selection = new Selection(Plan("Changed.cs", "Other.cs"), "affected");
        Assert.Equal("no tests cover the changes.", selection.Summary(Tests));
        _repo.Write("Changed.cs", "x").Write("Other.cs", "y");
        selection = new Selection(Plan("Changed.cs", "Other.cs"), "affected");
        Assert.Equal("running 2 of 2 tests: 2 are in changed test files.", selection.Summary([("A", "Changed.cs"), ("B", "Other.cs")]));
    }

    [Fact]
    public void SelectsEveryTestForUnmappedChanges()
    {
        _repo.Write("New.cs", "x");
        var selection = new Selection(Plan(), "affected");
        Assert.Equal("New.cs is new", selection.AllReason);
        Assert.True(selection.Includes("Other", "T.cs"));
        Assert.Equal("running every test because New.cs is new.", selection.Summary(Tests));
    }

    [Fact]
    public void HasNoDataWithoutABaselineOrHistory()
    {
        using var folder = new TempRepo();
        var settings = new Settings(folder.Root);
        var plan = Core.Plan.Load(settings, new Git(folder.Root), new HashSet<string>());
        Assert.False(plan.HasData);
        Assert.Equal("there is no baseline yet", plan.FullReason);
        Assert.Same(settings, plan.Settings);
    }
}
