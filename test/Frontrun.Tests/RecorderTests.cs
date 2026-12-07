using Frontrun.Core;

namespace Frontrun.Tests;

[Collection(nameof(LogCollection))]
public sealed class RecorderTests : IDisposable
{
    private readonly StringWriter _log = new();

    public RecorderTests()
    {
        Log.Reset();
        Log.Writer = _log;
    }

    public void Dispose()
    {
        Log.Writer = Console.Error;
        Log.Reset();
    }

    [Fact]
    public void MapsProbesToLineRanges()
    {
        var module = Coverage.Register("""{"files":["/repo/a.cs","/repo/b.cs"],"points":[0,3,4,1,7,7]}""");
        Assert.Equal(2, Recorder.PointCount(module));
        var scope = Recorder.Begin();
        Coverage.Hit(module, 0);
        Coverage.Hit(module, 1);
        Coverage.Hit(module, 1);
        var lines = Recorder.End(scope, path => path.Replace("/repo/", "", StringComparison.Ordinal));
        Assert.Equal([3, 4], lines["a.cs"]);
        Assert.Equal([7], lines["b.cs"]);
        Assert.Empty(_log.ToString());
    }

    [Fact]
    public void IgnoresUnknownProbes()
    {
        var module = Coverage.Register("""{"files":["/repo/a.cs"],"points":[0,1,1]}""");
        var scope = Recorder.Begin();
        Coverage.Hit(module, 1);
        Coverage.Hit(module, -1);
        Coverage.Hit(module + 1000, 0);
        Assert.Empty(Recorder.End(scope, path => path));
        Assert.Equal(0, Recorder.PointCount(-1));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"files":[]}""")]
    [InlineData("""{"files":["a.cs"],"points":[0,1]}""")]
    [InlineData("""{"files":["a.cs"],"points":[1,1,1]}""")]
    [InlineData("""{"files":["a.cs"],"points":["0",1,1]}""")]
    [InlineData("""{"files":[1],"points":[0,1,1]}""")]
    public void WarnsAboutInvalidData(string points)
    {
        var module = Coverage.Register(points);
        Assert.Equal(0, Recorder.PointCount(module));
        var scope = Recorder.Begin();
        Coverage.Hit(module, 0);
        Assert.Empty(Recorder.End(scope, path => path));
        Assert.Equal("frontrun: an instrumented assembly has invalid coverage data, so its coverage is not recorded.\n", _log.ToString().ReplaceLineEndings("\n"));
    }

    [Fact]
    public void KeepsTheCurrentScopeWhenEndingAnother()
    {
        var module = Coverage.Register("""{"files":["a.cs"],"points":[0,1,1]}""");
        var outer = Recorder.Begin();
        var inner = Recorder.Begin();
        Recorder.End(outer, path => path);
        Coverage.Hit(module, 0);
        Assert.Equal([1], Recorder.End(inner, path => path)["a.cs"]);
    }
}
