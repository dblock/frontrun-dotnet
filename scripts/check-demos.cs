// Runs the steps in demos/*/README.md against a copy of the demos that installs the packed Frontrun packages, run in the repository root.
// Usage: dotnet run scripts/check-demos.cs <package-directory>
// - A full run of a clean checkout passes.
// - After breaking the discount, FRONTRUN_ONLY=likely runs only the 4 tests that cover it.
// - Full runs put those tests first, with xUnit and NUnit, and keep the framework's order with MSTest.
// - After renaming a test, FRONTRUN_ONLY=likely runs only the tests in that file.
// - Every message from Frontrun appears in the demo's README.
using System.Diagnostics;
using System.Text.RegularExpressions;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run scripts/check-demos.cs <package-directory>.");
    return 1;
}

string[] covering = ["DiscountsLargeOrders", "TotalsWithDiscountAndTax", "TakesTenPercentOffOrdersOf100", "TakesTenPercentOffLargerOrders"];
var demos = new (string Name, bool Orders, string[] Args)[]
{
    ("xunit", true, []),
    ("nunit", true, ["--settings", ".runsettings"]),
    ("mstest", false, []),
};

var root = Path.Combine(Path.GetTempPath(), "frontrun-demos-" + Guid.NewGuid().ToString("N"));
var errors = new List<string>();
try
{
    Copy("demos", Path.Combine(root, "demos"));
    Copy(args[0], Path.Combine(root, "artifacts", "package"));
    File.Copy("global.json", Path.Combine(root, "global.json"));
    File.Copy(".gitignore", Path.Combine(root, ".gitignore"));
    Git(root, "init", "-q");
    Git(root, "add", ".");
    Git(root, "-c", "user.name=Frontrun", "-c", "user.email=frontrun@example.com", "commit", "-q", "-m", "Add the demos.");

    foreach (var (name, orders, extra) in demos)
    {
        var dir = Path.Combine(root, "demos", name);
        var readme = File.ReadAllText(Path.Combine("demos", name, "README.md"));
        var check = new Check(name, errors);
        Run run(params (string Name, string Value)[] env)
        {
            var result = Test(dir, extra, env);
            foreach (var message in result.Messages.Where(message => !readme.Contains(message, StringComparison.Ordinal)))
            {
                check.Fail($"prints \"{message}\", which is not in its README");
            }

            return result;
        }

        var baseline = run();
        check.That(baseline.Passed.Length == 10 && baseline.Failed.Length == 0, $"has 10 passing tests, but {baseline.Passed.Length} passed and {baseline.Failed.Length} failed");

        Edit(Path.Combine(root, "demos", "Shop", "Discount.cs"), "subtotal / 10", "subtotal / 5");
        var likely = run(("FRONTRUN_ONLY", "likely"));
        check.That(likely.Messages.Contains("frontrun: running 4 of 10 tests: 4 cover changed lines."), $"prints {string.Join(", ", likely.Messages)} for the likely tests after breaking the discount");
        check.That(likely.Passed.Length == 0 && likely.Failed.Order().SequenceEqual(covering.Order()), $"runs {string.Join(", ", likely.Ran)} as the likely tests after breaking the discount");

        var broken = run();
        check.That(broken.Failed.Order().SequenceEqual(covering.Order()), $"fails {string.Join(", ", broken.Failed)} after breaking the discount");
        check.Order(broken, orders ? null : baseline, covering);

        Git(root, "checkout", "--", ".");
        var fixedRun = run();
        check.That(fixedRun.Passed.Length == 10, $"passes {fixedRun.Passed.Length} tests after the fix");
        check.Order(fixedRun, orders ? null : baseline, covering);

        Edit(Path.Combine(dir, "TaxTests.cs"), "ChargesTheRate", "ChargesEightPercent");
        var renamed = run(("FRONTRUN_ONLY", "likely"));
        check.That(renamed.Messages.Contains("frontrun: running 2 of 10 tests: 2 are in changed test files."), $"prints {string.Join(", ", renamed.Messages)} for the likely tests after renaming a test");
        check.That(renamed.Passed.Order().SequenceEqual(["ChargesEightPercent", "RoundsToTheCent"]), $"runs {string.Join(", ", renamed.Ran)} as the likely tests after renaming a test");
        Git(root, "checkout", "--", ".");

        Console.WriteLine($"Checked the {name} demo.");
    }
}
catch (InvalidOperationException exception)
{
    errors.Add(exception.Message);
}
finally
{
    if (Directory.Exists(root))
    {
        Directory.Delete(root, recursive: true);
    }
}

foreach (var error in errors)
{
    Console.Error.WriteLine(error);
}

return errors.Count == 0 ? 0 : 1;

