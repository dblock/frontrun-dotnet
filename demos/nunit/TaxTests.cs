using NUnit.Framework;
using Shop;

namespace Shop.Tests;

public class TaxTests
{
    [Test]
    public void ChargesTheRate() => Assert.That(new Tax(0.08m).Amount(50m), Is.EqualTo(4m));

    [Test]
    public void RoundsToTheCent() => Assert.That(new Tax(0.08m).Amount(9.99m), Is.EqualTo(0.80m));
}
