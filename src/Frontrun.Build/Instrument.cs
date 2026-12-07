using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Frontrun.Build;

/// <summary>Instruments copies of the project's own assemblies in the test output folder.</summary>
public sealed class Instrument : Task
{
    /// <summary>Gets or sets the assemblies to instrument.</summary>
    [Required]
    public ITaskItem[] Assemblies { get; set; } = [];

    /// <summary>Gets or sets the path of <c>Frontrun.dll</c>.</summary>
    [Required]
    public string Runtime { get; set; } = "";

    /// <summary>Gets or sets the source roots, whose <c>MappedPath</c> metadata is the path in PDBs.</summary>
    public ITaskItem[] SourceRoots { get; set; } = [];

    /// <inheritdoc/>
    public override bool Execute()
    {
        var roots = SourceRoots
            .Select(root => new KeyValuePair<string, string>(root.ItemSpec, root.GetMetadata("MappedPath")))
            .ToList();
        var instrumenter = new Instrumenter(Runtime, roots);
        foreach (var assembly in Assemblies.Select(item => item.ItemSpec).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var skipped = instrumenter.Instrument(assembly);
                if (skipped is null)
                {
                    Log.LogMessage(MessageImportance.Low, $"frontrun: instrumented {assembly}.");
                }
                else
                {
                    Log.LogMessage(MessageImportance.Low, $"frontrun: skipped {assembly}, because {skipped}.");
                }
            }
            catch (Exception e)
            {
                // Never break the build: the tests still run, without coverage from this assembly.
                Log.LogWarning(null, "FRONTRUN1", null, assembly, 0, 0, 0, 0, $"frontrun: could not instrument {assembly}: {e.Message}");
            }
        }

        return !Log.HasLoggedErrors;
    }
}
