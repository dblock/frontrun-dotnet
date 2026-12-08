using BenchmarkDotNet.Attributes;
using Frontrun.Build;
using Frontrun.Core;

namespace Frontrun.Benchmarks;

/// <summary>Times whole xUnit runs of a generated, built project: without Frontrun, recording a baseline, ordering by a change, and with <c>FRONTRUN_ONLY=affected</c>.</summary>
public class RunBenchmarks
{
    private const string Plain = "plain";
    private const string Instrumented = "frontrun";

    private static readonly Dictionary<int, ShopRepo> Repos = [];

    private ShopRepo _repo = null!;
    private string _copy = null!;

    [ParamsSource(nameof(Sizes))]
    public int Tests { get; set; }

    public static IEnumerable<int> Sizes => Profile.RunSizes;

    [GlobalSetup]
    public void Setup()
    {
        if (!Repos.TryGetValue(Tests, out var repo))
        {
            repo = ShopRepo.Create(Tests, Path.Combine(Profile.Root, $"runs-{Tests}"));
            Build(repo, Plain, "-p:Frontrun=false");
            Build(repo, Instrumented);
            Check(repo);
            Repos[Tests] = repo;
        }

        _repo = repo;
        _copy = Path.Combine(Profile.Root, $"instrument-{Tests}");
    }

    [IterationSetup(Targets = [nameof(WithoutFrontrun), nameof(Record)])]
    public void Clean() => _repo.Revert();

    [IterationSetup(Targets = [nameof(Ordered), nameof(Affected)])]
    public void Changed() => _repo.Change();

    [IterationSetup(Target = nameof(Instrument))]
    public void CopyLibrary()
    {
        Directory.CreateDirectory(_copy);
        foreach (var file in new[] { "Shop.dll", "Shop.pdb", "Frontrun.dll" })
        {
            File.Copy(Path.Combine(Output(_repo, Plain), file), Path.Combine(_copy, file), overwrite: true);
        }
    }

    [Benchmark(Baseline = true, Description = "Without Frontrun")]
    public int WithoutFrontrun() => Test(_repo, Plain, new() { ["FRONTRUN"] = "0" });

    [Benchmark(Description = "Record a baseline")]
    public int Record() => Test(_repo, Instrumented, []);

    [Benchmark(Description = "Order by the change")]
    public int Ordered() => Test(_repo, Instrumented, new() { ["FRONTRUN_RECORD"] = "0" });

    [Benchmark(Description = "FRONTRUN_ONLY=affected")]
    public int Affected() => Test(_repo, Instrumented, new() { ["FRONTRUN_RECORD"] = "0", ["FRONTRUN_ONLY"] = "affected" });

    [Benchmark(Description = "Instrument the library")]
    public string? Instrument() => new Instrumenter(Path.Combine(_copy, "Frontrun.dll"), []).Instrument(Path.Combine(_copy, "Shop.dll"));

    private static string Output(ShopRepo repo, string build) => Path.Combine(repo.Root, "out", build);

