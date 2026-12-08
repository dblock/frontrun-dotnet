using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using Frontrun.Benchmarks;

// Usage: dotnet run -c Release --project bench/Frontrun.Benchmarks [-- <BenchmarkDotNet options such as --filter>]
// BENCH_PROFILE=quick runs fewer sizes for less time.
Summary[] summaries;
try
{
    summaries = [BenchmarkRunner.Run<PhaseBenchmarks>(Profile.Phases, args), BenchmarkRunner.Run<RunBenchmarks>(Profile.Runs, args)];
}
finally
{
    if (Directory.Exists(Profile.Root))
    {
        Directory.Delete(Profile.Root, recursive: true);
    }
}

// A benchmark whose checks fail has no results.
var failed = summaries.SelectMany(summary => summary.Reports).Where(report => !report.Success).ToList();
foreach (var report in failed)
{
    Console.Error.WriteLine($"{report.BenchmarkCase.DisplayInfo} failed.");
}

return failed.Count == 0 && summaries.All(summary => !summary.HasCriticalValidationErrors) ? 0 : 1;
