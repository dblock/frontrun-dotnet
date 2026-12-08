using System.Collections.Concurrent;
using System.Diagnostics;
using Frontrun.Core;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;

namespace Frontrun.NUnit;

/// <summary>The state of one assembly's run, which the test actions and the probes use.</summary>
internal sealed class NUnitRun
{
    private static NUnitRun? _current;

    private readonly Session _session;
    private readonly IReadOnlyDictionary<ITest, (string Key, string? File)> _all;
    private readonly Dictionary<ITest, (string Key, string? File)> _tests = [];
    private readonly ConcurrentDictionary<ITest, (Recorder.Scope Scope, long Start)> _running = new();
    private readonly ConcurrentDictionary<ITest, Recorder.Scope> _suites = new();
    private readonly ConcurrentDictionary<ITest, byte> _started = new();
    private readonly bool _full;
    private int _failed;

    private NUnitRun(Session session, TestAssembly assembly, IReadOnlyDictionary<ITest, (string Key, string? File)> tests)
    {
        _session = session;
        _all = tests;
        session.Load([.. tests.Values], seed: 0);
        Prune(assembly);
        foreach (var test in Leaves(assembly))
        {
            _tests[test] = Info(test);
        }

        _full = session.Selection is null;
        session.Start(_full);
        if (session.Plan?.Ranker is { } ranker)
        {
            Order(assembly, ranker);
        }
    }

    /// <summary>Gets or sets the run in progress, which the test actions use.</summary>
    public static NUnitRun? Current
    {
        get => Volatile.Read(ref _current);
        set => Volatile.Write(ref _current, value);
    }

    /// <summary>Opens a session for an assembly's tests, or returns null when Frontrun is off.</summary>
    public static NUnitRun? Load(TestAssembly assembly, IReadOnlyDictionary<string, string>? env = null, Func<bool>? instrumented = null)
    {
        if (assembly.Assembly is not { } loaded || Session.Open(loaded, "nunit", "NUnit", env, instrumented) is not { } session)
        {
            return null;
        }

        var sources = Sources.Load(loaded);
        var tests = Leaves(assembly).ToDictionary(test => test, test => (test.FullName, session.Relative(sources.File(test.Method?.MethodInfo) ?? sources.File(test.TypeInfo?.Type))));
        return new NUnitRun(session, assembly, tests);
    }

    public void Before(ITest test)
    {
        if (test is TestAssembly)
        {
            Recorder.Resolve = Resolve;
        }
        else if (!test.IsSuite)
        {
            _started.TryAdd(test, 0);
            _running[test] = (Recorder.Begin(), Stopwatch.GetTimestamp());
        }
    }

    public void After(ITest test, TestStatus status)
    {
        if (test is TestAssembly)
        {
            Finish(status);
        }
        else if (!test.IsSuite && _running.TryRemove(test, out var running) && _tests.TryGetValue(test, out var info))
        {
            _session.Covered(info.Key, info.File, running.Scope);
            if (status == TestStatus.Failed)
            {
                Interlocked.Increment(ref _failed);
            }

            // A skipped or inconclusive test, such as one that called Assert.Ignore, has no result.
            if (status is TestStatus.Passed or TestStatus.Warning or TestStatus.Failed)
            {
                _session.Result(info.Key, info.File, passed: status != TestStatus.Failed, duration: Stopwatch.GetElapsedTime(running.Start).TotalSeconds);
            }
        }
    }

    private static IEnumerable<ITest> Leaves(ITest test) => test.IsSuite ? test.Tests.SelectMany(Leaves) : [test];

    /// <summary>Finds the scope for code that runs outside the test actions: a test's own scope, or its fixture's, such as in a one-time setup.</summary>
    private Recorder.Scope? Resolve()
    {
        var test = TestExecutionContext.CurrentContext.CurrentTest;
        if (test is TestAssembly or null)
        {
            return null;
        }

        return test.IsSuite ? _suites.GetOrAdd(test, _ => new Recorder.Scope()) : _running.TryGetValue(test, out var running) ? running.Scope : null;
    }

    private void Finish(TestStatus status)
    {
        Recorder.Resolve = null;
        foreach (var (suite, scope) in _suites)
        {
            _session.Covered(Leaves(suite).Where(_tests.ContainsKey).Select(test => _tests[test]), scope);
        }

        // NUnit's own filters, such as --filter, are known only from which runnable tests started.
        var complete = _full && _tests.Keys.All(test => test.RunState != RunState.Runnable || _started.ContainsKey(test));
        _session.Finish(complete, passed: _failed == 0 && status != TestStatus.Failed);
    }

    /// <summary>Removes the tests that <c>FRONTRUN_ONLY</c> skips, and the suites left empty.</summary>
    private void Prune(ITest suite)
    {
        var tests = suite.Tests;
        for (var i = tests.Count - 1; i >= 0; i--)
        {
            var test = tests[i];
            if (test.IsSuite && test.Tests.Count > 0)
            {
                Prune(test);
                if (test.Tests.Count == 0)
                {
                    tests.RemoveAt(i);
                }
            }
            else if (!test.IsSuite && !_session.Includes(test.FullName, Info(test).File))
            {
                tests.RemoveAt(i);
            }
        }
    }

    /// <summary>Orders each suite's children by tier, unless the project orders them itself with [Order].</summary>
    private void Order(ITest suite, Ranker ranker)
    {
        var tests = suite.Tests;
        if (!tests.Any(test => test.Properties.ContainsKey(PropertyNames.Order)))
        {
            var ordered = tests
                .Select((test, index) => (Test: test, Index: index))
                .OrderBy(entry => entry.Test.IsSuite
                    ? ranker.GroupKey(entry.Test.FullName, Leaves(entry.Test).Select(Info))
                    : ranker.SortKey(Info(entry.Test).Key, Info(entry.Test).File))
                .ThenBy(entry => entry.Index)
                .Select(entry => entry.Test)
                .ToList();
            for (var i = 0; i < ordered.Count; i++)
            {
                ordered[i].Properties.Set(PropertyNames.Order, i);
            }
        }

        foreach (var test in tests.Where(test => test.IsSuite))
        {
            Order(test, ranker);
        }
    }

    private (string Key, string? File) Info(ITest test) => _all[test];
}
