using Frontrun.Core;

namespace Frontrun.Tests;

/// <summary>Builds the Shop fixture as an xUnit v3 project that uses Frontrun in a temporary Git repository, once for all tests.</summary>
public sealed class ShopXunitProject() : ShopProject("ShopXunit", "Frontrun.Xunit", """
    <PackageReference Include="xunit.v3" Version="{0}" />
    <Content Include="xunit.runner.json" CopyToOutputDirectory="PreserveNewest" />
    """.Replace("{0}", Version(typeof(FactAttribute)), StringComparison.Ordinal), [("Shop.Tests/xunit.runner.json", """{ "parallelizeTestCollections": false }""")]);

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

    [Fact]
    public void RecordsWhichLinesEachTestRuns()
    {
        var (code, output, order) = _project.Test();
        Assert.True(code == 0, output);
        Assert.Equal(6, order.Length);
        Assert.Equal(_project.Head, Store.Baseline?.Sha);
        var coverage = Store.Coverage!;
        Assert.Equal(Tests, coverage[Large].File);
        Assert.Contains(_project.Line("subtotal / 10"), coverage[Large].Lines[ShopProject.Cart]);
        Assert.DoesNotContain(_project.Line("subtotal / 10"), coverage[Small].Lines[ShopProject.Cart]);

        // The test class constructor runs as part of each test.
        Assert.Contains(_project.Line("return 0.1m"), coverage[Tax].Lines[ShopProject.Cart]);

        // Code that runs in Task.Run belongs to the test that started it.
        Assert.Contains(_project.Line("return count"), coverage[Count].Lines[ShopProject.Cart]);
        Assert.DoesNotContain(_project.Line("return count"), coverage[Name].Lines[ShopProject.Cart]);
        Assert.Equal([true], Store.History[Count].Passed);
    }

    [Fact]
    public void RunsTestsThatCoverAChangedLineFirst()
    {
        Assert.Equal(0, _project.Test().Code);
        _project.Change("return \"shop\";", "return \"store\";");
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
        _project.Change("subtotal / 10", "subtotal / 5");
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
