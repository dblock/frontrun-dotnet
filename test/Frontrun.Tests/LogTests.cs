using Frontrun.Core;

namespace Frontrun.Tests;

[Collection(nameof(LogCollection))]
public sealed class LogTests : IDisposable
{
    private readonly StringWriter _log = new();

    public LogTests()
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
    public void WarnsOncePerMessage()
    {
        Log.WarnOnce("a.");
        Log.WarnOnce("a.");
        Log.Info("b.");
        Log.Info("b.");
        Assert.Equal("frontrun: a.\nfrontrun: b.\nfrontrun: b.\n", _log.ToString().ReplaceLineEndings("\n"));
    }
}
