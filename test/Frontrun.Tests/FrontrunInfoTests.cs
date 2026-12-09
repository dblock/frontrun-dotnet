
namespace Frontrun.Tests;

public class FrontrunInfoTests
{
    [Fact]
    public void VersionMatchesThePackageVersion()
    {
        Assert.Equal("0.1.1", FrontrunInfo.Version);
    }
}
