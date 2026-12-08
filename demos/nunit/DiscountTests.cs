using NUnit.Framework;
using Shop;

namespace Shop.Tests;

public class DiscountTests
{
    private readonly Discount _discount = new();

    [Test]
    public void TakesNothingOffSmallOrders() => Assert.That(_discount.Amount(99.99m), Is.EqualTo(0m));

    [Test]
    public void TakesTenPercentOffOrdersOf100() => Assert.That(_discount.Amount(100m), Is.EqualTo(10m));

    [Test]
    public void TakesTenPercentOffLargerOrders() => Assert.That(_discount.Amount(250m), Is.EqualTo(25m));
}
