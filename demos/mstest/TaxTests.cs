using Shop;

namespace Shop.Tests;

[TestClass]
public class TaxTests
{
    [TestMethod]
    public void ChargesTheRate() => Assert.AreEqual(4m, new Tax(0.08m).Amount(50m));

    [TestMethod]
    public void RoundsToTheCent() => Assert.AreEqual(0.80m, new Tax(0.08m).Amount(9.99m));
}
