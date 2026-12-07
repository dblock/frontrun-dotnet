using System.Diagnostics;
using Frontrun.Core;

namespace Frontrun.Tests;

/// <summary>Builds the Shop fixture as an xUnit v3 project that uses Frontrun in a temporary Git repository, once for all tests.</summary>
public sealed class ShopXunitProject : IDisposable
{
    public const string Cart = "Shop/Cart.cs";

    public ShopXunitProject()
    {
        Repo = new TempRepo();
        var fixtures = Path.Combine(InstrumentedSample.Root, "test", "Fixtures", "ShopXunit");
        var output = AppContext.BaseDirectory;
        var tools = Repo.PathOf("tools");
        Directory.CreateDirectory(tools);
        foreach (var file in new[] { "Frontrun.dll", "Frontrun.Xunit.dll", "Frontrun.Build.dll", "Mono.Cecil.dll", "Mono.Cecil.Pdb.dll", "Mono.Cecil.Rocks.dll" })
        {
            File.Copy(Path.Combine(output, file), Path.Combine(tools, file));
        }

        var xunit = typeof(FactAttribute).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .Cast<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion.Split('+')[0];
        var src = Path.Combine(InstrumentedSample.Root, "src");
        Repo.Write(".gitignore", "bin/\nobj/\ntools/\n")
            .Write(Cart, File.ReadAllText(Path.Combine(fixtures, "Cart.cs")))
            .Write("Shop/Shop.csproj", """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>""")
            .Write("Shop.Tests/xunit.runner.json", """{ "parallelizeTestCollections": false }""")
            .Write("Shop.Tests/CartTests.cs", File.ReadAllText(Path.Combine(fixtures, "CartTests.cs")))
            .Write("Shop.Tests/Shop.Tests.csproj", $"""
                <Project>
                  <Import Project="Sdk.props" Sdk="Microsoft.NET.Sdk" />
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <OutputType>Exe</OutputType>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <FrontrunTaskAssembly>{tools}/Frontrun.Build.dll</FrontrunTaskAssembly>
                  </PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="xunit.v3" Version="{xunit}" />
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
        Head = Repo.Commit();
        var (code, log) = Dotnet("build", Repo.PathOf("Shop.Tests"), "-nodeReuse:false", "-p:UseSharedCompilation=false");
        if (code != 0)
        {
            Repo.Dispose();
            Assert.Fail(log);
        }
    }

    internal TempRepo Repo { get; }

    public string Head { get; }

    public string Data => Repo.PathOf("Shop.Tests/obj/frontrun");

    /// <summary>Runs the tests one at a time, and gets the exit code, the output, and the order in which tests ran.</summary>
    public (int Code, string Output, string[] Order) Test(IReadOnlyDictionary<string, string>? env = null, params string[] args)
    {
        var order = Path.Combine(Path.GetTempPath(), "frontrun-tests", Guid.NewGuid().ToString("N") + ".txt");
        var variables = new Dictionary<string, string>(env ?? new Dictionary<string, string>()) { ["ORDER_FILE"] = order };
        var (code, output) = Dotnet(variables, [Repo.PathOf("Shop.Tests/bin/Debug/net10.0/Shop.Tests.dll"), .. args]);
        var ran = File.Exists(order) ? File.ReadAllLines(order) : [];
        File.Delete(order);
        return (code, output, ran);
    }

    /// <summary>Removes Frontrun's data and any uncommitted change.</summary>
    public void Reset()
    {
        if (Directory.Exists(Data))
        {
            Directory.Delete(Data, recursive: true);
        }

        Repo.Git("checkout", "--", ".");
    }

    public void Dispose() => Repo.Dispose();

    private (int Code, string Output) Dotnet(params string[] args) => Dotnet(new Dictionary<string, string>(), args);

    private (int Code, string Output) Dotnet(IReadOnlyDictionary<string, string> env, string[] args)
    {
        var info = new ProcessStartInfo("dotnet") { WorkingDirectory = Repo.Root, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        // The test host's MSBuild and Frontrun settings must not leak into the fixture.
        foreach (var name in info.Environment.Keys.Where(name => name.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase) || name.StartsWith("FRONTRUN", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            info.Environment.Remove(name);
        }

        info.Environment["DOTNET_ROLL_FORWARD"] = "Major";
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        foreach (var (name, value) in env)
        {
            info.Environment[name] = value;
        }

        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + error.Result);
    }
}

public sealed class XunitAdapterTests : IClassFixture<ShopXunitProject>
{
    private const string Large = "Shop.Tests.DiscountTests.Large";
    private const string Small = "Shop.Tests.DiscountTests.Small";
    private const string Tax = "Shop.Tests.TaxTests.Tax";
    private const string Count = "Shop.Tests.TaxTests.Count";
    private const string Name = "Shop.Tests.NameTests.Name";
    private const string Tests = "Shop.Tests/CartTests.cs";

    private readonly ShopXunitProject _project;

    public XunitAdapterTests(ShopXunitProject project)
    {
        _project = project;
        _project.Reset();
    }

    private Store Store => new(_project.Data);

    private static Dictionary<string, string> Env(params (string Name, string Value)[] variables) =>
        variables.ToDictionary(variable => variable.Name, variable => variable.Value);

    private static int Line(string text) =>
        Array.FindIndex(File.ReadAllLines(Path.Combine(InstrumentedSample.Root, "test", "Fixtures", "ShopXunit", "Cart.cs")), line => line.Contains(text, StringComparison.Ordinal)) + 1;

    private void Change(string from, string to)
    {
        var path = _project.Repo.PathOf(ShopXunitProject.Cart);
        File.WriteAllText(path, File.ReadAllText(path).Replace(from, to, StringComparison.Ordinal));
    }

    [Fact]
    public void RecordsWhichLinesEachTestRuns()
    {
        var (code, output, order) = _project.Test();
        Assert.True(code == 0, output);
        Assert.Equal(6, order.Length);
        Assert.Equal(_project.Head, Store.Baseline?.Sha);
        var coverage = Store.Coverage!;
        Assert.Equal(Tests, coverage[Large].File);
        Assert.Contains(Line("subtotal / 10"), coverage[Large].Lines[ShopXunitProject.Cart]);
        Assert.DoesNotContain(Line("subtotal / 10"), coverage[Small].Lines[ShopXunitProject.Cart]);

        // The test class constructor runs as part of each test.
        Assert.Contains(Line("return 0.1m"), coverage[Tax].Lines[ShopXunitProject.Cart]);

        // Code that runs in Task.Run belongs to the test that started it.
        Assert.Contains(Line("return count"), coverage[Count].Lines[ShopXunitProject.Cart]);
        Assert.DoesNotContain(Line("return count"), coverage[Name].Lines[ShopXunitProject.Cart]);
        Assert.Equal([true], Store.History[Count].Passed);
    }

    [Fact]
    public void RunsTestsThatCoverAChangedLineFirst()
    {
        Assert.Equal(0, _project.Test().Code);
        Change("return \"shop\";", "return \"store\";");
        var (code, output, order) = _project.Test();
        Assert.True(code == 0, output);
        Assert.Equal("Name", order[0]);
        Assert.Equal(6, order.Length);
        Assert.Contains("frontrun: the working tree has changes, so no coverage is recorded.", output, StringComparison.Ordinal);
    }

    [Fact]
    public void RunsOnlyTheAffectedTests()
    {
        Assert.Equal(0, _project.Test().Code);
        Change("subtotal / 10", "subtotal / 5");
        var (code, output, order) = _project.Test(Env(("FRONTRUN_ONLY", "affected")));
        Assert.True(code == 0, output);
        Assert.Equal(["Large"], order);
        Assert.Contains("frontrun: running 1 of 5 tests: 1 covers a changed line.", output, StringComparison.Ordinal);
        Assert.Equal(_project.Head, Store.Baseline?.Sha);
    }

    [Fact]
    public void RunsRecentlyFailedTestsFirst()
    {
        var (code, _, _) = _project.Test(Env(("FAIL", "Small")));
        Assert.NotEqual(0, code);
        Assert.Null(Store.Baseline);
        Assert.Equal([false], Store.History[Small].Passed);
        var (_, output, order) = _project.Test();
        Assert.True(order[0] == "Small", output);
        Assert.Equal([false, true], Store.History[Small].Passed);
    }

    [Fact]
    public void RecordsNoCoverageForAFilteredRun()
    {
        var (code, output, order) = _project.Test(null, "-class", "Shop.Tests.NameTests");
        Assert.True(code == 0, output);
        Assert.Equal(["Name"], order);
        Assert.Null(Store.Baseline);
        Assert.Equal([true], Store.History[Name].Passed);
    }

    [Fact]
    public void KeepsXunitsOrderWithInvalidSettings()
    {
        _project.Repo.Write("Shop.Tests/frontrun.json", "{");
        try
        {
            var (code, output, order) = _project.Test();
            Assert.True(code == 0, output);
            Assert.Equal(6, order.Length);
            Assert.Contains("Keeping xUnit's order.", output, StringComparison.Ordinal);
            Assert.False(Directory.Exists(_project.Data));
        }
        finally
        {
            File.Delete(_project.Repo.PathOf("Shop.Tests/frontrun.json"));
        }
    }

    [Fact]
    public void TurnsOffWithTheEnvironment()
    {
        var (code, output, order) = _project.Test(Env(("FRONTRUN", "false")));
        Assert.True(code == 0, output);
        Assert.Equal(6, order.Length);
        Assert.False(Directory.Exists(_project.Data));
    }
}
