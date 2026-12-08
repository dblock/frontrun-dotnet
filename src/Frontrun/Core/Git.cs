using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Frontrun.Core;

/// <summary>Lines removed from the old file at <see cref="OldStart"/>, and lines added in their place.</summary>
internal sealed record Hunk(int OldStart, int OldCount, List<string> Removed, List<string> Added);

/// <summary>How a file changed.</summary>
internal enum FileStatus
{
    Modified,
    Added,
    Deleted,
    Binary,
}

/// <summary>A file's change, with its path relative to the repository root.</summary>
internal sealed record FileDiff(string Path, List<Hunk> Hunks)
{
    public FileStatus Status { get; set; } = FileStatus.Modified;
}

/// <summary>Runs the Git commands Frontrun needs, in the repository that holds a folder.</summary>
internal sealed partial class Git
{
    private readonly string _directory;
    private string? _root;
    private bool _resolved;

    public Git(string directory) => _directory = directory;

    /// <summary>Gets the repository root, or null outside a repository or without Git.</summary>
    public string? Root
    {
        get
        {
            if (!_resolved)
            {
                var (output, ok) = Run(_directory, "rev-parse", "--show-toplevel");
                _root = ok && output.Trim().Length > 0 ? RealPath(output.Trim()) : null;
                _resolved = true;
            }

            return _root;
        }
    }

    public bool Available => Root is not null;

    /// <summary>Gets the commit <c>HEAD</c> points at, or null.</summary>
    public string? Head()
    {
        var (output, ok) = RunInRoot("rev-parse", "HEAD");
        return ok ? output.Trim() : null;
    }

    /// <summary>Gets whether the working tree has no changes, ignoring the given paths relative to the root, and the commit <c>HEAD</c> points at, with one Git process.</summary>
    public (bool Clean, string? Head) Status(IEnumerable<string> exclude)
    {
        var (output, ok) = RunInRoot(["status", "--porcelain=v2", "--branch", "--untracked-files=all", "--", ".", .. exclude.Select(path => $":(exclude){path}")]);
        if (!ok)
        {
            return (false, null);
        }

        // Header lines start with "# ", and every other line is a change.
        string? head = null;
        var clean = true;
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith("# branch.oid ", StringComparison.Ordinal))
            {
                head = line["# branch.oid ".Length..].Trim() is var oid && oid != "(initial)" ? oid : null;
            }
            else if (!line.StartsWith("# ", StringComparison.Ordinal))
            {
                clean = false;
            }
        }

        return (clean, head);
    }

    /// <summary>Gets whether a commit exists, after fetching it from origin when it does not.</summary>
    public bool EnsureCommit(string sha) =>
        HasCommit(sha) || (RunInRoot("fetch", "--quiet", "--depth=1", "origin", sha).Ok && HasCommit(sha));

    /// <summary>Gets the changes from a commit to the working tree, numbered by the lines of that commit.</summary>
    public IReadOnlyList<FileDiff> Diff(string sha) => TryDiff(sha) ?? throw new FrontrunException($"git diff {sha} failed.");

    /// <summary>Gets the changes from a commit to the working tree, or null when Git fails, such as when the commit is missing.</summary>
    public IReadOnlyList<FileDiff>? TryDiff(string sha)
    {
        var (output, ok) = RunInRoot("diff", "-U0", "--no-renames", "--no-color", "--no-ext-diff", "--src-prefix=a/", "--dst-prefix=b/", sha, "--");
        return ok ? Parse(output) : null;
    }

    /// <summary>Gets the files Git does not track and does not ignore, relative to the root.</summary>
    public IReadOnlyList<string> Untracked()
    {
        var (output, ok) = RunInRoot("ls-files", "--others", "--exclude-standard", "-z");
        return ok ? output.Split('\0', StringSplitOptions.RemoveEmptyEntries) : [];
    }

    /// <summary>Gets a path relative to the repository root with <c>/</c> separators, or null outside it.</summary>
    public string? Relative(string path)
    {
        if (Root is null)
        {
            return null;
        }

        var relative = Path.GetRelativePath(Root, RealPath(path));
        return relative == "." || relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative)
            ? null
            : relative.Replace('\\', '/');
    }

    /// <summary>Gets an absolute path with symbolic links resolved, such as <c>/private/var</c> for <c>/var</c> on macOS.</summary>
    public static string RealPath(string path)
    {
        var full = Path.GetFullPath(path);
        var current = Path.GetPathRoot(full)!;
        foreach (var part in full[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (info.Exists && info.LinkTarget is { } target)
            {
                current = RealPath(Path.GetFullPath(target, Path.GetDirectoryName(current)!));
            }
        }

        return current;
    }

    /// <summary>Parses <c>git diff -U0</c> output.</summary>
    public static List<FileDiff> Parse(string text)
    {
        var files = new List<FileDiff>();
        var inHunk = false;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (FileHeader().Match(line) is { Success: true } file)
            {
                files.Add(new FileDiff(file.Groups[2].Value, []));
                inHunk = false;
            }
            else if (HunkHeader().Match(line) is { Success: true } hunk && files.Count > 0)
            {
                var count = hunk.Groups[2].Success ? int.Parse(hunk.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
                files[^1].Hunks.Add(new Hunk(int.Parse(hunk.Groups[1].Value, CultureInfo.InvariantCulture), count, [], []));
                inHunk = true;
            }
            else if (inHunk)
            {
                var current = files[^1].Hunks[^1];
                if (line.StartsWith('-'))
                {
                    current.Removed.Add(line[1..]);
                }
                else if (line.StartsWith('+'))
                {
                    current.Added.Add(line[1..]);
                }
            }
            else if (files.Count > 0)
            {
                if (line.StartsWith("new file mode", StringComparison.Ordinal))
                {
                    files[^1].Status = FileStatus.Added;
                }
                else if (line.StartsWith("deleted file mode", StringComparison.Ordinal))
                {
                    files[^1].Status = FileStatus.Deleted;
                }
                else if (line.StartsWith("Binary files ", StringComparison.Ordinal))
                {
                    files[^1].Status = FileStatus.Binary;
                }
            }
        }

        return files;
    }

    private bool HasCommit(string sha) => RunInRoot("cat-file", "-e", $"{sha}^{{commit}}").Ok;

    private (string Output, bool Ok) RunInRoot(params string[] args) =>
        Root is null ? ("", false) : Run(Root, args);

    private static (string Output, bool Ok) Run(string directory, params string[] args)
    {
        var info = new ProcessStartInfo("git")
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            StandardOutputEncoding = Encoding.UTF8,
        };
        info.ArgumentList.Add("-c");
        info.ArgumentList.Add("core.quotepath=off");
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        try
        {
            using var process = Process.Start(info)!;
            process.StandardInput.Close();
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            error.Wait();
            return (output, process.ExitCode == 0);
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException)
        {
            return ("", false);
        }
    }

    [GeneratedRegex(@"^diff --git a/(.*) b/(.*)$")]
    private static partial Regex FileHeader();

    [GeneratedRegex(@"^@@ -(\d+)(?:,(\d+))? \+\d+(?:,\d+)? @@")]
    private static partial Regex HunkHeader();
}
