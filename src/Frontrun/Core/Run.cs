namespace Frontrun.Core;

/// <summary>Collects one run's results and coverage, and writes them when it ends.</summary>
internal sealed class Run(Settings settings, string framework, Git git)
{
    private readonly Dictionary<string, TestResult> _results = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TestCoverage> _coverage = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private string? _head;

    public Store Store { get; } = new(settings.DataPath);

    public bool Recording { get; private set; }

    /// <summary>Starts recording coverage when this is a full run on a clean commit.</summary>
    /// <param name="full">Whether every test runs.</param>
    /// <param name="coverage">Whether instrumented code reports coverage.</param>
    public void Start(bool full, bool coverage)
    {
        Recording = false;
        if (!full || !settings.Records)
        {
            return;
        }

        if (!coverage)
        {
            Log.WarnOnce("no instrumented code was found, so no coverage is recorded.");
            return;
        }

        if (!IsClean())
        {
            Log.WarnOnce("the working tree has changes, so no coverage is recorded.");
            return;
        }

        _head = git.Head();
        Recording = _head is not null;
    }

    /// <summary>Records the lines a test ran, by file relative to the repository root.</summary>
    public void Covered(string key, string? file, Dictionary<string, int[]> lines)
    {
        if (!Recording)
        {
            return;
        }

        lock (_lock)
        {
            _coverage[key] = new TestCoverage(file, lines);
        }
    }

    public void Result(string key, string? file, bool passed, double duration)
    {
        lock (_lock)
        {
            // A test that runs more than once, such as a retry, passed only if every run passed.
            var previous = _results.GetValueOrDefault(key);
            _results[key] = new TestResult(file, passed && (previous?.Passed ?? true), duration + (previous?.Duration ?? 0));
        }
    }

    /// <summary>Updates the history, and the baseline after a complete passing run.</summary>
    /// <param name="complete">Whether every test ran.</param>
    /// <param name="passed">Whether every test passed.</param>
    public void Finish(bool complete, bool passed)
    {
        lock (_lock)
        {
            Store.UpdateHistory(_results, complete ? _results.Keys.ToHashSet(StringComparer.Ordinal) : null);
            if (Recording && complete && passed && _head is not null && git.Head() == _head)
            {
                Store.WriteBaseline(_head, framework, Environment.Version.Major, _coverage);
            }
        }
    }

    private bool IsClean()
    {
        var data = git.Relative(settings.DataPath);
        return git.Available && git.IsClean(data is null ? [] : [data]);
    }
}
