using System.ComponentModel;
using System.Reflection;

namespace Frontrun.MSTest.V3;

/// <summary>Connects MSTest 3's test methods to Frontrun. The file that the package's build targets add to the test project calls these.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class FrontrunHooks
{
    /// <summary>Runs a test that <c>FRONTRUN_ONLY</c> picks and records its coverage and result, and skips the others.</summary>
    /// <param name="assembly">The test assembly.</param>
    /// <param name="method">The test.</param>
    /// <param name="execute">Runs the test as MSTest does.</param>
    public static TestResult[] Execute(Assembly assembly, ITestMethod method, Func<ITestMethod, TestResult[]> execute)
    {
        var run = MSTestRun.For(assembly);
        if (run is null)
        {
            return execute(method);
        }

        var key = $"{method.TestClassName}.{method.TestMethodName}";
        if (!run.Includes(key))
        {
            return [new TestResult { Outcome = UnitTestOutcome.Inconclusive, TestFailureException = new AssertInconclusiveException(MSTestRun.Skipped) }];
        }

        var running = run.Start(key);
        TestResult[] results;
        try
        {
            results = execute(method);
        }
        catch
        {
            run.Stop(running, UnitTestOutcome.Failed);
            throw;
        }

        run.Stop(running, Outcome(results));
        return results;
    }

    /// <summary>Gets the outcome of a test, which is the first outcome other than passed if a test has several results.</summary>
    internal static UnitTestOutcome Outcome(TestResult[] results)
    {
        var failed = results.Select(result => result.Outcome).Where(outcome => outcome is not (UnitTestOutcome.Passed or UnitTestOutcome.Inconclusive)).ToList();
        if (failed.Count > 0)
        {
            return failed[0];
        }

        return results.Length == 0 || results.Any(result => result.Outcome == UnitTestOutcome.Passed) ? UnitTestOutcome.Passed : UnitTestOutcome.Inconclusive;
    }
}
