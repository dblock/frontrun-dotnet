using System.Collections.Concurrent;
using Frontrun.Core;
using Xunit.Sdk;

namespace Frontrun.Xunit;

/// <summary>Passes execution messages on, and records each test case's result and coverage.</summary>
internal sealed class FrontrunSink(IMessageSink inner, XunitRun run) : IMessageSink
{
    private readonly ConcurrentDictionary<string, (string Key, string? File)> _tests = new(StringComparer.Ordinal);
    private int _failed;
    private int _errors;

    /// <summary>Gets whether a test failed.</summary>
    public bool Failed => Volatile.Read(ref _failed) > 0;

    /// <summary>Gets whether an error happened outside tests, such as in a fixture's cleanup.</summary>
    public bool Errors => Volatile.Read(ref _errors) > 0;

    public bool OnMessage(IMessageSinkMessage message)
    {
        switch (message)
        {
            case ITestCaseStarting starting:
                _tests[starting.TestCaseUniqueID] = (starting.TestCaseDisplayName, run.Session.Relative(starting.SourceFilePath));
                Recorder.Track(run.Scope(starting.TestCaseUniqueID));
                break;
            case ITestCaseFinished finished when _tests.TryRemove(finished.TestCaseUniqueID, out var test):
                Finished(finished, test.Key, test.File);
                break;
            case ITestFailed:
                break;
            case IErrorMetadata:
                Interlocked.Increment(ref _errors);
                break;
        }

        return inner.OnMessage(message);
    }

    private void Finished(ITestCaseFinished finished, string key, string? file)
    {
        if (finished.TestsFailed > 0)
        {
            Interlocked.Increment(ref _failed);
        }

        if (run.Remove(finished.TestCaseUniqueID) is { } scope)
        {
            run.Session.Covered(key, file, scope);
        }

        // A test case whose tests were all skipped or not run has no result.
        if (finished.TestsSkipped + finished.TestsNotRun < finished.TestsTotal)
        {
            run.Session.Result(key, file, passed: finished.TestsFailed == 0, duration: (double)finished.ExecutionTime);
        }
    }
}
