// Checks the contents of packed Frontrun packages.
// Usage: dotnet run scripts/check-package.cs <package-directory>
using System.IO.Compression;
using System.Xml.Linq;

if (args.Length != 1)
{
    return Fail("Usage: dotnet run scripts/check-package.cs <package-directory>.");
}

var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
{
    ["Frontrun"] = ["lib/net10.0/Frontrun.dll", "lib/net10.0/Frontrun.xml", "README.md", "CHANGELOG.md", "LICENSE"],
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

foreach (var error in errors)
{
    Console.Error.WriteLine(error);
}

return errors.Count == 0 ? 0 : 1;

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}
