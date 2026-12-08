using System.Text.RegularExpressions;
using NuGetPackageRelease;

// Sets the version of the Frontrun package references in the README, so the release commit documents the version it releases.
var hooks = new ReleaseHooks().After(ReleaseStep.Prepare, context =>
{
    var path = Path.Combine(context.Root, "README.md");
    var text = File.ReadAllText(path);
    File.WriteAllText(path, Regex.Replace(text, "(<PackageReference Include=\"Frontrun[^\"]*\" Version=\")[^\"]*\"", $"${{1}}{context.Version}\""));
});

return NprCli.Run(args, Console.Out, Console.Error, new NprHost { Hooks = hooks });
