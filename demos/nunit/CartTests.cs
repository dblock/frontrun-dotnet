using NUnit.Framework;
using Shop;

namespace Shop.Tests;

public class CartTests
{
    private static readonly Item Book = new("Book", 25m);

    [Test]
    public void AddsItems() => Assert.That(new Cart().Add(Book, 2).Items, Is.EqualTo(new[] { Book, Book }));

    [Test]
    public void AddsUpPrices() => Assert.That(new Cart().Add(Book, 3).Subtotal, Is.EqualTo(75m));

    [Test]
    public void DiscountsLargeOrders() => Assert.That(new Cart().Add(Book, 4).Total, Is.EqualTo(90m));
}
