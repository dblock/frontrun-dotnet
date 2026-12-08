using Shop;
using Xunit;

namespace Shop.Tests;

public class ReceiptTests
{
    private static Cart Cart() => new Cart().Add(new Item("Book", 25m), 2).Add(new Item("Lamp", 60m));

    [Fact]
    public void ListsItems() => Assert.Equal(["Book x2 50.00", "Lamp x1 60.00"], new Receipt(Cart()).Lines);

    [Fact]
    public void TotalsWithDiscountAndTax() => Assert.EndsWith("Total 106.92", new Receipt(Cart()).ToString(), StringComparison.Ordinal);
}
