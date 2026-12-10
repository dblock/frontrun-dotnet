using Frontrun.Core;

namespace Frontrun.Tests;

/// <summary>Builds the Shop fixture as an MSTest 4 project that uses Frontrun and runs on Microsoft.Testing.Platform, once for all tests. The environment variable <c>FRONTRUN_TEST_MSTEST</c> sets the MSTest version, which defaults to the one the tests run on.</summary>
public sealed class ShopMSTestProject() : ShopProject("ShopMSTest", "Frontrun.MSTest", $"""
    <PackageReference Include="MSTest" Version="{MSTestVersion}" />
    """, [], "<EnableMSTestRunner>true</EnableMSTestRunner>")
{
    private static string MSTestVersion => Pinned("FRONTRUN_TEST_MSTEST") ?? Version(typeof(Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute));

    /// <summary>Gets the MSTest 3 version of the MSTest 3 fixtures. The environment variable <c>FRONTRUN_TEST_MSTEST3</c> sets it, and it defaults to the oldest supported one.</summary>
    internal static string MSTest3Version => Pinned("FRONTRUN_TEST_MSTEST3") ?? "3.9.3";

    private static string? Pinned(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } version ? version : null;
}

/// <summary>Builds the Shop fixture as an MSTest 3 project, whose tests Frontrun hooks through the generated TestMethod attribute.</summary>
public sealed class ShopMSTest3Project() : ShopProject("ShopMSTest", "Frontrun.MSTest", $"""
    <PackageReference Include="MSTest" Version="{ShopMSTestProject.MSTest3Version}" />
    <Using Include="Microsoft.VisualStudio.TestTools.UnitTesting" />
    """, [], "<EnableMSTestRunner>true</EnableMSTestRunner>", ["Frontrun.MSTest.V3.dll"])
{
}

/// <summary>Builds the Shop fixture as an MSTest 3 project that runs on VSTest.</summary>
public sealed class ShopMSTest3VsTestProject : ShopProject
{
    public ShopMSTest3VsTestProject()
        : base("ShopMSTest", "Frontrun.MSTest", $"""
            <PackageReference Include="MSTest" Version="{ShopMSTestProject.MSTest3Version}" />
            <Using Include="Microsoft.VisualStudio.TestTools.UnitTesting" />
            """, [], "<EnableMSTestRunner>false</EnableMSTestRunner>", ["Frontrun.MSTest.V3.dll"])
    {
        Command = ["test"];
    }
}

public sealed class MSTest3VsTestAdapterTests : IClassFixture<ShopMSTest3VsTestProject>
{
    private readonly ShopMSTest3VsTestProject _project;

    public MSTest3VsTestAdapterTests(ShopMSTest3VsTestProject project)
    {
        _project = project;
        _project.Reset();
    }

    [Fact]
    public void RecordsTheRunAndRunsOnlyTheAffectedTests()
    {
        var (code, output, order) = _project.Test(null, "--logger", "console;verbosity=detailed");
        Assert.True(code == 0, output);
        Assert.Equal(7, order.Length);
        var store = new Store(_project.Data);

        // VSTest's test host writes the data as it exits, which can be after dotnet test returns.
        SpinWait.SpinUntil(() => store.Baseline is not null, TimeSpan.FromSeconds(30));
        Assert.Equal(_project.Head, store.Baseline?.Sha);
        Assert.Contains(_project.Line("subtotal / 10"), store.Coverage!["Shop.Tests.DiscountTests.Large"].Lines[ShopProject.Cart]);

        _project.Change("subtotal / 10", "subtotal / 5");
        (code, output, order) = _project.Test(new Dictionary<string, string> { ["FRONTRUN_ONLY"] = "affected" }, "--logger", "console;verbosity=detailed");
        Assert.True(code == 0, output);
        Assert.Equal(["Large"], order);
        Assert.Contains("Frontrun did not pick this test.", output, StringComparison.Ordinal);
    }
}

public sealed class MSTestAdapterTests(ShopMSTestProject project) : MSTestAdapterTests<ShopMSTestProject>(project);

public sealed class MSTest3AdapterTests(ShopMSTest3Project project) : MSTestAdapterTests<ShopMSTest3Project>(project);

