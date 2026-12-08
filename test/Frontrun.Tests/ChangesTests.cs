using Frontrun.Core;

namespace Frontrun.Tests;

public sealed class ChangesTests : IDisposable
{
    private const string Source = "namespace App;\n\npublic static class Calc\n{\n    public static int Add(int a, int b) => a + b;\n\n    public static int Sub(int a, int b) => a - b;\n}\n";

    private readonly TempRepo _repo = new();
    private readonly Settings _settings;
    private readonly Store _store;
    private readonly string _sha;

    public ChangesTests()
    {
        _repo.Write(".gitignore", "obj/\n")
            .Write("src/App/Calc.cs", Source)
            .Write("src/App/Other.cs", "class Other {}\n")
            .Write("src/App/App.csproj", "<Project />\n")
            .Write("test/App.Tests/CalcTests.cs", "class CalcTests {}\n")
            .Write("README.md", "# App\n");
        _sha = _repo.Commit();
        _settings = new Settings(_repo.PathOf("test/App.Tests"));
        _store = new Store(_settings.DataPath);
        _store.WriteBaseline(_sha, "xunit", Environment.Version.Major, new()
        {
            ["CalcTests.Add"] = new("test/App.Tests/CalcTests.cs", new() { ["src/App/Calc.cs"] = [5] }),
            ["CalcTests.Sub"] = new("test/App.Tests/CalcTests.cs", new() { ["src/App/Calc.cs"] = [7] }),
        });
    }

    public void Dispose() => _repo.Dispose();

    private Changes Changes(Store? store = null) =>
        new(_settings, store ?? new Store(_settings.DataPath), new Git(_settings.Root), new HashSet<string> { "test/App.Tests/CalcTests.cs" }, Environment.Version.Major);

    [Fact]
    public void FindsNothingWithoutChanges()
    {
        var changes = Changes();
        Assert.Null(changes.Problem);
        Assert.Null(changes.FullReason);
        Assert.Empty(changes.Affected);
        Assert.Empty(changes.TestFiles);
        Assert.Empty(changes.Paths);
    }

    [Fact]
    public void FindsTestsThatRanAChangedLine()
    {
        _repo.Write("src/App/Calc.cs", Source.Replace("a - b", "b - a", StringComparison.Ordinal));
        var changes = Changes();
        Assert.Equal(["CalcTests.Sub"], changes.Affected);
        Assert.Null(changes.FullReason);
        Assert.Equal(["src/App/Calc.cs"], changes.Paths);
    }

    [Fact]
    public void MapsAnInsertionToTheLinesAroundIt()
    {
        _repo.Write("src/App/Calc.cs", Source.Replace("a + b;\n", "a + b;\n    public static int Zero => 0;\n", StringComparison.Ordinal));
        Assert.Equal(["CalcTests.Add"], Changes().Affected);
    }

    [Fact]
    public void IgnoresBlankAndCommentChanges()
    {
        _repo.Write("src/App/Calc.cs", Source.Replace("\n\n    public static int Sub", "\n    // Subtracts.\n    /* b from a */\n    #region Sub\n\n    public static int Sub", StringComparison.Ordinal));
        var changes = Changes();
        Assert.Empty(changes.Affected);
        Assert.Null(changes.FullReason);
    }

    [Fact]
    public void NeedsAFullRunForALineNoTestRan()
    {
        _repo.Write("src/App/Calc.cs", Source.Replace("namespace App;", "namespace App.Core;", StringComparison.Ordinal));
        Assert.Equal("src/App/Calc.cs changes line 1, which no test runs", Changes().FullReason);
    }

    [Fact]
    public void NeedsAFullRunForALineThatRanOutsideTests()
    {
        _store.WriteBaseline(_sha, "xunit", Environment.Version.Major, new()
        {
            ["CalcTests.Add"] = new("test/App.Tests/CalcTests.cs", new() { ["src/App/Calc.cs"] = [5] }),
            [Recorder.Ambient] = new("", new() { ["src/App/Calc.cs"] = [7] }),
        });
        _repo.Write("src/App/Calc.cs", Source.Replace("a - b", "b - a", StringComparison.Ordinal));
        Assert.Equal("src/App/Calc.cs changes line 7, which runs outside tests", Changes().FullReason);
    }

    [Fact]
    public void NeedsAFullRunForAFileNoTestRan()
    {
        _repo.Write("src/App/Other.cs", "class Other { }\n");
        Assert.Equal("src/App/Other.cs changes line 1, which no test runs", Changes().FullReason);
    }

    [Fact]
    public void NeedsAFullRunForNewFiles()
    {
        _repo.Write("src/App/New.cs", "class New {}\n");
        Assert.Equal("src/App/New.cs is new", Changes().FullReason);
        _repo.Git("add", "-A");
        Assert.Equal("src/App/New.cs is new", Changes().FullReason);
    }

    [Fact]
    public void NeedsAFullRunForOtherFiles()
    {
        _repo.Write("src/App/data.json", "{}");
        _repo.Commit();
        var store = new Store(_settings.DataPath);
        _repo.Write("src/App/data.json", "[]");
        Assert.Equal("src/App/data.json is not a C# file", Changes(store).FullReason);
    }