// Copies a folder, without build output, restored packages, test results, or recordings.
static void Copy(string from, string to)
{
    foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
    {
        var relative = Path.GetRelativePath(from, file);
        var parts = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (parts.Any(part => part is "bin" or "obj" or ".packages" or "TestResults") || parts[^1] is "demo.gif" or "demo.mp4")
        {
            continue;
        }

        var target = Path.Combine(to, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(file, target);
    }
}

static void Edit(string path, string from, string to) => File.WriteAllText(path, File.ReadAllText(path).Replace(from, to, StringComparison.Ordinal));

static void Git(string dir, params string[] arguments)
{
    var (code, output) = Execute(dir, "git", arguments, []);
    if (code != 0)
    {
        throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed with exit code {code}.\n{output}");
    }
}

// Runs the demo's tests as its README does, and gets the messages from Frontrun and each test's result, in order.
static Run Test(string dir, string[] extra, (string Name, string Value)[] env)
{
    var (_, output) = Execute(dir, "dotnet", ["test", .. extra, "--output", "detailed"], env);
    // GitHub Actions gets colored output, so drop the color codes.
    var lines = Regex.Replace(output, @"\e\[[0-9;]*m", "").ReplaceLineEndings("\n").Split('\n');
    var tests = lines.Select(line => Regex.Match(line, @"^(passed|failed) (\S+) \(")).Where(match => match.Success)
        .Select(match => (Result: match.Groups[1].Value, Name: match.Groups[2].Value)).ToList();
    if (tests.Count == 0)
    {
        throw new InvalidOperationException($"dotnet test ran no tests in {dir}.\n{output}");
    }

    return new Run(
        [.. lines.Where(line => line.StartsWith("frontrun: ", StringComparison.Ordinal))],
        [.. tests.Select(test => test.Name)],
        [.. tests.Where(test => test.Result == "passed").Select(test => Method(test.Name))],
        [.. tests.Where(test => test.Result == "failed").Select(test => Method(test.Name))]);
}

static string Method(string name) => name[(name.LastIndexOf('.', StringComparison.Ordinal) + 1)..];

static (int Code, string Output) Execute(string dir, string command, string[] arguments, (string Name, string Value)[] env)
{
    var start = new ProcessStartInfo(command, arguments) { WorkingDirectory = dir, RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (var name in start.Environment.Keys.Where(name => name.StartsWith("FRONTRUN", StringComparison.OrdinalIgnoreCase) || name.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase)).ToList())
    {
        start.Environment.Remove(name);
    }

    start.Environment["DOTNET_ROLL_FORWARD"] = "Major";
    start.Environment["DOTNET_NOLOGO"] = "1";
    foreach (var (name, value) in env)
    {
        start.Environment[name] = value;
    }

    using var process = Process.Start(start)!;
    var error = process.StandardError.ReadToEndAsync();
    var output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return (process.ExitCode, output + error.Result);
}

/// <summary>A test run: the messages from Frontrun, the tests in the order they ran, and the methods that passed and failed.</summary>
internal sealed record Run(string[] Messages, string[] Ran, string[] Passed, string[] Failed);

/// <summary>Collects the problems with one demo.</summary>
internal sealed class Check(string name, List<string> errors)
{
    public void Fail(string problem) => errors.Add($"The {name} demo {problem}.");

    public void That(bool condition, string problem)
    {
        if (!condition)
        {
            Fail(problem);
        }
    }

    // Checks that a full run puts the covering tests first: the first test, and the first tests of each class.
    // With a baseline, the framework cannot reorder tests, so the run must keep the baseline's order.
    public void Order(Run run, Run? baseline, string[] covering)
    {
        if (baseline is not null)
        {
            That(run.Ran.SequenceEqual(baseline.Ran), $"runs {string.Join(", ", run.Ran)}, not in the framework's order");
            return;
        }

        static string Method(string test) => test[(test.LastIndexOf('.', StringComparison.Ordinal) + 1)..];
        static string Class(string test) => test[..test.LastIndexOf('.', StringComparison.Ordinal)];
        var groups = run.Ran.GroupBy(Class).ToList();
        That(covering.Contains(Method(run.Ran[0])), $"runs {run.Ran[0]} first, which does not cover the change");
        That(groups[^1].Key.EndsWith(".TaxTests", StringComparison.Ordinal), $"runs {groups[^1].Key} last, not the tax tests");
        foreach (var group in groups)
        {
            var methods = group.Select(Method).ToList();
            var first = methods.TakeWhile(covering.Contains).Count();
            That(methods.Skip(first).All(method => !covering.Contains(method)), $"runs {string.Join(", ", methods)} in {group.Key}, not the covering tests first");
        }
    }
}