public abstract class MSTestAdapterTests<TProject> : IClassFixture<TProject>
    where TProject : ShopProject
{
    private const string Large = "Shop.Tests.DiscountTests.Large";
    private const string Small = "Shop.Tests.DiscountTests.Small";
    private const string Tax = "Shop.Tests.TaxTests.Tax";
    private const string Count = "Shop.Tests.TaxTests.Count";
    private const string Name = "Shop.Tests.NameTests.Name";
    private const string Tests = "Shop.Tests/CartTests.cs";

    private readonly ShopProject _project;

    protected MSTestAdapterTests(TProject project)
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

        // A class's setup runs before its first test starts, so it runs outside tests.
        Assert.Contains(_project.Line("return 0.1m"), coverage[Recorder.Ambient].Lines[ShopProject.Cart]);
        Assert.DoesNotContain(_project.Line("return 0.1m"), coverage[Tax].Lines[ShopProject.Cart]);

        // Each data row's lines belong to the test, and so does code that runs in Task.Run.
        Assert.Contains(_project.Line("return count"), coverage[Count].Lines[ShopProject.Cart]);
        Assert.DoesNotContain(_project.Line("return count"), coverage[Name].Lines[ShopProject.Cart]);
        Assert.Equal([true], Store.History[Count].Passed);
        Assert.False(Store.History.ContainsKey("Shop.Tests.NameTests.Ignored"));

        // Code on a thread that does not flow the test's context belongs to the one test running.
        Assert.Contains(_project.Line("return \"USD\""), coverage["Shop.Tests.NameTests.Currency"].Lines[ShopProject.Cart]);
    }

    [Fact]
    public void KeepsMSTestsOrder()
    {
        var (_, _, first) = _project.Test();
        _project.Change("return \"shop\";", "return \"store\";");
        var (code, output, order) = _project.Test();
        Assert.True(code == 0, output);
        Assert.Equal(first, order);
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
        Assert.Contains("frontrun: running 1 of 7 tests: 1 covers a changed line.", output, StringComparison.Ordinal);
        Assert.Contains(Frontrun.MSTest.MSTestRun.Skipped, output, StringComparison.Ordinal);
        Assert.Equal(_project.Head, Store.Baseline?.Sha);
        Assert.Equal([true, true], Store.History[Large].Passed);
    }

    [Fact]
    public void RunsEveryTestWhenAChangeRunsOutsideTests()
    {
        Assert.Equal(0, _project.Test().Code);
        _project.Change("return 0.1m", "return 0.2m");
        var (_, output, order) = _project.Test(Env(("FRONTRUN_ONLY", "affected")));
        Assert.Equal(7, order.Length);
        Assert.Contains("frontrun: running every test because Shop/Cart.cs changes line", output, StringComparison.Ordinal);
    }

    [Fact]
    public void RunsOnlyRecentlyFailedTests()
    {
        Assert.Equal(0, _project.Test().Code);
        var (code, _, _) = _project.Test(Env(("FAIL", "Small")));
        Assert.NotEqual(0, code);
        Assert.Equal([true, false], Store.History[Small].Passed);
        var (_, output, order) = _project.Test(Env(("FRONTRUN_ONLY", "likely")));
        Assert.True(order is ["Small"], output);
        Assert.Contains("frontrun: running 1 of 7 tests: 1 failed recently.", output, StringComparison.Ordinal);
        Assert.Equal([true, false, true], Store.History[Small].Passed);
    }

    [Fact]
    public void RecordsNoCoverageForAFilteredRun()
    {
        var (code, output, order) = _project.Test(null, "--filter", "FullyQualifiedName=Shop.Tests.NameTests.Name");
        Assert.True(code == 0, output);
        Assert.Equal(["Name"], order);
        Assert.Null(Store.Baseline);
        Assert.Equal([true], Store.History[Name].Passed);
    }

    [Fact]
    public void RunsEveryTestWithInvalidSettings()
    {
        _project.Repo.Write("Shop.Tests/frontrun.json", "{");
        try
        {
            var (code, output, order) = _project.Test(Env(("FRONTRUN_ONLY", "affected")));
            Assert.True(code == 0, output);
            Assert.Equal(7, order.Length);
            Assert.Contains("Keeping MSTest's order.", output, StringComparison.Ordinal);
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
