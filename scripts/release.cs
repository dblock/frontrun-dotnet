// Updates the version and the changelog for a release, run by the Release workflow in the repository root.
// Usage:
//   dotnet run scripts/release.cs prepare [<version>] [<notes-file>]
//   dotnet run scripts/release.cs next
// prepare dates the (Next) changelog section, optionally renaming it and the version, writes its notes, and sets the
// version of the Frontrun package references in README.md.
// next starts the next patch version and its (Next) changelog section.
using System.Text.RegularExpressions;

const string Props = "Directory.Build.props";
const string Changelog = "CHANGELOG.md";
const string Placeholder = "- Your contribution here.";
const string Readme = "README.md";

var version = new Regex(@"<Version>([^<]*)</Version>");
var numeric = new Regex(@"^\d+\.\d+\.\d+$");
var reference = new Regex("(<PackageReference Include=\"Frontrun[^\"]*\" Version=\")[^\"]*\"");

try
{
    return args switch
    {
        ["prepare", .. var rest] when rest.Length <= 2 => Prepare(rest.ElementAtOrDefault(0), rest.ElementAtOrDefault(1)),
        ["next"] => Next(),
        _ => Fail("Usage: dotnet run scripts/release.cs prepare [<version>] [<notes-file>], or next."),
    };
}
catch (ReleaseException error)
{
    return Fail(error.Message);
}

int Prepare(string? requested, string? notesFile)
{
    var current = Current();
    var release = string.IsNullOrEmpty(requested) ? current : requested;
    if (!numeric.IsMatch(release))
    {
        throw new ReleaseException($"Version {release} is not a numeric version such as 1.2.3.");
    }

    var lines = File.ReadAllLines(Changelog).ToList();
    var heading = lines.IndexOf($"## {current} (Next)");
    if (heading < 0)
    {
        throw new ReleaseException($"{Changelog} has no \"## {current} (Next)\" section.");
    }

    var end = lines.FindIndex(heading + 1, line => line.StartsWith("## ", StringComparison.Ordinal));
    end = end < 0 ? lines.Count : end;
    var entries = lines.GetRange(heading + 1, end - heading - 1).Where(line => line != Placeholder).ToList();
    if (!entries.Any(line => line.StartsWith("- ", StringComparison.Ordinal)))
    {
        throw new ReleaseException($"{Changelog} has no entries for {current}.");
    }

    lines.RemoveRange(heading, end - heading);
    var section = new List<string> { $"## {release} ({DateTime.UtcNow:yyyy'/'MM'/'dd})" };
    section.AddRange(entries);
    lines.InsertRange(heading, section);
    File.WriteAllText(Changelog, string.Join('\n', lines) + "\n");
    SetVersion(release);
    if (File.Exists(Readme))
    {
        File.WriteAllText(Readme, reference.Replace(File.ReadAllText(Readme), $"${{1}}{release}\""));
    }

    if (!string.IsNullOrEmpty(notesFile))
    {
        File.WriteAllText(notesFile, string.Join('\n', entries).Trim() + "\n");
    }

    Console.WriteLine(release);
    return 0;
}

int Next()
{
    var current = Current();
    if (!numeric.IsMatch(current))
    {
        throw new ReleaseException($"Version {current} is not a numeric version such as 1.2.3.");
    }

    var parts = current.Split('.').Select(int.Parse).ToArray();
    var next = $"{parts[0]}.{parts[1]}.{parts[2] + 1}";
    var lines = File.ReadAllLines(Changelog).ToList();
    if (lines.Contains($"## {current} (Next)"))
    {
        throw new ReleaseException($"{Changelog} has an unreleased {current} section.");
    }

    var first = lines.FindIndex(line => line.StartsWith("## ", StringComparison.Ordinal));
    if (first < 0)
    {
        throw new ReleaseException($"{Changelog} has no release sections.");
    }

    lines.InsertRange(first, [$"## {next} (Next)", "", Placeholder, ""]);
    File.WriteAllText(Changelog, string.Join('\n', lines) + "\n");
    SetVersion(next);
    Console.WriteLine(next);
    return 0;
}

string Current()
{
    var match = version.Match(File.ReadAllText(Props));
    return match.Success ? match.Groups[1].Value : throw new ReleaseException($"{Props} has no <Version>.");
}

void SetVersion(string value) =>
    File.WriteAllText(Props, version.Replace(File.ReadAllText(Props), $"<Version>{value}</Version>", 1));

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

internal sealed class ReleaseException(string message) : Exception(message);
