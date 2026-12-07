using System.ComponentModel;
using Frontrun.Core;

namespace Frontrun;

/// <summary>Receives hits from instrumented code. Instrumented assemblies call it; tests do not.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class Coverage
{
    /// <summary>Registers an instrumented module.</summary>
    /// <param name="points">The JSON files and line ranges of the module's probes.</param>
    /// <returns>The module's number.</returns>
    public static int Register(string points) => Recorder.Register(points);

    /// <summary>Records that a probe ran.</summary>
    /// <param name="module">The module's number.</param>
    /// <param name="point">The probe's number in the module.</param>
    public static void Hit(int module, int point) => Recorder.Hit(module, point);
}
