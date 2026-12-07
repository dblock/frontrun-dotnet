using System.Diagnostics;

namespace Frontrun.Tests;

/// <summary>A Git repository in a temporary folder, deleted on dispose.</summary>
internal sealed class TempRepo : IDisposable
{
    public TempRepo(bool init = true)
    {
        Root = Path.Combine(Path.GetTempPath(), "frontrun-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        Root = Core.Git.RealPath(Root);
        if (init)
        {
            Git("init", "-q", "-b", "master");
        }
    }

    public string Root { get; }

    public string PathOf(string path) => Path.Combine(Root, path);

    public TempRepo Write(string path, string content)
    {
        var file = PathOf(path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
        return this;
    }

    public string Commit(string message = "Commit.")
    {
        Git("add", "-A");
        Git("-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false", "commit", "-q", "--allow-empty", "-m", message);
        return Git("rev-parse", "HEAD").Trim();
    }

    public string Git(params string[] args)
    {
        var info = new ProcessStartInfo("git") { WorkingDirectory = Root, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"git {string.Join(' ', args)} failed: {error.Result}");
        }

        return output;
    }

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(Root, recursive: true);
    }
}
