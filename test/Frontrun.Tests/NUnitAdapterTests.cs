using System.Xml.Linq;
using Frontrun.Core;

namespace Frontrun.Tests;

/// <summary>Builds the Shop fixture as an NUnit project that uses Frontrun and runs on Microsoft.Testing.Platform, once for all tests. The environment variable <c>FRONTRUN_TEST_NUNIT</c> sets the NUnit version, which defaults to the one the tests run on.</summary>
public sealed class ShopNUnitProject() : ShopProject("ShopNUnit", "Frontrun.NUnit", $"""
    <PackageReference Include="NUnit" Version="{NUnitVersion}" />
    <PackageReference Include="NUnit3TestAdapter" Version="{Adapter}" />
    """, [], "<EnableNUnitRunner>true</EnableNUnitRunner>")
{
    private static string NUnitVersion => Environment.GetEnvironmentVariable("FRONTRUN_TEST_NUNIT") is { Length: > 0 } pinned ? pinned : Version(typeof(global::NUnit.Framework.TestAttribute));

    private static string Adapter => XDocument.Load(Path.Combine(InstrumentedSample.Root, "Directory.Packages.props")).Descendants("PackageVersion")
        .Single(package => (string?)package.Attribute("Include") == "NUnit3TestAdapter").Attribute("Version")!.Value;
}

public sealed class NUnitAdapterTests : IClassFixture<ShopNUnitProject>
{
    private const string Large = "Shop.Tests.DiscountTests.Large";
    private const string Small = "Shop.Tests.DiscountTests.Small";
    private const string Tax = "Shop.Tests.TaxTests.Tax";
    private const string Count = "Shop.Tests.TaxTests.Count(1)";
    private const string Name = "Shop.Tests.NameTests.Name";
    private const string Tests = "Shop.Tests/CartTests.cs";

    private readonly ShopNUnitProject _project;

    public NUnitAdapterTests(ShopNUnitProject project)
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
        Assert.Equal(7, order.Length);
        Assert.True(_project.Head == Store.Baseline?.Sha, output);
        var coverage = Store.Coverage!;
        Assert.Equal(Tests, coverage[Large].File);
        Assert.Contains(_project.Line("subtotal / 10"), coverage[Large].Lines[ShopProject.Cart]);
        Assert.DoesNotContain(_project.Line("subtotal / 10"), coverage[Small].Lines[ShopProject.Cart]);

        // The fixture's one-time setup belongs to each of its tests.
        Assert.Contains(_project.Line("return 0.1m"), coverage[Tax].Lines[ShopProject.Cart]);
        Assert.Contains(_project.Line("return 0.1m"), coverage[Count].Lines[ShopProject.Cart]);
        Assert.DoesNotContain(_project.Line("return 0.1m"), coverage[Large].Lines[ShopProject.Cart]);

        // Code that runs in Task.Run belongs to the test that started it.
        Assert.Contains(_project.Line("return count"), coverage[Count].Lines[ShopProject.Cart]);
        Assert.DoesNotContain(_project.Line("return count"), coverage[Name].Lines[ShopProject.Cart]);
        Assert.Equal([true], Store.History[Count].Passed);
        Assert.False(Store.History.ContainsKey("Shop.Tests.NameTests.Ignored"));

        // Code on a thread that does not flow the test's context belongs to the one test running.
        Assert.Contains(_project.Line("return \"USD\""), coverage["Shop.Tests.NameTests.Currency"].Lines[ShopProject.Cart]);
    }

    [Fact]
    public void RunsTestsThatCoverAChangedLineFirst()
    {
        Assert.Equal(0, _project.Test().Code);
        _project.Change("return \"shop\";", "return \"store\";");
        var (code, output, order) = _project.Test();
        Assert.True(code == 0, output);
        Assert.True(order[0] == "Name", output);
        Assert.Equal(7, order.Length);
        Assert.Contains("frontrun: the working tree has changes, so no coverage is recorded.", output, StringComparison.Ordinal);
    }

    [Fact]
    public void KeepsTheOrderOfOrderedTests()
    {
        Assert.Equal(0, _project.Test().Code);
        _project.Change("subtotal / 10", "subtotal / 5");
        var (code, output, order) = _project.Test();
        Assert.True(code == 0, output);

        // The changed line puts DiscountTests first, and its [Order] puts Small before Large.
        Assert.Equal(["Small", "Large"], order[..2]);
    }

    [Fact]
    public void RunsOnlyTheAffectedTests()
    {
        Assert.Equal(0, _project.Test().Code);
        _project.Change("subtotal / 10", "subtotal / 5");
        var (code, output, order) = _project.Test(Env(("FRONTRUN_ONLY", "affected")));
        Assert.True(code == 0, output);
        Assert.Equal(["Large"], order);
        Assert.Contains("frontrun: running 1 of 8 tests: 1 covers a changed line.", output, StringComparison.Ordinal);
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
        var (code, output, order) = _project.Test(null, "--filter", "FullyQualifiedName~NameTests.Name");
        Assert.True(code == 0, output);
        Assert.Equal(["Name"], order);
        Assert.Null(Store.Baseline);
        Assert.Equal([true], Store.History[Name].Passed);
    }

    [Fact]
    public void KeepsNUnitsOrderWithInvalidSettings()
    {
        _project.Repo.Write("Shop.Tests/frontrun.json", "{");
        try
        {
            var (code, output, order) = _project.Test();
            Assert.True(code == 0, output);
            Assert.Equal(7, order.Length);
            Assert.Contains("Keeping NUnit's order.", output, StringComparison.Ordinal);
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
        Assert.Equal(7, order.Length);
        Assert.False(Directory.Exists(_project.Data));
    }
}
