using Shop;
using Xunit;

namespace Shop.Tests;

public class CartTests
{
    private static readonly Item Book = new("Book", 25m);

    [Fact]
    public void AddsItems() => Assert.Equal([Book, Book], new Cart().Add(Book, 2).Items);

    [Fact]
    public void AddsUpPrices() => Assert.Equal(75m, new Cart().Add(Book, 3).Subtotal);

    [Fact]
    public void DiscountsLargeOrders() => Assert.Equal(90m, new Cart().Add(Book, 4).Total);
}
