using System.Text.RegularExpressions;

namespace Frontrun.Core;

/// <summary>The changes since the baseline: tests that ran changed lines, changed test files, and changes no test maps.</summary>
internal sealed partial class Changes
{
    private readonly Settings _settings;
    private readonly Git _git;
    private readonly IReadOnlySet<string> _testFiles;
    private readonly string? _settingsFile;
    private readonly string? _dataDir;
    private readonly CoverageIndex? _index;

    /// <param name="settings">The settings.</param>
    /// <param name="store">The data.</param>
    /// <param name="git">The repository.</param>
    /// <param name="testFiles">The files that hold tests, relative to the repository root.</param>
    /// <param name="dotnet">The major version of the running .NET.</param>
    public Changes(Settings settings, Store store, Git git, IReadOnlySet<string> testFiles, int dotnet)
    {
        _settings = settings;
        _git = git;
        _testFiles = testFiles;
        Problem = FindProblem(store, git, dotnet);
        if (Problem is not null)
        {
            return;
        }

        // Lists untracked files while Git diffs, and looks for the commit only when the diff fails, which saves a Git process on every run.
        var untracked = Task.Run(git.Untracked);
        var sha = store.Baseline!.Sha;
        var diffs = git.TryDiff(sha);
        if (diffs is null)
        {
            if (!git.EnsureCommit(sha))
            {
                Problem = $"the baseline commit {sha[..Math.Min(12, sha.Length)]} is not available";
                return;
            }

            diffs = git.Diff(sha);
        }

        _settingsFile = git.Relative(settings.File);
        _dataDir = git.Relative(settings.DataPath);
        _index = new CoverageIndex(store.Coverage);
        foreach (var diff in diffs)
        {
            AddDiff(diff);
        }

        foreach (var path in untracked.Result)
        {
            AddNew(path);
        }
    }

    /// <summary>Gets the tests that ran a changed line.</summary>
    public HashSet<string> Affected { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the changed test files.</summary>
    public HashSet<string> TestFiles { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets changes no test maps, with the reason, in the order found.</summary>
    public List<KeyValuePair<string, string>> Unmapped { get; } = [];

    /// <summary>Gets every changed path that is not ignored.</summary>
    public List<string> Paths { get; } = [];

    /// <summary>Gets why the changes cannot be read, or null.</summary>
    public string? Problem { get; }

    /// <summary>Gets why the changes cannot select tests, or null when they can.</summary>
    public string? FullReason => Problem ?? (Unmapped.Count == 0 ? null : $"{Unmapped[0].Key} {Unmapped[0].Value}");

    private static string? FindProblem(Store store, Git git, int dotnet)
    {
        if (store.BaselineProblem(dotnet) is { } problem)
        {
            return problem;
        }

        return git.Available ? null : "Git is not available";
    }

    private void AddDiff(FileDiff diff)
    {
        if (!Tracked(diff.Path) || IsTestFile(diff.Path))
        {
            return;
        }

        if (!diff.Path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
        {
            AddUnmapped(diff.Path, "is not a C# file");
        }
        else if (diff.Status is FileStatus.Added or FileStatus.Binary)
        {
            AddUnmapped(diff.Path, diff.Status == FileStatus.Added ? "is new" : "is binary");
        }
        else
        {
            foreach (var hunk in diff.Hunks)
            {
                AddHunk(diff.Path, hunk);
            }
        }
    }

    private void AddNew(string path)
    {
        if (Tracked(path) && !IsTestFile(path))
        {
            AddUnmapped(path, "is new");
        }
    }

    // Records a changed path, and whether it still needs mapping.
    private bool Tracked(string path)
    {
        if (IsData(path) || Glob.IsMatch(_settings.Ignore, path))
        {
            return false;
        }

        Paths.Add(path);
        if (path == _settingsFile || Glob.IsMatch(_settings.FullRun, path))
        {
            AddUnmapped(path, "always means a full run");
            return false;
        }

        return true;
    }

    private bool IsData(string path) =>
        _dataDir is not null && (path == _dataDir || path.StartsWith(_dataDir + "/", StringComparison.Ordinal));

    private bool IsTestFile(string path)
    {
        if (!_testFiles.Contains(path))
        {
            return false;
        }

        TestFiles.Add(path);
        return true;
    }

    private void AddHunk(string path, Hunk hunk)
    {
        if (hunk.Removed.Concat(hunk.Added).All(IsBlankOrComment))
        {
            return;
        }

        int[] lines = hunk.OldCount == 0
            ? [hunk.OldStart, hunk.OldStart + 1]
            : [.. Enumerable.Range(hunk.OldStart, hunk.OldCount)];
        var keys = _index!.Keys(path, lines);
        if (keys.Contains(Recorder.Ambient))
        {
            AddUnmapped(path, $"changes line {Math.Max(lines[0], 1)}, which runs outside tests");
        }
        else if (keys.Count > 0)
        {
            Affected.UnionWith(keys);
        }
        else
        {
            AddUnmapped(path, $"changes line {Math.Max(lines[0], 1)}, which no test runs");
        }
    }

    private void AddUnmapped(string path, string reason)
    {
        if (!Unmapped.Any(entry => entry.Key == path))
        {
            Unmapped.Add(new(path, reason));
        }
    }

    /// <summary>Gets whether a C# line is blank, a <c>//</c> comment, a one-line <c>/* */</c> comment, or a region directive.</summary>
    public static bool IsBlankOrComment(string line) => BlankOrComment().IsMatch(line);

    [GeneratedRegex(@"^\s*(//.*|/\*.*\*/\s*|#\s*(end)?region\b.*)?$")]
    private static partial Regex BlankOrComment();
}
