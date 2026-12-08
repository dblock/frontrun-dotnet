using Frontrun.Core;

namespace Frontrun.Tests;

public sealed class GitTests : IDisposable
{
    private readonly TempRepo _repo = new();

    public void Dispose() => _repo.Dispose();

    [Fact]
    public void FindsTheRootFromASubfolder()
    {
        _repo.Write("test/App.Tests/A.cs", "a");
        var git = new Git(_repo.PathOf("test/App.Tests"));
        Assert.True(git.Available);
        Assert.Equal(_repo.Root, git.Root);
        Assert.Equal("test/App.Tests/A.cs", git.Relative(_repo.PathOf("test/App.Tests/A.cs")));
        Assert.Null(git.Relative(_repo.Root));
        Assert.Null(git.Relative(Path.GetTempPath()));
    }

    [Fact]
    public void IsUnavailableOutsideARepository()
    {
        using var folder = new TempRepo(init: false);
        var git = new Git(folder.Root);
        Assert.False(git.Available);
        Assert.Null(git.Root);
        Assert.Null(git.Head());
        Assert.Null(git.Relative(folder.Root));
        Assert.Equal((false, null), git.Status([]));
        Assert.Empty(git.Untracked());
        Assert.False(git.EnsureCommit("0000000000000000000000000000000000000000"));
        Assert.Throws<FrontrunException>(() => git.Diff("HEAD"));
    }

    [Fact]
    public void IsUnavailableInAMissingFolder()
    {
        var git = new Git(_repo.PathOf("missing"));
        Assert.False(git.Available);
    }

    [Fact]
    public void ReadsHeadAndStatus()
    {
        _repo.Write("A.cs", "a\n");
        var sha = _repo.Commit();
        var git = new Git(_repo.Root);
        Assert.Equal(sha, git.Head());
        Assert.Equal((true, sha), git.Status([]));
        Assert.True(git.EnsureCommit(sha));
        Assert.False(git.EnsureCommit("0000000000000000000000000000000000000000"));

        _repo.Write("obj/frontrun/history.json", "{}");
        Assert.Equal((false, sha), git.Status([]));
        Assert.Equal((true, sha), git.Status(["obj/frontrun"]));
        Assert.Equal(["obj/frontrun/history.json"], git.Untracked());
    }

    [Fact]
    public void ReadsTheStatusOfARepositoryWithoutCommits()
    {
        var git = new Git(_repo.Root);
        Assert.Equal((true, null), git.Status([]));
        _repo.Write("A.cs", "a\n");
        Assert.Equal((false, null), git.Status([]));
    }

    [Fact]
    public void ReadsTheStatusOnADetachedHead()
    {
        _repo.Write("A.cs", "a\n");
        var sha = _repo.Commit();
        _repo.Git("checkout", "-q", "--detach");
        Assert.Equal((true, sha), new Git(_repo.Root).Status([]));
    }

    [Fact]
    public void DiffsTheWorkingTree()
    {
        _repo.Write("A.cs", "one\ntwo\nthree\n").Write("B.cs", "b\n").Write("C.bin", "\0\x01");
        var sha = _repo.Commit();
        _repo.Write("A.cs", "one\n2\nthree\nfour\n").Write("New.cs", "new\n").Write("C.bin", "\0\x02");
        File.Delete(_repo.PathOf("B.cs"));
        _repo.Git("add", "New.cs");

        var diffs = new Git(_repo.Root).Diff(sha).ToDictionary(diff => diff.Path);
        Assert.Equal(["A.cs", "B.cs", "C.bin", "New.cs"], diffs.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(FileStatus.Modified, diffs["A.cs"].Status);
        Assert.Equal(FileStatus.Deleted, diffs["B.cs"].Status);
        Assert.Equal(FileStatus.Binary, diffs["C.bin"].Status);
        Assert.Equal(FileStatus.Added, diffs["New.cs"].Status);
        var hunks = diffs["A.cs"].Hunks;
        Assert.Equal(2, hunks.Count);
        Assert.Equal((2, 1), (hunks[0].OldStart, hunks[0].OldCount));
        Assert.Equal(["two"], hunks[0].Removed);
        Assert.Equal(["2"], hunks[0].Added);
        Assert.Equal((3, 0), (hunks[1].OldStart, hunks[1].OldCount));
        Assert.Equal(["four"], hunks[1].Added);
    }

    [Fact]
    public void FetchesAMissingCommitFromOrigin()
    {
        _repo.Write("A.cs", "a\n");
        _repo.Commit();
        _repo.Write("A.cs", "b\n");
        var sha = _repo.Commit();
        using var clone = new TempRepo(init: false);
        clone.Git("clone", "-q", "--depth=1", new Uri(_repo.Root).AbsoluteUri, ".");
        _repo.Write("A.cs", "c\n");
        var later = _repo.Commit();
        var git = new Git(clone.Root);
        Assert.True(git.EnsureCommit(sha));
        Assert.True(git.EnsureCommit(later));
    }

    [Fact]
    public void ParsesDiffs()
    {
        var diffs = Git.Parse("""
            diff --git a/a b.cs b/a b.cs
            index 1..2 100644
            --- a/a b.cs
            +++ b/a b.cs
            @@ -3 +3 @@ class A
            -x
            +y
            @@ -10,0 +11,2 @@
            +p
            +q
            """.Replace("\n", "\r\n", StringComparison.Ordinal));
        var diff = Assert.Single(diffs);
        Assert.Equal("a b.cs", diff.Path);
        Assert.Equal(new Hunk(3, 1, ["x"], ["y"]).OldStart, diff.Hunks[0].OldStart);
        Assert.Equal(1, diff.Hunks[0].OldCount);
        Assert.Equal(["x"], diff.Hunks[0].Removed);
        Assert.Equal((10, 0), (diff.Hunks[1].OldStart, diff.Hunks[1].OldCount));
        Assert.Equal(["p", "q"], diff.Hunks[1].Added);
    }

    [Fact]
    public void IgnoresTextBeforeTheFirstFile() => Assert.Empty(Git.Parse("warning\n@@ -1 +1 @@\n"));

    [Fact]
    public void ResolvesSymbolicLinks()
    {
        _repo.Write("target/A.cs", "a");
        var link = _repo.PathOf("link");
        try
        {
            Directory.CreateSymbolicLink(link, _repo.PathOf("target"));
        }
        catch (IOException)
        {
            Assert.Skip("Symbolic links are not available.");
        }
        catch (UnauthorizedAccessException)
        {
            Assert.Skip("Symbolic links are not available.");
        }

        Assert.Equal(_repo.PathOf("target/A.cs").Replace('/', Path.DirectorySeparatorChar), Git.RealPath(Path.Combine(link, "A.cs")));
        Assert.Equal(_repo.PathOf("missing"), Git.RealPath(_repo.PathOf("missing")));
    }
}
