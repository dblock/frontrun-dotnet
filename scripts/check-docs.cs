// Checks code examples and settings in the Markdown documentation against the code, run in the repository root.
// Usage: dotnet run scripts/check-docs.cs
// - XML and JSON examples must parse.
// - Package references name a Frontrun package at the latest released version, or the next version before the first release.
// - FRONTRUN environment variables, and the values they are set to, must appear as string literals in src.
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

var errors = new List<string>();
var sources = Directory.EnumerateFiles("src", "*.cs", SearchOption.AllDirectories)
    .Where(path => !path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "bin" or "obj"))
    .Select(File.ReadAllText)
    .ToList();
var literals = sources.SelectMany(text => Regex.Matches(text, "\"([^\"\\\\]*)\"").Select(match => match.Groups[1].Value)).ToHashSet(StringComparer.Ordinal);
var packages = Directory.EnumerateFiles("src", "*.csproj", SearchOption.AllDirectories)
    .Select(XDocument.Load)
    .Where(project => project.Descendants("IsPackable").LastOrDefault()?.Value == "true")
    .Select(project => project.Descendants("PackageId").Single().Value)
    .ToHashSet(StringComparer.Ordinal);
var version = Released() ?? Regex.Match(File.ReadAllText("Directory.Build.props"), "<Version>([^<]*)</Version>").Groups[1].Value;

foreach (var file in Markdown())
{
    var text = File.ReadAllText(file).ReplaceLineEndings("\n");
    foreach (var (language, line, code) in Blocks(text))
    {
        var where = $"{file}:{line}";
        switch (language)
        {
            case "xml":
                CheckXml(where, code);
                break;
            case "json":
                try
                {
                    using var _ = JsonDocument.Parse(code);
                }
                catch (JsonException error)
                {
                    errors.Add($"{where}: the JSON example does not parse: {error.Message}");
                }

                break;
        }
    }

    foreach (Match match in Regex.Matches(text, @"\b(FRONTRUN(?:_[A-Z]+)*)\b(?:=([A-Za-z0-9]+))?"))
    {
        var where = $"{file}:{text[..match.Index].Count(c => c == '\n') + 1}";
        if (!literals.Contains(match.Groups[1].Value))
        {
            errors.Add($"{where}: {match.Groups[1].Value} is not a setting in src.");
        }
        else if (match.Groups[2].Success && !literals.Contains(match.Groups[2].Value))
        {
            errors.Add($"{where}: {match.Value} sets a value that is not in src.");
        }
    }
}

foreach (var error in errors)
{
    Console.Error.WriteLine(error);
}

return errors.Count == 0 ? 0 : 1;

void CheckXml(string where, string code)
{
    XElement root;
    try
    {
        root = XElement.Parse($"<root>{code}</root>");
    }
    catch (XmlException error)
    {
        errors.Add($"{where}: the XML example does not parse: {error.Message}");
        return;
    }

    foreach (var reference in root.DescendantsAndSelf("PackageReference"))
    {
        var id = (string?)reference.Attribute("Include") ?? "";
        if (!id.StartsWith("Frontrun", StringComparison.Ordinal))
        {
            continue;
        }

        if (!packages.Contains(id))
        {
            errors.Add($"{where}: {id} is not a Frontrun package.");
        }

        if ((string?)reference.Attribute("Version") != version)
        {
            errors.Add($"{where}: {id} should be version {version}.");
        }
    }
}

// The version of the newest dated changelog section, or null before the first release.
static string? Released()
{
    var match = Regex.Match(File.ReadAllText("CHANGELOG.md"), @"^## (\d+\.\d+\.\d+) \(\d{4}/\d{2}/\d{2}\)$", RegexOptions.Multiline);
    return match.Success ? match.Groups[1].Value : null;
}

// Tracked and untracked Markdown files, without ignored ones.
static IEnumerable<string> Markdown()
{
    var info = new ProcessStartInfo("git", "ls-files --cached --others --exclude-standard -- *.md") { RedirectStandardOutput = true };
    using var process = Process.Start(info)!;
    var files = process.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    process.WaitForExit();
    return files.Where(File.Exists).Order(StringComparer.Ordinal);
}

// Fenced code blocks with their language, the number of their first line of code, and their code without the fence's indentation.
static IEnumerable<(string Language, int Line, string Code)> Blocks(string text)
{
    var lines = text.Split('\n');
    for (var i = 0; i < lines.Length; i++)
    {
        var open = Regex.Match(lines[i], @"^( *)```(\w*)\s*$");
        if (!open.Success)
        {
            continue;
        }

        var indent = open.Groups[1].Length;
        var start = i + 1;
        while (++i < lines.Length && lines[i].Trim() != "```")
        {
        }

        var code = string.Join('\n', lines[start..Math.Min(i, lines.Length)].Select(line => line.Length >= indent ? line[indent..] : line.TrimStart()));
        yield return (open.Groups[2].Value, start + 1, code);
    }
}
