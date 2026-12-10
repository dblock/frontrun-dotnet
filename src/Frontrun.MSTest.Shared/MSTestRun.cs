using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using Frontrun.Core;

namespace Frontrun.MSTest;

// The code that every MSTest version shares, compiled into both Frontrun.MSTest.dll for MSTest 4 and Frontrun.MSTest.V3.dll for MSTest 3. It uses only types that have the same names and members in both, and keeps what differs between versions in each one's hooks.

/// <summary>The state of one assembly's run, which the hooks use. MSTest runs tests in its own order, so Frontrun only picks them.</summary>
internal sealed class MSTestRun
{
    /// <summary>The reason MSTest reports for a test that <c>FRONTRUN_ONLY</c> skips.</summary>
    public const string Skipped = "Frontrun did not pick this test.";

    private static readonly ConcurrentDictionary<Assembly, Lazy<MSTestRun?>> Runs = new();

    private readonly Session _session;
    private readonly IReadOnlyDictionary<string, (string Key, string? File, bool Runnable)> _tests;
    private readonly ConcurrentDictionary<TestContext, Running> _running = new();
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

    /// <summary>Starts recording a test's coverage.</summary>
    /// <param name="key">The test's key, the full name of its class and its method name.</param>
    public Running Start(string key)
    {
        _started.TryAdd(key, 0);
        return new Running(key, Recorder.Begin(), Stopwatch.GetTimestamp());
    }

    /// <summary>Records a test's coverage and result.</summary>
    /// <param name="running">The test that <see cref="Start"/> returned.</param>
    /// <param name="outcome">The test's outcome.</param>
    public void Stop(Running running, UnitTestOutcome outcome)
    {
        var file = _tests.TryGetValue(running.Key, out var test) ? test.File : null;
        _session.Covered(running.Key, file, running.Scope);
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

    public void Initialize(TestContext context) => _running[context] = Start(Key(context));

    public void Cleanup(TestContext context)
    {
        if (_running.TryRemove(context, out var running))
        {
            Stop(running, context.CurrentTestOutcome);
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

    /// <summary>A test whose coverage is being recorded.</summary>
    /// <param name="Key">The test's key.</param>
    /// <param name="Scope">The scope that records the test's coverage.</param>
    /// <param name="Start">The test's start time.</param>
    internal readonly record struct Running(string Key, Recorder.Scope Scope, long Start);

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
