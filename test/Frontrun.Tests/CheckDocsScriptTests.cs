namespace Frontrun.Tests;

/// <summary>Runs scripts/check-docs.cs on a small repository.</summary>
public sealed class CheckDocsScriptTests : IDisposable
{
    private readonly TempRepo _repo = new();

    public CheckDocsScriptTests()
    {
        _repo
            .Write("Directory.Build.props", "<Project>\n  <PropertyGroup>\n    <Version>0.2.0</Version>\n  </PropertyGroup>\n</Project>\n")
            .Write("CHANGELOG.md", "# Changelog\n\n## 0.2.0 (Next)\n\n- Your contribution here.\n")
            .Write("src/Shop/Shop.csproj", "<Project>\n  <PropertyGroup>\n    <IsPackable>true</IsPackable>\n    <PackageId>Frontrun.Shop</PackageId>\n  </PropertyGroup>\n</Project>\n")
            .Write("src/Tool/Tool.csproj", "<Project>\n  <PropertyGroup>\n    <IsPackable>false</IsPackable>\n  </PropertyGroup>\n</Project>\n")
            .Write("src/Shop/Settings.cs", "class Settings { string Only = \"FRONTRUN_ONLY\"; string Likely = \"likely\"; }\n")
            .Write("src/Shop/obj/Generated.cs", "class Generated { string Name = \"FRONTRUN_GENERATED\"; }\n");
    }

    [Fact]
    public void PassesValidDocumentation()
    {
        _repo.Write("README.md", Readme("0.2.0") + "Set `FRONTRUN_ONLY=likely`.\n\n```json\n{ \"only\": \"likely\" }\n```\n\n```sh\nnot <xml\n```\n");

        Assert.Equal((0, ""), Run());
    }

    [Fact]
    public void ExpectsTheReleasedVersion()
    {
        _repo
            .Write("CHANGELOG.md", "# Changelog\n\n## 0.2.0 (Next)\n\n- Your contribution here.\n\n## 0.1.0 (2026/12/01)\n\n- First.\n")
            .Write("README.md", Readme("0.2.0"));

        Assert.Equal((1, "README.md:2: Frontrun.Shop should be version 0.1.0.\n"), Run());
    }

    [Fact]
    public void ReportsUnknownPackages()
    {
        _repo.Write("docs/usage.md", "1. Add it.\n\n   ```xml\n   <ItemGroup>\n     <PackageReference Include=\"Frontrun.Tool\" Version=\"0.2.0\" />\n     <PackageReference Include=\"Other\" Version=\"1.0.0\" />\n   </ItemGroup>\n   ```\n");

        Assert.Equal((1, "docs/usage.md:4: Frontrun.Tool is not a Frontrun package.\n"), Run());
    }

    [Fact]
    public void ReportsExamplesThatDoNotParse()
    {
        _repo.Write("README.md", "```xml\n<PackageReference Include=\"Frontrun.Shop\">\n```\n\n```json\n{ \"only\": }\n```\n");

        var (code, output) = Run();

        Assert.Equal(1, code);
        Assert.StartsWith("README.md:2: the XML example does not parse: ", output, StringComparison.Ordinal);
        Assert.Contains("\nREADME.md:6: the JSON example does not parse: ", output, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsUnknownSettings()
    {
        _repo.Write("README.md", "Set `FRONTRUN_GENERATED`.\n\nOr `FRONTRUN_ONLY=everything`.\n");

        Assert.Equal((1, "README.md:1: FRONTRUN_GENERATED is not a setting in src.\nREADME.md:3: FRONTRUN_ONLY=everything sets a value that is not in src.\n"), Run());
    }

    [Fact]
    public void SkipsIgnoredFiles()
    {
        _repo.Write(".gitignore", "ignored/\n").Write("ignored/README.md", "`FRONTRUN_GENERATED`\n");

        Assert.Equal((0, ""), Run());
    }

    public void Dispose() => _repo.Dispose();

    private static string Readme(string version) => $"```xml\n<PackageReference Include=\"Frontrun.Shop\" Version=\"{version}\" />\n```\n\n";

    private (int Code, string Output) Run() => Script.Run("check-docs.cs", _repo.Root);
}
