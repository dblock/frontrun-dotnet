using System.Reflection;
using Frontrun.Core;
using Frontrun.Xunit;
using Xunit.Sdk;

namespace Frontrun.Tests;

[Collection(nameof(LogCollection))]
public sealed class XunitSinkTests : IDisposable
{
    private readonly StringWriter _log = new();
    private readonly TempRepo _repo = new();

    public XunitSinkTests()
    {
        Log.Reset();
        Log.Writer = _log;
        _repo.Write("README.md", "Shop.\n").Commit();
    }

    public void Dispose()
    {
        Log.Writer = Console.Error;
        Log.Reset();
        _repo.Dispose();
    }

    [Fact]
    public void CountsAFailedTestAsAFailureAndNotAnError()
    {
        var (sink, session) = Open();
        Send(sink, "A", total: 1, failed: 1, Fake.Of<ITestFailed>());
        Assert.True(sink.Failed);
        Assert.False(sink.Errors);
        session.Finish(complete: true, passed: false);
        Assert.Contains("\"A\"", File.ReadAllText(_repo.PathOf("obj/frontrun/history.json")), StringComparison.Ordinal);
    }

    [Fact]
    public void CountsAnErrorOutsideTests()
    {
        var (sink, _) = Open();
        sink.OnMessage(Fake.Of<IErrorMessage>());
        Assert.True(sink.Errors);
        Assert.False(sink.Failed);
    }

    [Fact]
    public void RecordsNoResultForASkippedTest()
    {
        var (sink, session) = Open();
        Send(sink, "A", total: 1, failed: 0, skipped: 1);
        Send(sink, "B", total: 1, failed: 0);
        session.Finish(complete: true, passed: true);
        var history = File.ReadAllText(_repo.PathOf("obj/frontrun/history.json"));
        Assert.DoesNotContain("\"A\"", history, StringComparison.Ordinal);
        Assert.Contains("\"B\"", history, StringComparison.Ordinal);
    }

    [Fact]
    public void KeepsXunitsOrderWithoutTheProjectDirectory()
    {
        Assert.Null(Session.Open(typeof(object).Assembly, "xunit", "xUnit", new Dictionary<string, string>()));
        Assert.Equal(
            "frontrun: System.Private.CoreLib has no Frontrun.ProjectDirectory metadata, so its folder is unknown. Keeping xUnit's order.\n",
            _log.ToString().ReplaceLineEndings("\n"));
    }

    [Fact]
    public void KeepsXunitsOrderWhenTheBaselineCannotBeDiffed()
    {
        var session = Session.Open(_repo.Root, "xunit", "xUnit", new Dictionary<string, string>())!;
        new Store(session.Settings.DataPath).WriteBaseline(_repo.Git("rev-parse", "HEAD").Trim(), "xunit", Environment.Version.Major, []);
        File.WriteAllText(_repo.PathOf(".git/index"), "corrupt");
        session.Load([("A", "ShopTests.cs")], seed: 0);
        Assert.Null(session.Plan);
        Assert.EndsWith(" failed. Keeping xUnit's order.\n", _log.ToString().ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    private static void Send(FrontrunSink sink, string name, int total, int failed, params IMessageSinkMessage[] messages) =>
        Send(sink, name, total, failed, 0, messages);

    private static void Send(FrontrunSink sink, string name, int total, int failed, int skipped, params IMessageSinkMessage[] messages)
    {
        sink.OnMessage(Fake.Of<ITestCaseStarting>(new() { ["TestCaseUniqueID"] = name, ["TestCaseDisplayName"] = name }));
        foreach (var message in messages)
        {
            sink.OnMessage(message);
        }

        sink.OnMessage(Fake.Of<ITestCaseFinished>(new()
        {
            ["TestCaseUniqueID"] = name,
            ["TestsTotal"] = total,
            ["TestsFailed"] = failed,
            ["TestsSkipped"] = skipped,
            ["ExecutionTime"] = 0.5m,
        }));
    }

    private (FrontrunSink Sink, Session Session) Open()
    {
        var session = Session.Open(_repo.Root, "xunit", "xUnit", new Dictionary<string, string>(), () => true)!;
        session.Start(full: false);
        return (new FrontrunSink(Fake.Of<IMessageSink>(new() { ["OnMessage"] = true }), new XunitRun(session, [])), session);
    }

    /// <summary>Implements an xUnit message interface with the given property values, and defaults for the rest.</summary>
    public class Fake : DispatchProxy
    {
        private Dictionary<string, object?> _values = [];

        public static T Of<T>(Dictionary<string, object?>? values = null)
            where T : class
        {
            var proxy = Create<T, Fake>();
            ((Fake)(object)proxy)._values = values ?? [];
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var name = targetMethod!.Name.StartsWith("get_", StringComparison.Ordinal) ? targetMethod.Name[4..] : targetMethod.Name;
            var type = targetMethod.ReturnType;
            return _values.TryGetValue(name, out var value) ? value : type.IsValueType && type != typeof(void) ? Activator.CreateInstance(type) : null;
        }
    }
}
