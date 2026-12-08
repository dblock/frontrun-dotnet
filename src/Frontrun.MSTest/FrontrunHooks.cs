using System.ComponentModel;
using System.Reflection;

namespace Frontrun.MSTest;

/// <summary>Connects MSTest's hooks to Frontrun. The file that the package's build targets add to the test project calls these.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class FrontrunHooks
{
    /// <summary>Runs a test that <c>FRONTRUN_ONLY</c> picks, and skips the others.</summary>
    /// <param name="assembly">The test assembly.</param>
    /// <param name="context">The test.</param>
    public static TestFilterResult Filter(Assembly assembly, TestFilterContext context) =>
        MSTestRun.For(assembly)?.Includes(context.FullyQualifiedName) is false ? TestFilterResult.Skip(MSTestRun.Skipped) : TestFilterResult.Run;

    /// <summary>Starts recording a test's coverage.</summary>
    /// <param name="assembly">The test assembly.</param>
    /// <param name="context">The test.</param>
    public static void Initialize(Assembly assembly, TestContext context) => MSTestRun.For(assembly)?.Initialize(context);

    /// <summary>Records a test's coverage and result.</summary>
    /// <param name="assembly">The test assembly.</param>
    /// <param name="context">The test.</param>
    public static void Cleanup(Assembly assembly, TestContext context) => MSTestRun.For(assembly)?.Cleanup(context);
}
