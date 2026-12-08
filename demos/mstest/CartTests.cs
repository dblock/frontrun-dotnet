using Shop;

namespace Shop.Tests;

[TestClass]
public class CartTests
{
    private static readonly Item Book = new("Book", 25m);

    [TestMethod]
    public void AddsItems() => CollectionAssert.AreEqual(new[] { Book, Book }, new Cart().Add(Book, 2).Items.ToList());

    [TestMethod]
    public void AddsUpPrices() => Assert.AreEqual(75m, new Cart().Add(Book, 3).Subtotal);

    [TestMethod]
    public void DiscountsLargeOrders() => Assert.AreEqual(90m, new Cart().Add(Book, 4).Total);
}
