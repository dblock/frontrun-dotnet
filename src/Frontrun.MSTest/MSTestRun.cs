using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using Frontrun.Core;

namespace Frontrun.MSTest;

/// <summary>The state of one assembly's run, which the hooks use. MSTest runs tests in its own order, so Frontrun only picks them.</summary>
internal sealed class MSTestRun
{
    /// <summary>The reason MSTest reports for a test that <c>FRONTRUN_ONLY</c> skips.</summary>
    public const string Skipped = "Frontrun did not pick this test.";

    private static readonly ConcurrentDictionary<Assembly, Lazy<MSTestRun?>> Runs = new();

    private readonly Session _session;
    private readonly IReadOnlyDictionary<string, (string Key, string? File, bool Runnable)> _tests;
    private readonly ConcurrentDictionary<TestContext, (string Key, Recorder.Scope Scope, long Start)> _running = new();
    private readonly ConcurrentDictionary<string, byte> _started = new(StringComparer.Ordinal);
    private readonly bool _full;
    private int _failed;
    private int _finished;

    private MSTestRun(Session session, IReadOnlyDictionary<string, (string Key, string? File, bool Runnable)> tests)
    {
        _session = session;
        _tests = tests;
        session.Load([.. tests.Values.Select(test => (test.Key, test.File))], seed: 0);
        _full = session.Selection is null;
        session.Start(_full);
    }

    /// <summary>Gets the run of a test assembly, which starts when MSTest first asks about one of its tests, or null when Frontrun is off.</summary>
    public static MSTestRun? For(Assembly assembly) => Runs.GetOrAdd(assembly, loaded => new Lazy<MSTestRun?>(() =>
    {
        var run = Load(loaded);
        if (run is not null)
        {
            // MSTest has no hook after the last test that a package can add, so the run ends when the test host exits.
            AppDomain.CurrentDomain.ProcessExit += (_, _) => run.Finish();
        }

        return run;
    })).Value;

    /// <summary>Opens a session for an assembly's tests, or returns null when Frontrun is off.</summary>
    public static MSTestRun? Load(Assembly assembly, IReadOnlyDictionary<string, string>? env = null, Func<bool>? instrumented = null)
    {
        if (Session.Open(assembly, "mstest", "MSTest", env, instrumented) is not { } session)
        {
            return null;
        }

        var sources = Sources.Load(assembly);
        var tests = new Dictionary<string, (string Key, string? File, bool Runnable)>(StringComparer.Ordinal);
        foreach (var (type, method) in Tests(assembly))
        {
            // Overloads and data rows share a name, so they count as one test.
            var key = $"{type.FullName}.{method.Name}";
            var runnable = !type.IsDefined(typeof(ConditionBaseAttribute), inherit: true) && !method.IsDefined(typeof(ConditionBaseAttribute), inherit: true);
            tests.TryAdd(key, (key, session.Relative(sources.File(method)), runnable));
        }

        return new MSTestRun(session, tests);
    }

    public bool Includes(string key) => !_tests.TryGetValue(key, out var test) || _session.Includes(test.Key, test.File);

    public void Initialize(TestContext context)
    {
        var key = Key(context);
        _started.TryAdd(key, 0);
        _running[context] = (key, Recorder.Begin(), Stopwatch.GetTimestamp());
    }

    public void Cleanup(TestContext context)
    {
        if (!_running.TryRemove(context, out var running))
        {
            return;
        }

        var file = _tests.TryGetValue(running.Key, out var test) ? test.File : null;
        _session.Covered(running.Key, file, running.Scope);
        var outcome = context.CurrentTestOutcome;
        if (outcome is UnitTestOutcome.Failed or UnitTestOutcome.Error or UnitTestOutcome.Timeout or UnitTestOutcome.Aborted)
        {
            Interlocked.Increment(ref _failed);
        }

        // An inconclusive test, such as one that called Assert.Inconclusive, has no result.
        if (outcome != UnitTestOutcome.Inconclusive)
        {
            _session.Result(running.Key, file, passed: outcome == UnitTestOutcome.Passed, duration: Stopwatch.GetElapsedTime(running.Start).TotalSeconds);
        }
    }

    /// <summary>Writes the run's data once, if any test ran.</summary>
    public void Finish()
    {
        if (_started.IsEmpty || Interlocked.Exchange(ref _finished, 1) == 1)
        {
            return;
        }

        // MSTest's own filters, such as --filter, and errors in class setup are known only from which tests started.
        var complete = _full && _tests.Values.All(test => !test.Runnable || _started.ContainsKey(test.Key));
        _session.Finish(complete, passed: _failed == 0);
    }

    private static string Key(TestContext context) => $"{context.FullyQualifiedTestClassName}.{context.TestName}";

    /// <summary>Finds the test methods of an assembly's test classes, including the ones they inherit, as MSTest does.</summary>
    private static IEnumerable<(Type Type, MethodInfo Method)> Tests(Assembly assembly)
    {
        Type[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            types = [.. e.Types.OfType<Type>()];
        }

        return types
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false } && type.IsDefined(typeof(TestClassAttribute), inherit: true))
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(method => method.IsDefined(typeof(TestMethodAttribute), inherit: true))
                .Select(method => (type, method)));
    }
}
