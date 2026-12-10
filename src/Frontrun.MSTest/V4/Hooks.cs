using System.ComponentModel;
using System.Reflection;

namespace Frontrun.MSTest.V4;

// The hooks for MSTest 4.3 and newer, which Frontrun.MSTest.dll holds. MSTest 3 has its own in Frontrun.MSTest.V3.dll, and both share MSTestRun.
//
// - MSTest 4.3 added test filters, so a test that FRONTRUN_ONLY does not pick is skipped before its class loads.
// - MSTest 4 added global test hooks, so a test's coverage starts and stops in GlobalTestInitialize and GlobalTestCleanup, which includes its constructor.
// - MSTest 4 names its assembly MSTest.TestFramework.

/// <summary>Connects MSTest 4's hooks to Frontrun. The file that the package's build targets add to an MSTest 4 test project calls these.</summary>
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
