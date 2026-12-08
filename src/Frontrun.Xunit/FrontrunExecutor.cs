using Frontrun.Core;
using Xunit.Sdk;
using Xunit.v3;

namespace Frontrun.Xunit;

/// <summary>Picks and orders the test cases, and records their results and coverage.</summary>
internal sealed class FrontrunExecutor(FrontrunTestFramework framework, IXunitTestAssembly testAssembly) : XunitTestFrameworkExecutor(testAssembly)
{
    public override async ValueTask RunTestCases(IReadOnlyCollection<IXunitTestCase> testCases, IMessageSink executionMessageSink, ITestFrameworkExecutionOptions executionOptions, CancellationToken cancellationToken)
    {
        if (Session.Open(TestAssembly.Assembly, "xunit", "xUnit") is not { } session)
        {
            await base.RunTestCases(testCases, executionMessageSink, executionOptions, cancellationToken);
            return;
        }

        // Counts the assembly's tests on another thread while the plan loads, since loading the plan mostly waits for Git.
        using var counting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var count = Task.Run(() => Count(testCases, counting.Token).AsTask(), counting.Token);
        var tests = testCases.Select(testCase => (Key: testCase.TestCaseDisplayName, File: session.Relative(testCase.SourceFilePath))).ToList();
        session.Load(tests, executionOptions.Seed() ?? 0);
        var selected = testCases.Where((_, index) => session.Includes(tests[index].Key, tests[index].File)).ToList();
        bool full;
        if (selected.Count == testCases.Count)
        {
            full = testCases.Count == await count;
        }
        else
        {
            await counting.CancelAsync();
            full = false;
        }

        session.Start(full);

        var run = new XunitRun(session, selected);
        var sink = new FrontrunSink(executionMessageSink, run);
        XunitRun.Current = run;
        Recorder.Resolve = run.Resolve;
        try
        {
            await base.RunTestCases(selected, sink, executionOptions, cancellationToken);
        }
        finally
        {
            Recorder.Resolve = null;
            XunitRun.Current = null;
        }

        session.Finish(complete: full && !sink.Errors && !cancellationToken.IsCancellationRequested, passed: !sink.Failed && !sink.Errors);
    }

    /// <summary>Counts the test cases in the assembly, enumerating theories the same way as the test cases about to run.</summary>
    private async ValueTask<int> Count(IReadOnlyCollection<IXunitTestCase> testCases, CancellationToken cancellationToken)
    {
        var options = new DiscoveryOptions();
        options.SetValue("xunit.discovery.PreEnumerateTheories", testCases.Any(PreEnumerated));
        var count = 0;
        await framework.GetDiscoverer(TestAssembly.Assembly).Find(
            _ =>
            {
                count++;
                return new ValueTask<bool>(true);
            },
            options,
            null,
            cancellationToken);
        return count;
    }

    /// <summary>Gets whether a test case is one row of a theory's data, which xUnit discovers only when it pre-enumerates theories.</summary>
    internal static bool PreEnumerated(IXunitTestCase testCase) =>
        testCase is XunitTestCase { TestMethodArguments.Length: > 0 } and not XunitDelayEnumeratedTheoryTestCase;

    private sealed class DiscoveryOptions : ITestFrameworkDiscoveryOptions
    {
        private readonly Dictionary<string, object?> _values = new(StringComparer.Ordinal);

        public TValue? GetValue<TValue>(string name) => _values.TryGetValue(name, out var value) ? (TValue?)value : default;

        public void SetValue<TValue>(string name, TValue value) => _values[name] = value;

        public string ToJson() => "{}";
    }
}
