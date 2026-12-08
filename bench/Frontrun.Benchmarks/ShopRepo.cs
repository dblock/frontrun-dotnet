using System.Diagnostics;
using System.Globalization;
using System.Text;
using Frontrun.Core;

namespace Frontrun.Benchmarks;

/// <summary>
/// A generated xUnit project in a temporary Git repository: library classes with small methods, and test classes of ten
/// tests that each call three of them. A seeded generator makes every repository of a size identical.
/// </summary>
internal sealed class ShopRepo
{
    public const int TestsPerFile = 10;
    public const int MethodsPerModule = 10;
    public const int ChangedMethods = 3;
    public const string TestProject = "Shop.Tests";

    // Each module starts with four lines, then each method takes five: its signature, two braces, one statement, and a blank line.
    private const int Header = 4;
    private const int MethodLines = 5;

    private readonly List<(int Module, int Method)[]> _calls = [];
    private readonly int[,] _constants;

    private ShopRepo(int tests, string root)
    {
        Tests = tests;
        Root = root;
        Modules = Math.Max(5, tests / 20);
        var random = new Random(tests);
        _constants = new int[Modules, MethodsPerModule];
        for (var module = 0; module < Modules; module++)
        {
            for (var method = 0; method < MethodsPerModule; method++)
            {
                _constants[module, method] = random.Next(1, 100);
            }
        }

        for (var test = 0; test < tests; test++)
        {
            _calls.Add([.. Enumerable.Range(0, 3).Select(_ => (random.Next(Modules), random.Next(MethodsPerModule)))]);
        }

        // Change methods that some test calls, so that the change selects tests.
        var called = _calls.SelectMany(calls => calls).Distinct().Order().ToList();
        Changed = [.. called.OrderBy(_ => random.Next()).Take(ChangedMethods)];
        Affected = [.. Keys.Where((_, test) => _calls[test].Any(Changed.Contains))];
        Durations = [.. Keys.Select(_ => Math.Round(random.NextDouble() / 100, 6))];
        Failed = [.. Keys.Where(_ => random.Next(100) == 0)];
    }

    public int Tests { get; }

    public int Modules { get; }

    public string Root { get; }

    /// <summary>Gets the methods that <see cref="Change"/> edits.</summary>
    public (int Module, int Method)[] Changed { get; }

    /// <summary>Gets the tests that call a changed method.</summary>
    public HashSet<string> Affected { get; }

    /// <summary>Gets each test's duration in seconds, in the order of <see cref="Keys"/>.</summary>
    public double[] Durations { get; }

    /// <summary>Gets the tests that failed last time.</summary>
    public HashSet<string> Failed { get; }

    public string TestRoot => Path.Combine(Root, TestProject);

    public string Data => Path.Combine(TestRoot, "obj", "frontrun");

    /// <summary>Gets each test's key, as xUnit names it.</summary>
    public IEnumerable<string> Keys => Enumerable.Range(0, Tests).Select(Key);

    /// <summary>Gets the test files, relative to the repository root.</summary>
    public HashSet<string> TestFiles => [.. Enumerable.Range(0, TestFileCount).Select(TestFile).Append($"{TestProject}/Trace.cs")];

    private int TestFileCount => (Tests + TestsPerFile - 1) / TestsPerFile;

