using System.Reflection;
using Xunit.v3;

namespace Frontrun.Xunit;

/// <summary>The xUnit v3 test framework that runs the tests most likely to fail first, which the package's build targets register.</summary>
public sealed class FrontrunTestFramework : XunitTestFramework
{
    private readonly string? _configFileName;

    /// <summary>Initializes a new instance of the <see cref="FrontrunTestFramework"/> class.</summary>
    public FrontrunTestFramework()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="FrontrunTestFramework"/> class with a configuration file.</summary>
    /// <param name="configFileName">The test project's xUnit configuration file.</param>
    public FrontrunTestFramework(string configFileName)
        : base(configFileName) => _configFileName = configFileName;

    /// <inheritdoc/>
    protected override ITestFrameworkExecutor CreateExecutor(Assembly assembly) =>
        new FrontrunExecutor(this, new XunitTestAssembly(assembly, _configFileName, version: assembly.GetName().Version));
}
