using Shop;

namespace Shop.Tests;

[TestClass]
public class ReceiptTests
{
    private static Cart Cart() => new Cart().Add(new Item("Book", 25m), 2).Add(new Item("Lamp", 60m));

    [TestMethod]
    public void ListsItems() => CollectionAssert.AreEqual(new[] { "Book x2 50.00", "Lamp x1 60.00" }, new Receipt(Cart()).Lines.ToList());

    [TestMethod]
    public void TotalsWithDiscountAndTax() => Assert.EndsWith("Total 106.92", new Receipt(Cart()).ToString());
}