    /// <summary>Writes and commits a repository with a number of tests.</summary>
    public static ShopRepo Create(int tests, string root)
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }

        Directory.CreateDirectory(root);
        var repo = new ShopRepo(tests, Core.Git.RealPath(root));
        repo.Write();
        repo.Git("init", "-q", "-b", "master");
        repo.Git("add", "-A");
        repo.Git("-c", "user.name=Bench", "-c", "user.email=bench@example.com", "-c", "commit.gpgsign=false", "commit", "-q", "-m", "Generated.");
        return repo;
    }

    public static string Key(int test) => $"Shop.Tests.Tests{test / TestsPerFile:D4}.Test{test % TestsPerFile}";

    public static string ModuleFile(int module) => $"Shop/Module{module:D4}.cs";

    public static string TestFile(int file) => $"{TestProject}/Tests{file:D4}.cs";

    /// <summary>Gets the line of a method's signature.</summary>
    public static int Line(int method) => Header + 1 + (method * MethodLines);

    /// <summary>Gets the file and lines a test runs, as instrumentation records them: the braces and the statement of each method it calls.</summary>
    public Dictionary<string, int[]> Lines(int test) =>
        _calls[test]
            .GroupBy(call => ModuleFile(call.Module))
            .ToDictionary(
                group => group.Key,
                group => group.SelectMany(call => Enumerable.Range(Line(call.Method) + 1, 3)).Distinct().Order().ToArray(),
                StringComparer.Ordinal);

    /// <summary>Gets the coverage map of every test.</summary>
    public Dictionary<string, TestCoverage> Coverage() =>
        Enumerable.Range(0, Tests).ToDictionary(Key, test => new TestCoverage(TestFile(test / TestsPerFile), Lines(test)), StringComparer.Ordinal);

    /// <summary>Gets the methods a test calls.</summary>
    public IReadOnlyList<(int Module, int Method)> Calls(int test) => _calls[test];

    /// <summary>Rewrites the statement of each changed method without changing its result, and leaves the change uncommitted.</summary>
    public void Change()
    {
        foreach (var (module, method) in Changed)
        {
            var path = Path.Combine(Root, ModuleFile(module));
            var lines = File.ReadAllLines(path);
            lines[Line(method) + 1] = $"        return {_constants[module, method]} + value;";
            File.WriteAllLines(path, lines);
        }
    }

    /// <summary>Undoes <see cref="Change"/>.</summary>
    public void Revert() => Git("checkout", "--", "Shop");

    public string Git(params string[] args) => Run("git", Root, null, args).Output;

    /// <summary>Runs a command, and gets its exit code and its output.</summary>
    public static (int Code, string Output) Run(string command, string directory, IReadOnlyDictionary<string, string>? env, params string[] args)
    {
        var info = new ProcessStartInfo(command) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        // The benchmark's own MSBuild and Frontrun settings must not leak into the generated project.
        foreach (var name in info.Environment.Keys.Where(name => name.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase) || name.StartsWith("FRONTRUN", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            info.Environment.Remove(name);
        }

        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        foreach (var (name, value) in env ?? new Dictionary<string, string>())
        {
            info.Environment[name] = value;
        }

        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (command == "git" && process.ExitCode != 0)
        {
            throw new InvalidOperationException($"git {string.Join(' ', args)} failed: {error.Result}");
        }

        return (process.ExitCode, output + error.Result);
    }

    private void Write()
    {
        WriteFile(".gitignore", "bin/\nobj/\nout/\n");
        WriteFile("Shop/Shop.csproj", """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>""" + "\n");
        for (var module = 0; module < Modules; module++)
        {
            var text = new StringBuilder($"namespace Shop;\n\npublic static class Module{module:D4}\n{{\n");
            for (var method = 0; method < MethodsPerModule; method++)
            {
                text.Append(CultureInfo.InvariantCulture, $"    public static int Method{method}(int value)\n    {{\n        return value + {_constants[module, method]};\n    }}\n\n");
            }

            WriteFile(ModuleFile(module), text.ToString().TrimEnd() + "\n}\n");
        }

        WriteFile($"{TestProject}/Trace.cs", """
            namespace Shop.Tests;

            /// <summary>Writes each test's name to the file in ORDER_FILE.</summary>
            internal static class Trace
            {
                private static readonly Lock Gate = new();

                public static void Ran(string name)
                {
                    if (Environment.GetEnvironmentVariable("ORDER_FILE") is { Length: > 0 } file)
                    {
                        lock (Gate)
                        {
                            File.AppendAllText(file, name + "\n");
                        }
                    }
                }
            }

            """);
        for (var file = 0; file < TestFileCount; file++)
        {
            var text = new StringBuilder($"using Shop;\nusing Xunit;\n\nnamespace Shop.Tests;\n\npublic class Tests{file:D4}\n{{\n");
            for (var test = file * TestsPerFile; test < Math.Min(Tests, (file + 1) * TestsPerFile); test++)
            {
                var calls = _calls[test];
                var expected = calls.Select((call, index) => index + 1 + _constants[call.Module, call.Method]).Sum();
                var sum = string.Join(" + ", calls.Select((call, index) => $"Module{call.Module:D4}.Method{call.Method}({index + 1})"));
                text.Append(CultureInfo.InvariantCulture, $"    [Fact]\n    public void Test{test % TestsPerFile}()\n    {{\n        Trace.Ran(\"{Key(test)}\");\n        Assert.Equal({expected}, {sum});\n    }}\n\n");
            }

            WriteFile(TestFile(file), text.ToString().TrimEnd() + "\n}\n");
        }
    }

    private void WriteFile(string path, string content)
    {
        var file = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }
}
