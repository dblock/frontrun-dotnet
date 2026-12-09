// Checks the contents of packed Frontrun packages, and builds a consumer that installs them.
// Usage: dotnet run scripts/check-package.cs <package-directory>
using System.Diagnostics;
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

if (args.Length != 1)
{
    return Fail("Usage: dotnet run scripts/check-package.cs <package-directory>.");
}

var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
{
    ["Frontrun"] =
    [
        "lib/net10.0/Frontrun.dll", "lib/net10.0/Frontrun.xml", "build/Frontrun.targets", "buildTransitive/Frontrun.targets",
        "tasks/netstandard2.0/Frontrun.Build.dll", "tasks/netstandard2.0/Mono.Cecil.dll", "tasks/netstandard2.0/Mono.Cecil.Pdb.dll",
        "tasks/netstandard2.0/Mono.Cecil.Rocks.dll", "README.md", "CHANGELOG.md", "LICENSE",
    ],
    ["Frontrun.MSTest"] = ["lib/net10.0/Frontrun.MSTest.dll", "lib/net10.0/Frontrun.MSTest.xml", "lib/net10.0/Frontrun.MSTest.V3.dll", "lib/net10.0/Frontrun.MSTest.V3.xml", "build/Frontrun.MSTest.targets", "build/Frontrun.MSTest.g.cs", "build/Frontrun.MSTest.V3.g.cs", "README.md", "CHANGELOG.md", "LICENSE"],
    ["Frontrun.NUnit"] = ["lib/net10.0/Frontrun.NUnit.dll", "lib/net10.0/Frontrun.NUnit.xml", "build/Frontrun.NUnit.targets", "README.md", "CHANGELOG.md", "LICENSE"],
    ["Frontrun.Xunit"] = ["lib/net10.0/Frontrun.Xunit.dll", "lib/net10.0/Frontrun.Xunit.xml", "build/Frontrun.Xunit.targets", "README.md", "CHANGELOG.md", "LICENSE"],
};

var version = XDocument.Load("Directory.Build.props").Descendants("Version").Single().Value;
var errors = new List<string>();
foreach (var (id, files) in expected)
{
    var path = Path.Combine(args[0], $"{id}.{version}.nupkg");
    if (!File.Exists(path))
    {
        errors.Add($"Missing package {path}.");
        continue;
    }

    using var archive = ZipFile.OpenRead(path);
    var entries = archive.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.Ordinal);
    errors.AddRange(files.Where(file => !entries.Contains(file)).Select(file => $"{id} is missing {file}."));

    using var nuspecStream = archive.GetEntry($"{id}.nuspec")!.Open();
    var metadata = XDocument.Load(nuspecStream).Root!.Elements().Single(element => element.Name.LocalName == "metadata");
    string Field(string name) => metadata.Elements().SingleOrDefault(element => element.Name.LocalName == name)?.Value ?? "";
    if (Field("version") != version)
    {
        errors.Add($"{id} has version {Field("version")}, expected {version}.");
    }

    if (Field("license") != "MIT")
    {
        errors.Add($"{id} has license {Field("license")}, expected MIT.");
    }

    if (Field("readme") != "README.md")
    {
        errors.Add($"{id} has no README.");
    }

    Console.WriteLine($"Checked {id} {version} with {entries.Count} files.");
}

if (errors.Count == 0)
{
    errors.AddRange(CheckConsumer(Path.GetFullPath(args[0]), version));
}

foreach (var error in errors)
{
    Console.Error.WriteLine(error);
}

return errors.Count == 0 ? 0 : 1;

