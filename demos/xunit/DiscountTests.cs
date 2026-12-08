using Shop;
using Xunit;

namespace Shop.Tests;

public class DiscountTests
{
    private readonly Discount _discount = new();

    [Fact]
    public void TakesNothingOffSmallOrders() => Assert.Equal(0m, _discount.Amount(99.99m));

    [Fact]
    public void TakesTenPercentOffOrdersOf100() => Assert.Equal(10m, _discount.Amount(100m));

    [Fact]
    public void TakesTenPercentOffLargerOrders() => Assert.Equal(25m, _discount.Amount(250m));
}
