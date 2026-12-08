namespace Frontrun.Core;

/// <summary>Collects one run's results and coverage, and writes them when it ends.</summary>
/// <param name="settings">The project's settings.</param>
/// <param name="framework">The framework recorded with the coverage.</param>
/// <param name="git">The repository.</param>
/// <param name="instrumented">Gets whether instrumented code ran, which is <see cref="Recorder.Instrumented"/> by default.</param>
internal sealed class Run(Settings settings, string framework, Git git, Func<bool>? instrumented = null)
{
    private readonly Dictionary<string, TestResult> _results = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TestCoverage> _coverage = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private string? _head;

    public Store Store { get; } = new(settings.DataPath);

    public bool Recording { get; private set; }

    /// <summary>Starts recording coverage when this is a full run on a clean commit.</summary>
    /// <param name="full">Whether every test runs.</param>
    public void Start(bool full)
    {
        Recording = false;
        if (!full || !settings.Records)
        {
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

    /// <summary>Records lines a test ran, by file relative to the repository root, adding to any recorded before.</summary>
    public void Covered(string key, string? file, Dictionary<string, int[]> lines)
    {
        if (!Recording)
        {
            return;
        }

        lock (_lock)
        {
            if (_coverage.TryGetValue(key, out var previous))
            {
                var merged = new Dictionary<string, int[]>(previous.Lines, StringComparer.Ordinal);
                foreach (var (path, numbers) in lines)
                {
                    merged[path] = merged.TryGetValue(path, out var existing) ? [.. existing.Union(numbers).Order()] : numbers;
                }

                lines = merged;
            }

            _coverage[key] = new TestCoverage(file ?? previous?.File, lines);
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
            if (!Recording || !complete || !passed || _head is null || git.Head() != _head)
            {
                return;
            }

            // Instrumented assemblies register when their code first runs, so this is known only at the end.
            if ((instrumented ?? (() => Recorder.Instrumented))())
            {
                Store.WriteBaseline(_head, framework, Environment.Version.Major, _coverage);
            }
            else
            {
                Log.WarnOnce("no instrumented code was found, so no coverage is recorded.");
            }
        }
    }

    private bool IsClean()
    {
        var data = git.Relative(settings.DataPath);
        return git.Available && git.IsClean(data is null ? [] : [data]);
    }
}
