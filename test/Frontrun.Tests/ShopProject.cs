using System.Diagnostics;
using System.Reflection;

namespace Frontrun.Tests;

/// <summary>Builds a Shop fixture as a test project that uses Frontrun in a temporary Git repository, once for all tests.</summary>
public abstract class ShopProject : IDisposable
{
    public const string Cart = "Shop/Cart.cs";

    /// <summary>Writes, commits, and builds the fixture.</summary>
    /// <param name="fixture">The fixture's folder under <c>test/Fixtures</c>.</param>
    /// <param name="adapter">The adapter's project and assembly name, such as <c>Frontrun.Xunit</c>.</param>
    /// <param name="items">The test project's framework package references and other items.</param>
    /// <param name="files">Other files to write, by path from the repository root.</param>
    /// <param name="properties">Other test project properties.</param>
    /// <param name="libraries">Other Frontrun assemblies that the test project references.</param>
    protected ShopProject(string fixture, string adapter, string items, (string Path, string Content)[] files, string properties = "", string[]? libraries = null)
    {
        Fixture = Path.Combine(InstrumentedSample.Root, "test", "Fixtures", fixture);
        Repo = new TempRepo();
        var tools = Repo.PathOf("tools");
        Directory.CreateDirectory(tools);
        var assemblies = new[] { "Frontrun.dll", $"{adapter}.dll", "Frontrun.Build.dll", "Mono.Cecil.dll", "Mono.Cecil.Pdb.dll", "Mono.Cecil.Rocks.dll" }.Concat(libraries ?? []).ToArray();
        foreach (var file in assemblies)
        {
            File.Copy(Path.Combine(AppContext.BaseDirectory, file), Path.Combine(tools, file));
        }

        var src = Path.Combine(InstrumentedSample.Root, "src");
        Repo.Write(".gitignore", "bin/\nobj/\ntools/\n")
            .Write(Cart, File.ReadAllText(Path.Combine(Fixture, "Cart.cs")))
            .Write("Shop/Shop.csproj", """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>""")
            .Write("Shop.Tests/CartTests.cs", File.ReadAllText(Path.Combine(Fixture, "CartTests.cs")))
            .Write("Shop.Tests/Shop.Tests.csproj", $"""
                <Project>
                  <Import Project="Sdk.props" Sdk="Microsoft.NET.Sdk" />
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <OutputType>Exe</OutputType>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <FrontrunTaskAssembly>{tools}/Frontrun.Build.dll</FrontrunTaskAssembly>
                    {properties}
                  </PropertyGroup>
                  <ItemGroup>
                    {items}
                    <Reference Include="{tools}/Frontrun.dll" />
                    <Reference Include="{tools}/{adapter}.dll" />
                    {string.Concat((libraries ?? []).Select(library => $"<Reference Include=\"{tools}/{library}\" />"))}
                    <ProjectReference Include="../Shop/Shop.csproj" />
                  </ItemGroup>
                  <Import Project="Sdk.targets" Sdk="Microsoft.NET.Sdk" />
                  <Import Project="{src}/Frontrun/buildTransitive/Frontrun.targets" />
                  <Import Project="{src}/{adapter}/build/{adapter}.targets" />
                </Project>
                """);
        foreach (var (path, content) in files)
        {
            Repo.Write(path, content);
        }

        Head = Repo.Commit();
        var (code, log) = Dotnet("build", Repo.PathOf("Shop.Tests"), "-nodeReuse:false", "-p:UseSharedCompilation=false");
        if (code != 0)
        {
            Repo.Dispose();
            Assert.Fail(log);
        }
    }

    /// <summary>Gets the fixture's folder.</summary>
    public string Fixture { get; }

    internal TempRepo Repo { get; }

    public string Head { get; }

    /// <summary>Gets or sets the arguments that run the test project, such as <c>test</c> to run it on VSTest. The default runs its executable.</summary>
    public string[] Command { get; protected set; } = [];

    public string Data => Repo.PathOf("Shop.Tests/obj/frontrun");

    /// <summary>Gets the version of the package that holds a type, such as the framework this repository tests with.</summary>
    protected static string Version(Type type) =>
        type.Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    /// <summary>Gets the line in the fixture's <c>Cart.cs</c> that contains a text.</summary>
    public int Line(string text) =>
        Array.FindIndex(File.ReadAllLines(Path.Combine(Fixture, "Cart.cs")), line => line.Contains(text, StringComparison.Ordinal)) + 1;

    /// <summary>Changes the repository's <c>Cart.cs</c> without committing it.</summary>
    public void Change(string from, string to)
    {
        var path = Repo.PathOf(Cart);
        File.WriteAllText(path, File.ReadAllText(path).Replace(from, to, StringComparison.Ordinal));
    }

    /// <summary>Runs the tests one at a time, and gets the exit code, the output, and the order in which tests ran.</summary>
    public (int Code, string Output, string[] Order) Test(IReadOnlyDictionary<string, string>? env = null, params string[] args)
    {
        var order = Path.Combine(Path.GetTempPath(), "frontrun-tests", Guid.NewGuid().ToString("N") + ".txt");
        var variables = new Dictionary<string, string>(env ?? new Dictionary<string, string>()) { ["ORDER_FILE"] = order };
        var (code, output) = Dotnet(variables, [.. Command, Repo.PathOf("Shop.Tests/bin/Debug/net10.0/Shop.Tests.dll"), .. args]);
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

    public void Dispose()
    {
        Repo.Dispose();
        GC.SuppressFinalize(this);
    }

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
