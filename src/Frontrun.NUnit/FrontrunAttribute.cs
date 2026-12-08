using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;

namespace Frontrun.NUnit;

/// <summary>Picks and orders an assembly's NUnit tests, and records their results and coverage. The package's build targets add it to the test assembly.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class FrontrunAttribute : Attribute, IApplyToTest, ITestAction
{
    /// <inheritdoc/>
    public ActionTargets Targets => ActionTargets.Test | ActionTargets.Suite;

    /// <summary>Loads the plan when NUnit builds the assembly's tests, then removes the tests that <c>FRONTRUN_ONLY</c> skips and orders the rest.</summary>
    /// <param name="test">The assembly's test suite.</param>
    public void ApplyToTest(Test test)
    {
        if (test is TestAssembly assembly)
        {
            NUnitRun.Current = NUnitRun.Load(assembly);
        }
    }

    /// <inheritdoc/>
    public void BeforeTest(ITest test) => NUnitRun.Current?.Before(test);

    /// <inheritdoc/>
    public void AfterTest(ITest test) => NUnitRun.Current?.After(test, TestContext.CurrentContext.Result.Outcome.Status);
}