    [Fact]
    public void NeedsAFullRunForBinaryFiles()
    {
        _repo.Write("src/App/Blob.cs", "\0\x01");
        _repo.Commit();
        _repo.Write("src/App/Blob.cs", "\0\x02");
        Assert.Contains("src/App/Blob.cs is binary", Changes().Unmapped.Select(entry => $"{entry.Key} {entry.Value}"));
    }

    [Fact]
    public void NeedsAFullRunForProjectFiles()
    {
        _repo.Write("src/App/App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        Assert.Equal("src/App/App.csproj always means a full run", Changes().FullReason);
    }

    [Fact]
    public void NeedsAFullRunForTheSettingsFile()
    {
        _repo.Write("test/App.Tests/frontrun.json", "{}");
        Assert.Equal("test/App.Tests/frontrun.json always means a full run", Changes().FullReason);
    }

    [Fact]
    public void MapsDeletedFiles()
    {
        File.Delete(_repo.PathOf("src/App/Calc.cs"));
        Assert.Equal(["CalcTests.Add", "CalcTests.Sub"], Changes().Affected.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void FindsChangedTestFiles()
    {
        _repo.Write("test/App.Tests/CalcTests.cs", "class CalcTests { }\n");
        var changes = Changes();
        Assert.Equal(["test/App.Tests/CalcTests.cs"], changes.TestFiles);
        Assert.Null(changes.FullReason);
    }

    [Fact]
    public void IgnoresDocumentationAndData()
    {
        _repo.Write("README.md", "# Changed\n").Write("docs/guide.cs", "x").Write("test/App.Tests/obj/frontrun/extra", "x");
        var changes = Changes();
        Assert.Null(changes.FullReason);
        Assert.Empty(changes.Paths);
    }

    [Fact]
    public void ReportsEachUnmappedFileOnce()
    {
        _repo.Write("src/App/Calc.cs", Source.Replace("namespace App;", "namespace X;", StringComparison.Ordinal).Replace("public static class", "internal static class", StringComparison.Ordinal));
        Assert.Single(Changes().Unmapped);
    }

    [Fact]
    public void ReportsAMissingBaseline()
    {
        var settings = new Settings(_repo.PathOf("src/App"));
        var changes = new Changes(settings, new Store(settings.DataPath), new Git(settings.Root), new HashSet<string>(), Environment.Version.Major);
        Assert.Equal("there is no baseline yet", changes.FullReason);
    }

    [Fact]
    public void ReportsAMissingCommit()
    {
        _store.WriteBaseline("0000000000000000000000000000000000000000", "xunit", Environment.Version.Major, []);
        Assert.Equal("the baseline commit 000000000000 is not available", Changes().FullReason);
    }

    [Fact]
    public void FetchesTheBaselineCommitOfAShallowClone()
    {
        _repo.Write("src/App/Calc.cs", Source.Replace("a + b", "b + a", StringComparison.Ordinal));
        _repo.Commit();
        using var clone = new TempRepo(init: false);
        clone.Git("clone", "-q", "--depth=1", new Uri(_repo.Root).AbsoluteUri, ".");
        var settings = new Settings(clone.PathOf("test/App.Tests"));
        new Store(settings.DataPath).WriteBaseline(_sha, "xunit", Environment.Version.Major, new()
        {
            ["CalcTests.Add"] = new("test/App.Tests/CalcTests.cs", new() { ["src/App/Calc.cs"] = [5] }),
            ["CalcTests.Sub"] = new("test/App.Tests/CalcTests.cs", new() { ["src/App/Calc.cs"] = [7] }),
        });
        var changes = new Changes(settings, new Store(settings.DataPath), new Git(settings.Root), new HashSet<string> { "test/App.Tests/CalcTests.cs" }, Environment.Version.Major);
        Assert.Null(changes.FullReason);
        Assert.Equal(["CalcTests.Add"], changes.Affected);
    }

    [Fact]
    public void ReportsMissingGit()
    {
        using var folder = new TempRepo(init: false);
        var settings = new Settings(folder.Root);
        new Store(settings.DataPath).WriteBaseline(_sha, "xunit", Environment.Version.Major, []);
        var changes = new Changes(settings, new Store(settings.DataPath), new Git(settings.Root), new HashSet<string>(), Environment.Version.Major);
        Assert.Equal("Git is not available", changes.FullReason);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("  // comment", true)]
    [InlineData("  /// <summary>Docs.</summary>", true)]
    [InlineData("  /* comment */", true)]
    [InlineData("#region Name", true)]
    [InlineData("  #endregion", true)]
    [InlineData("  return 1; // comment", false)]
    [InlineData("  /* comment */ return 1;", false)]
    [InlineData("  * continued", false)]
    [InlineData("#if DEBUG", false)]
    public void RecognizesBlankAndCommentLines(string line, bool expected) => Assert.Equal(expected, Core.Changes.IsBlankOrComment(line));
}
