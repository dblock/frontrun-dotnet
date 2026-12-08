using NUnit.Framework;
using Shop;

namespace Shop.Tests;

public class ReceiptTests
{
    private static Cart Cart() => new Cart().Add(new Item("Book", 25m), 2).Add(new Item("Lamp", 60m));

    [Test]
    public void ListsItems() => Assert.That(new Receipt(Cart()).Lines, Is.EqualTo(new[] { "Book x2 50.00", "Lamp x1 60.00" }));

    [Test]
    public void TotalsWithDiscountAndTax() => Assert.That(new Receipt(Cart()).ToString(), Does.EndWith("Total 106.92"));
}
