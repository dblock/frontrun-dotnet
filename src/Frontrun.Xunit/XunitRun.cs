using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Frontrun.Core;
using Xunit.Sdk;
using Xunit.v3;

namespace Frontrun.Xunit;

/// <summary>The state of one assembly's run, which the orderers and the probes read.</summary>
internal sealed class XunitRun
{
    private static XunitRun? _current;

    private readonly ConcurrentDictionary<string, Recorder.Scope> _scopes = new(StringComparer.Ordinal);
    private readonly ConditionalWeakTable<ITestCase, Recorder.Scope> _cache = [];
    private readonly Dictionary<string, List<(string Key, string? File)>> _groups = new(StringComparer.Ordinal);
    private readonly Func<ITestCase, Recorder.Scope> _scopeOf;

    public XunitRun(Session session, IEnumerable<IXunitTestCase> testCases)
    {
        Session = session;
        _scopeOf = testCase => Scope(testCase.UniqueID);
        foreach (var testCase in testCases)
        {
            var test = (testCase.TestCaseDisplayName, session.Relative(testCase.SourceFilePath));
            foreach (var group in new[] { testCase.TestCollection.UniqueID, testCase.TestClass?.UniqueID, testCase.TestMethod?.UniqueID }.OfType<string>())
            {
                if (!_groups.TryGetValue(group, out var members))
                {
                    _groups[group] = members = [];
                }

                members.Add(test);
            }
        }
    }

    /// <summary>Gets or sets the run in progress, which the orderers use.</summary>
    public static XunitRun? Current
    {
        get => Volatile.Read(ref _current);
        set => Volatile.Write(ref _current, value);
    }

    public Session Session { get; }

    public Ranker? Ranker => Session.Plan?.Ranker;

    /// <summary>Gets the scope of a test case by its unique ID, creating it on first use.</summary>
    public Recorder.Scope Scope(string id) => _scopes.GetOrAdd(id, _ => new Recorder.Scope());

    /// <summary>Stops tracking a test case, and gets its scope.</summary>
    public Recorder.Scope? Remove(string id) => _scopes.TryRemove(id, out var scope) ? scope : null;

    /// <summary>Finds the scope of the test running in this execution context, including its constructor and Dispose.</summary>
    public Recorder.Scope? Resolve() =>
        global::Xunit.TestContext.Current.TestCase is { } testCase ? _cache.GetValue(testCase, key => _scopeOf(key)) : null;

    /// <summary>Gets the tests in a collection, class, or method.</summary>
    public IReadOnlyList<(string Key, string? File)> Members(string id) => _groups.TryGetValue(id, out var members) ? members : [];
}