    // Builds the test project into its own folder, with the Frontrun assemblies from this build, as the package would add them.
    private static void Build(ShopRepo repo, string build, params string[] args)
    {
        var tools = Path.Combine(repo.Root, "out", "tools");
        Directory.CreateDirectory(tools);
        foreach (var file in new[] { "Frontrun.dll", "Frontrun.Xunit.dll", "Frontrun.Build.dll", "Mono.Cecil.dll", "Mono.Cecil.Pdb.dll", "Mono.Cecil.Rocks.dll" })
        {
            File.Copy(Path.Combine(AppContext.BaseDirectory, file), Path.Combine(tools, file), overwrite: true);
        }

        var src = Path.Combine(Profile.Source, "src");
        // Runs one class at a time, so that the order of a run is the order Frontrun chose.
        File.WriteAllText(Path.Combine(repo.TestRoot, "xunit.runner.json"), """{ "parallelizeTestCollections": false }""");
        File.WriteAllText(Path.Combine(repo.TestRoot, $"{ShopRepo.TestProject}.csproj"), $"""
            <Project>
              <Import Project="Sdk.props" Sdk="Microsoft.NET.Sdk" />
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <OutputType>Exe</OutputType>
                <ImplicitUsings>enable</ImplicitUsings>
                <FrontrunTaskAssembly>{tools}/Frontrun.Build.dll</FrontrunTaskAssembly>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="xunit.v3" Version="{Profile.XunitVersion}" />
                <Reference Include="{tools}/Frontrun.dll" />
                <Reference Include="{tools}/Frontrun.Xunit.dll" />
                <ProjectReference Include="../Shop/Shop.csproj" />
                <Content Include="xunit.runner.json" CopyToOutputDirectory="PreserveNewest" />
              </ItemGroup>
              <Import Project="Sdk.targets" Sdk="Microsoft.NET.Sdk" />
              <Import Project="{src}/Frontrun/buildTransitive/Frontrun.targets" />
              <Import Project="{src}/Frontrun.Xunit/build/Frontrun.Xunit.targets" />
            </Project>
            """);
        if (repo.Git("status", "--porcelain").Length > 0)
        {
            repo.Git("add", "-A");
            repo.Git("-c", "user.name=Bench", "-c", "user.email=bench@example.com", "-c", "commit.gpgsign=false", "commit", "-q", "-m", "Add the test project.");
        }

        var (code, output) = ShopRepo.Run("dotnet", repo.TestRoot, null, ["build", "-c", "Release", "-nodeReuse:false", $"-p:OutDir={Output(repo, build)}/", .. args]);
        Profile.Expect(code == 0, $"the {build} build succeeds:\n{output}");
    }

    private static int Test(ShopRepo repo, string build, Dictionary<string, string> env)
    {
        var (code, output) = ShopRepo.Run("dotnet", repo.Root, env, Path.Combine(Output(repo, build), $"{ShopRepo.TestProject}.dll"));
        return code == 0 ? output.Length : throw new InvalidOperationException($"The tests failed:\n{output}");
    }

    // Fails unless Frontrun records every test, finds the tests that call a changed method, runs them first, and runs only them with FRONTRUN_ONLY=affected.
    private static void Check(ShopRepo repo)
    {
        var order = Path.Combine(repo.Root, "out", "order.txt");
        string[] Run(string build, Dictionary<string, string> env)
        {
            File.Delete(order);
            env["ORDER_FILE"] = order;
            Test(repo, build, env);
            return File.ReadAllLines(order);
        }

        Profile.Expect(Run(Plain, []).Length == repo.Tests, $"a run without Frontrun runs {repo.Tests} tests");
        Profile.Expect(Run(Instrumented, []).Length == repo.Tests, $"a recording run runs {repo.Tests} tests");
        var recorded = new Store(repo.Data).Coverage;
        Profile.Expect(recorded is not null && repo.Keys.All(recorded.ContainsKey), "the baseline has every test");

        repo.Change();
        var plan = Plan.Load(new Settings(repo.TestRoot), new Git(repo.TestRoot), repo.TestFiles);
        Profile.Expect(plan.Changes.FullReason is null, $"the plan has no full run reason, not \"{plan.Changes.FullReason}\"");
        Profile.Expect(plan.Changes.Affected.SetEquals(repo.Affected), $"the plan finds the {repo.Affected.Count} tests that call a changed method, not {plan.Changes.Affected.Count}");
        var ordered = Run(Instrumented, new() { ["FRONTRUN_RECORD"] = "0" });
        // xUnit runs a class's tests together, so the classes with a test that calls a changed method run first.
        var classes = repo.Affected.Select(Class).ToHashSet(StringComparer.Ordinal);
        var unaffected = Array.FindIndex(ordered, key => !classes.Contains(Class(key))) is var index and >= 0 ? index : ordered.Length;
        Profile.Expect(ordered.Length == repo.Tests && Array.FindLastIndex(ordered, repo.Affected.Contains) < unaffected, $"an ordered run runs the tests that call a changed method first: {string.Join(", ", ordered.Select(key => repo.Affected.Contains(key) ? key + "*" : key))}");
        Profile.Expect(repo.Affected.SetEquals(Run(Instrumented, new() { ["FRONTRUN_RECORD"] = "0", ["FRONTRUN_ONLY"] = "affected" })), "FRONTRUN_ONLY=affected runs only the tests that call a changed method");
        repo.Revert();
    }

    private static string Class(string key) => key[..key.LastIndexOf('.')];
}
