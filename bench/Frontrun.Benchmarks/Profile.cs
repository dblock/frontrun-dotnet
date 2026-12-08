using System.Text.RegularExpressions;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

namespace Frontrun.Benchmarks;

/// <summary>The sizes and the time to spend, from <c>BENCH_PROFILE</c>: <c>full</c> by default, or <c>quick</c>.</summary>
internal static class Profile
{
    public static readonly bool Quick = Environment.GetEnvironmentVariable("BENCH_PROFILE") switch
    {
        null or "" or "full" => false,
        "quick" => true,
        var other => throw new InvalidOperationException($"BENCH_PROFILE must be quick or full, not \"{other}\"."),
    };

    /// <summary>Gets the folder that holds the generated repositories, deleted at the end.</summary>
    public static readonly string Root = Path.Combine(Path.GetTempPath(), "frontrun-bench", Guid.NewGuid().ToString("N"));

    /// <summary>Gets the Frontrun repository root, which holds Frontrun.slnx.</summary>
    public static readonly string Source = FindSource();

    /// <summary>Gets the xUnit version that this repository tests with.</summary>
    public static readonly string XunitVersion =
        Regex.Match(File.ReadAllText(Path.Combine(Source, "Directory.Packages.props")), "<PackageVersion Include=\"xunit.v3\" Version=\"([^\"]+)\"").Groups[1].Value;

    public static IEnumerable<int> PhaseSizes => Quick ? [100, 1000] : [100, 1000, 5000];

    public static IEnumerable<int> RunSizes => Quick ? [100] : [100, 1000];

    /// <summary>Gets the configuration of the in-process phases, which take microseconds to milliseconds.</summary>
    public static IConfig Phases => Config(Quick
        ? Job.Default.WithWarmupCount(2).WithIterationCount(5).WithIterationTime(Perfolizer.Horology.TimeInterval.FromMilliseconds(200))
        : Job.Default);

    /// <summary>Gets the configuration of whole runs, which take about a second each.</summary>
    public static IConfig Runs => Config(Job.Default.WithWarmupCount(1).WithIterationCount(Quick ? 3 : 10));

    /// <summary>Stops a benchmark when what it would time does not work.</summary>
    public static void Expect(bool condition, string expectation)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Expected {expectation}.");
        }
    }

    // Runs in this process, so that each size generates and builds its repository once.
    private static IConfig Config(Job job) => DefaultConfig.Instance
        .AddJob(job.WithToolchain(InProcessEmitToolchain.Instance).WithId(Quick ? "Quick" : "Full"))
        .AddExporter(MarkdownExporter.GitHub)
        .WithArtifactsPath(Path.Combine(Source, "artifacts", "benchmarks"))
        .WithOptions(ConfigOptions.DisableLogFile);

    private static string FindSource()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Frontrun.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("Expected the benchmarks to run from a Frontrun checkout.");
    }
}
