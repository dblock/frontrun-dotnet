using Shop;

namespace Shop.Tests;

[TestClass]
public class DiscountTests
{
    private readonly Discount _discount = new();

    [TestMethod]
    public void TakesNothingOffSmallOrders() => Assert.AreEqual(0m, _discount.Amount(99.99m));

    [TestMethod]
    public void TakesTenPercentOffOrdersOf100() => Assert.AreEqual(10m, _discount.Amount(100m));

    [TestMethod]
    public void TakesTenPercentOffLargerOrders() => Assert.AreEqual(25m, _discount.Amount(250m));
}