// Builds a library and a test project that installs Frontrun, and checks that only the test output's copy of the library is instrumented.
static IEnumerable<string> CheckConsumer(string feed, string version)
{
    var root = Path.Combine(Path.GetTempPath(), "frontrun-consumer-" + Guid.NewGuid().ToString("N"));
    try
    {
        Write(root, "nuget.config", $"""
            <configuration>
              <config><add key="globalPackagesFolder" value="{Path.Combine(root, "packages")}" /></config>
              <packageSources><clear /><add key="local" value="{feed}" /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources>
              <packageSourceMapping>
                <packageSource key="local"><package pattern="Frontrun" /><package pattern="Frontrun.MSTest" /><package pattern="Frontrun.NUnit" /><package pattern="Frontrun.Xunit" /></packageSource>
                <packageSource key="nuget.org"><package pattern="*" /></packageSource>
              </packageSourceMapping>
            </configuration>
            """);
        Write(root, "Lib/Lib.csproj", """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>""");
        Write(root, "Lib/Calc.cs", "namespace Lib;\n\npublic static class Calc\n{\n    public static int Add(int a, int b) => a + b;\n}\n");
        Write(root, "Lib.Tests/Lib.Tests.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Frontrun" Version="{version}" />
                <ProjectReference Include="../Lib/Lib.csproj" />
              </ItemGroup>
            </Project>
            """);
        Write(root, "Lib.Tests/Program.cs", "return Lib.Calc.Add(1, 2) == 3 && typeof(Lib.Calc).Assembly.GetType(\"<Frontrun>Module\") is not null ? 0 : 1;\n");
        var project = Path.Combine(root, "Lib.Tests");
        // The second build is incremental, and must leave the test output instrumented.
        if ((Run(root, "dotnet", "build", project) ?? Run(root, "dotnet", "build", project)) is { } built)
        {
            yield return built;
            yield break;
        }

        var output = Path.Combine(project, "bin", "Debug", "net10.0");
        if (!Instrumented(Path.Combine(output, "Lib.dll")))
        {
            yield return "The consumer's test output has an uninstrumented Lib.dll.";
        }

        if (Instrumented(Path.Combine(root, "Lib", "bin", "Debug", "net10.0", "Lib.dll")))
        {
            yield return "The consumer's library output is instrumented.";
        }

        if (Run(root, "dotnet", Path.Combine(output, "Lib.Tests.dll")) is { } ran)
        {
            yield return ran;
        }

        if (Run(root, "dotnet", "build", project, "-p:Frontrun=false", "--no-incremental") is { } off)
        {
            yield return off;
        }
        else if (Instrumented(Path.Combine(output, "Lib.dll")))
        {
            yield return "The consumer's test output is instrumented with Frontrun set to false.";
        }

        Console.WriteLine("Checked a consumer that installs Frontrun.");

        var xunit = $"""
            <PackageReference Include="Frontrun.Xunit" Version="{version}" />
            <PackageReference Include="xunit.v3" Version="{Package("xunit.v3")}" />
            """;
        foreach (var error in CheckFramework(root, "xUnit", "Frontrun.Xunit", xunit, "", "using Xunit;\n\nnamespace Lib.XunitTests;\n\npublic class CalcTests\n{\n    [Fact]\n    public void Add() => Assert.Equal(3, Lib.Calc.Add(1, 2));\n}\n"))
        {
            yield return error;
        }

        var nunit = $"""
            <PackageReference Include="Frontrun.NUnit" Version="{version}" />
            <PackageReference Include="NUnit" Version="{Package("NUnit")}" />
            <PackageReference Include="NUnit3TestAdapter" Version="{Package("NUnit3TestAdapter")}" />
            """;
        foreach (var error in CheckFramework(root, "NUnit", "Frontrun.NUnit", nunit, "<EnableNUnitRunner>true</EnableNUnitRunner>", "using NUnit.Framework;\n\nnamespace Lib.NUnitTests;\n\npublic class CalcTests\n{\n    [Test]\n    public void Add() => Assert.That(Lib.Calc.Add(1, 2), Is.EqualTo(3));\n}\n"))
        {
            yield return error;
        }

        var mstest = $"""
            <PackageReference Include="Frontrun.MSTest" Version="{version}" />
            <PackageReference Include="MSTest" Version="{Package("MSTest.TestFramework")}" />
            """;
        var mstestTests = "using Microsoft.VisualStudio.TestTools.UnitTesting;\n\nnamespace Lib.NameTests;\n\n[TestClass]\npublic class CalcTests\n{\n    [TestMethod]\n    public void Add() => Assert.AreEqual(3, Lib.Calc.Add(1, 2));\n}\n";
        foreach (var error in CheckFramework(root, "MSTest", "Frontrun.MSTest", mstest, "<EnableMSTestRunner>true</EnableMSTestRunner>", mstestTests.Replace("Name", "MSTest", StringComparison.Ordinal)))
        {
            yield return error;
        }

        // MSTest 3 has no global test hooks, so the package replaces its TestMethod attribute there.
        var mstest3 = $"""
            <PackageReference Include="Frontrun.MSTest" Version="{version}" />
            <PackageReference Include="MSTest" Version="3.9.3" />
            """;
        foreach (var error in CheckFramework(root, "MSTest3", "Frontrun.MSTest", mstest3, "<EnableMSTestRunner>true</EnableMSTestRunner>", mstestTests.Replace("Name", "MSTest3", StringComparison.Ordinal)))
        {
            yield return error;
        }
    }
    finally
    {
        Directory.Delete(root, recursive: true);
    }
}

// Builds a test project that installs an adapter, and checks that a run on a clean commit records coverage.
static IEnumerable<string> CheckFramework(string root, string name, string adapter, string items, string properties, string tests)
{
    var id = "Lib." + name + "Tests";
    Write(root, $"{id}/{id}.csproj", $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType>{properties}</PropertyGroup>
          <ItemGroup>
            {items}
            <ProjectReference Include="../Lib/Lib.csproj" />
          </ItemGroup>
        </Project>
        """);
    Write(root, $"{id}/CalcTests.cs", tests);
    Write(root, ".gitignore", "bin/\nobj/\npackages/\n");
    var project = Path.Combine(root, id);
    if (Run(root, "dotnet", "build", project) is { } built)
    {
        yield return built;
        yield break;
    }

    if ((Run(root, "git", "init", "-q") ?? Run(root, "git", "add", ".") ?? Run(root, "git", "-c", "user.name=Frontrun", "-c", "user.email=frontrun@example.com", "commit", "-q", "-m", $"Add {name}.")) is { } git)
    {
        yield return git;
        yield break;
    }

    if (Run(root, "dotnet", Path.Combine(project, "bin", "Debug", "net10.0", id + ".dll")) is { } ran)
    {
        yield return ran;
    }
    else if (!File.Exists(Path.Combine(project, "obj", "frontrun", "baseline.json")))
    {
        yield return $"The {name} consumer's run recorded no coverage.";
    }

    Console.WriteLine($"Checked a consumer that installs {adapter}.");
}

// Gets a package's version from the repository's central package versions.
static string Package(string id) =>
    XDocument.Load("Directory.Packages.props").Descendants("PackageVersion").Single(package => (string?)package.Attribute("Include") == id).Attribute("Version")!.Value;

static void Write(string root, string path, string text)
{
    var full = Path.Combine(root, path);
    Directory.CreateDirectory(Path.GetDirectoryName(full)!);
    File.WriteAllText(full, text);
}

static string? Run(string directory, string command, params string[] arguments)
{
    var start = new ProcessStartInfo(command, arguments) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
    start.Environment["DOTNET_ROLL_FORWARD"] = "Major";
    using var process = Process.Start(start)!;
    var error = process.StandardError.ReadToEndAsync();
    var output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return process.ExitCode == 0 ? null : $"{command} {string.Join(' ', arguments)} failed with exit code {process.ExitCode}.\n{output}{error.Result}";
}

static bool Instrumented(string path)
{
    using var reader = new PEReader(File.OpenRead(path));
    var metadata = reader.GetMetadataReader();
    return metadata.TypeDefinitions.Any(type => metadata.GetString(metadata.GetTypeDefinition(type).Name) == "<Frontrun>Module");
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}
