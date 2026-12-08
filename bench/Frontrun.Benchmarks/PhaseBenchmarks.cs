using System.Globalization;
using BenchmarkDotNet.Attributes;
using Frontrun.Core;

namespace Frontrun.Benchmarks;

/// <summary>Times each phase of a run in process, on a generated repository with a coverage map and a history.</summary>
public class PhaseBenchmarks
{
    private static readonly Dictionary<int, (ShopRepo Repo, int Module)> Repos = [];

    private ShopRepo _repo = null!;
    private int _module;
    private Settings _settings = null!;
    private HashSet<string> _testFiles = null!;
    private Dictionary<string, TestCoverage> _coverage = null!;
    private Plan _plan = null!;
    private List<(string Key, string File)> _tests = null!;
    private string _output = null!;

    [ParamsSource(nameof(Sizes))]
    public int Tests { get; set; }

    public static IEnumerable<int> Sizes => Profile.PhaseSizes;

    [GlobalSetup]
    public void Setup()
    {
        if (!Repos.TryGetValue(Tests, out var cached))
        {
            var repo = ShopRepo.Create(Tests, Path.Combine(Profile.Root, $"phases-{Tests}"));
            var store = new Store(repo.Data);
            store.WriteBaseline(repo.Git("rev-parse", "HEAD").Trim(), "xunit", Environment.Version.Major, repo.Coverage());
            store.UpdateHistory(repo.Keys.Select((key, index) => (key, index)).ToDictionary(
                test => test.key,
                test => new TestResult(ShopRepo.TestFile(test.index / ShopRepo.TestsPerFile), !repo.Failed.Contains(test.key), repo.Durations[test.index])));
            repo.Change();
            cached = Repos[Tests] = (repo, Recorder.Register(Points(repo)));
        }

        (_repo, _module) = cached;
        _settings = new Settings(_repo.TestRoot);
        _testFiles = _repo.TestFiles;
        _coverage = new Store(_repo.Data).Coverage!;
        _plan = Plan.Load(_settings, new Git(_repo.TestRoot), _testFiles);
        _tests = [.. _repo.Keys.Select((key, index) => (key, ShopRepo.TestFile(index / ShopRepo.TestsPerFile)))];
        _output = Path.Combine(Profile.Root, $"write-{Tests}");
        Check();
    }

    [Benchmark(Description = "Read the data")]
    public int ReadData()
    {
        var store = new Store(_repo.Data);
        return store.Coverage!.Count + store.History.Count;
    }

    [Benchmark(Description = "Index the coverage")]
    public object IndexCoverage() => new CoverageIndex(_coverage);

    [Benchmark(Description = "Load the plan")]
    public int LoadPlan() => Plan.Load(_settings, new Git(_repo.TestRoot), _testFiles).Changes.Affected.Count;

    [Benchmark(Description = "Rank the tests")]
    public int Rank() => _tests.OrderBy(test => _plan.Ranker.SortKey(test.Key, test.File)).ToList().Count;

    [Benchmark(Description = "Record one test")]
    public int RecordTest() => Record(0).Count;

    [Benchmark(Description = "Write the baseline")]
    public void WriteBaseline() => new Store(_output).WriteBaseline("0000000000000000000000000000000000000000", "xunit", Environment.Version.Major, _coverage);

    // Fails unless each phase produces what the generated repository expects, so that no benchmark times broken behavior.
    private void Check()
    {
        var changes = _plan.Changes;
        Profile.Expect(changes.FullReason is null, $"the plan has no full run reason, not \"{changes.FullReason}\"");
        Profile.Expect(changes.Affected.SetEquals(_repo.Affected), $"the plan finds the {_repo.Affected.Count} tests that call a changed method, not {changes.Affected.Count}");
        Profile.Expect(ReadData() == 2 * Tests, $"the data has {Tests} tests");
        var first = _tests.OrderBy(test => _plan.Ranker.SortKey(test.Key, test.File)).Take(_repo.Affected.Count).Select(test => test.Key);
        Profile.Expect(_repo.Affected.SetEquals(first), "the tests that call a changed method rank first");
        var recorded = Record(0);
        var expected = _repo.Lines(0);
        Profile.Expect(recorded.Count == expected.Count && expected.All(file => recorded.TryGetValue(file.Key, out var lines) && lines.SequenceEqual(file.Value)), "recording finds the lines the first test runs");
    }

    private Dictionary<string, int[]> Record(int test)
    {
        var scope = Recorder.Begin();
        foreach (var (module, method) in _repo.Calls(test))
        {
            var first = ((module * ShopRepo.MethodsPerModule) + method) * 3;
            for (var point = first; point < first + 3; point++)
            {
                Recorder.Hit(_module, point);
            }
        }

        return Recorder.End(scope, path => Path.GetRelativePath(_repo.Root, path).Replace('\\', '/'));
    }

    // The probes of the generated library, as the instrumentation registers them: one for each brace and statement of each method.
    private static string Points(ShopRepo repo)
    {
        var files = Enumerable.Range(0, repo.Modules).Select(module => Path.Combine(repo.Root, ShopRepo.ModuleFile(module)));
        var points = Enumerable.Range(0, repo.Modules).SelectMany(module => Enumerable.Range(0, ShopRepo.MethodsPerModule).SelectMany(method =>
            Enumerable.Range(ShopRepo.Line(method) + 1, 3).SelectMany(line => new[] { module, line, line })));
        return string.Create(CultureInfo.InvariantCulture, $"{{\"files\":{System.Text.Json.JsonSerializer.Serialize(files.ToArray())},\"points\":[{string.Join(',', points)}]}}");
    }
}
