using Xunit;

namespace Frontrun.Tests;

public class FrontrunInfoTests
{
    [Fact]
    public void VersionMatchesThePackageVersion()
    {
        Assert.Equal("0.1.0", FrontrunInfo.Version);
    }
}
