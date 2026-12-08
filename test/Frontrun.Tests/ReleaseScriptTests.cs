using System.Diagnostics;

namespace Frontrun.Tests;

/// <summary>Runs scripts/release.cs on a copy of the version and changelog.</summary>
public sealed class ReleaseScriptTests : IDisposable
{
    private const string Props = "<Project>\n  <PropertyGroup>\n    <Version>0.1.0</Version>\n  </PropertyGroup>\n</Project>\n";

    private static readonly string Changelog = """
        # Changelog

        ## 0.1.0 (Next)

        - [#2](https://github.com/dblock/frontrun-dotnet/pull/2): First - [@dblock](https://github.com/dblock).
        - [#3](https://github.com/dblock/frontrun-dotnet/pull/3): Second - [@dblock](https://github.com/dblock).
        - Your contribution here.

        ## 0.0.1 (2026/01/02)

        - Older.

        """.ReplaceLineEndings("\n");

    private static readonly string Today = DateTime.UtcNow.ToString("yyyy'/'MM'/'dd", System.Globalization.CultureInfo.InvariantCulture);

    private readonly TempRepo _folder = new(init: false);

    public ReleaseScriptTests()
    {
        _folder.Write("Directory.Build.props", Props).Write("CHANGELOG.md", Changelog);
    }

    [Fact]
    public void PreparesTheNextSection()
    {
        var (code, output) = Run("prepare", "", "notes.md");

        Assert.Equal(0, code);
        Assert.Equal("0.1.0", output.Trim());
        Assert.Equal(
            $"""
            # Changelog

            ## 0.1.0 ({Today})

            - [#2](https://github.com/dblock/frontrun-dotnet/pull/2): First - [@dblock](https://github.com/dblock).
            - [#3](https://github.com/dblock/frontrun-dotnet/pull/3): Second - [@dblock](https://github.com/dblock).

            ## 0.0.1 (2026/01/02)

            - Older.

            """.ReplaceLineEndings("\n"),
            Read("CHANGELOG.md"));
        Assert.Equal(
            "- [#2](https://github.com/dblock/frontrun-dotnet/pull/2): First - [@dblock](https://github.com/dblock).\n- [#3](https://github.com/dblock/frontrun-dotnet/pull/3): Second - [@dblock](https://github.com/dblock).\n",
            Read("notes.md"));
        Assert.Equal(Props, Read("Directory.Build.props"));
    }

    [Fact]
    public void PreparesAnotherVersion()
    {
        var (code, output) = Run("prepare", "0.2.0");

        Assert.Equal(0, code);
        Assert.Equal("0.2.0", output.Trim());
        Assert.Contains($"## 0.2.0 ({Today})", Read("CHANGELOG.md"), StringComparison.Ordinal);
        Assert.Contains("<Version>0.2.0</Version>", Read("Directory.Build.props"), StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsAVersionThatIsNotNumeric()
    {
        Assert.Equal((1, "Version 0.2.0-beta is not a numeric version such as 1.2.3.\n"), Run("prepare", "0.2.0-beta"));
        Assert.Equal(Changelog, Read("CHANGELOG.md"));
    }

    [Fact]
    public void RejectsASectionWithoutEntries()
    {
        _folder.Write("CHANGELOG.md", "# Changelog\n\n## 0.1.0 (Next)\n\n- Your contribution here.\n");

        Assert.Equal((1, "CHANGELOG.md has no entries for 0.1.0.\n"), Run("prepare"));
    }

    [Fact]
    public void RejectsAMissingNextSection()
    {
        _folder.Write("Directory.Build.props", Props.Replace("0.1.0", "0.3.0", StringComparison.Ordinal));

        Assert.Equal((1, "CHANGELOG.md has no \"## 0.3.0 (Next)\" section.\n"), Run("prepare"));
    }

    [Fact]
    public void RejectsMissingVersion()
    {
        _folder.Write("Directory.Build.props", "<Project />\n");

        Assert.Equal((1, "Directory.Build.props has no <Version>.\n"), Run("next"));
    }

    [Fact]
    public void StartsTheNextVersion()
    {
        Assert.Equal(0, Run("prepare").Code);

        var (code, output) = Run("next");

        Assert.Equal(0, code);
        Assert.Equal("0.1.1", output.Trim());
        Assert.StartsWith($"# Changelog\n\n## 0.1.1 (Next)\n\n- Your contribution here.\n\n## 0.1.0 ({Today})\n", Read("CHANGELOG.md"), StringComparison.Ordinal);
        Assert.Contains("<Version>0.1.1</Version>", Read("Directory.Build.props"), StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsTheNextVersionBeforeARelease()
    {
        Assert.Equal((1, "CHANGELOG.md has an unreleased 0.1.0 section.\n"), Run("next"));
    }

    [Fact]
    public void RejectsTheNextVersionOfAVersionThatIsNotNumeric()
    {
        _folder.Write("Directory.Build.props", Props.Replace("0.1.0", "next", StringComparison.Ordinal));

        Assert.Equal((1, "Version next is not a numeric version such as 1.2.3.\n"), Run("next"));
    }

    [Fact]
    public void RejectsAChangelogWithoutSections()
    {
        _folder.Write("CHANGELOG.md", "# Changelog\n");

        Assert.Equal((1, "CHANGELOG.md has no release sections.\n"), Run("next"));
    }

    [Fact]
    public void PrintsUsage()
    {
        Assert.Equal((1, "Usage: dotnet run scripts/release.cs prepare [<version>] [<notes-file>], or next.\n"), Run("publish"));
    }

    public void Dispose() => _folder.Dispose();

    private string Read(string path) => File.ReadAllText(_folder.PathOf(path)).ReplaceLineEndings("\n");

    private (int Code, string Output) Run(params string[] args)
    {
        var info = new ProcessStartInfo("dotnet") { WorkingDirectory = _folder.Root, RedirectStandardOutput = true, RedirectStandardError = true };
        info.ArgumentList.Add("run");
        info.ArgumentList.Add(Path.Combine(InstrumentedSample.Root, "scripts", "release.cs"));
        info.ArgumentList.Add("--");
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        foreach (var name in info.Environment.Keys.Where(name => name.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            info.Environment.Remove(name);
        }

        info.Environment["DOTNET_ROLL_FORWARD"] = "Major";
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, (output + error.Result).ReplaceLineEndings("\n"));
    }
}
