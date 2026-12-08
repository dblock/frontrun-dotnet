using Shop;
using Xunit;

namespace Shop.Tests;

public class TaxTests
{
    [Fact]
    public void ChargesTheRate() => Assert.Equal(4m, new Tax(0.08m).Amount(50m));

    [Fact]
    public void RoundsToTheCent() => Assert.Equal(0.80m, new Tax(0.08m).Amount(9.99m));
}
