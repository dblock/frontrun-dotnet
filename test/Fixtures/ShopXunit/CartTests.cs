using Shop;
using Xunit;

namespace Shop.Tests;

/// <summary>Writes each test's name to the file in ORDER_FILE, and fails the test named in FAIL.</summary>
internal static class Trace
{
    public static void Ran(string name)
    {
        if (Environment.GetEnvironmentVariable("ORDER_FILE") is { Length: > 0 } file)
        {
            File.AppendAllText(file, name + "\n");
        }

        Assert.NotEqual(name, Environment.GetEnvironmentVariable("FAIL"));
    }
}

public class DiscountTests
{
    [Fact]
    public void Large()
    {
        Trace.Ran("Large");
        Assert.Equal(20m, Cart.Discount(200));
    }

    [Fact]
    public void Small()
    {
        Trace.Ran("Small");
        Assert.Equal(0m, Cart.Discount(50));
    }
}

public class TaxTests
{
    private readonly decimal _rate = Cart.Rate();

    [Fact]
    public void Tax()
    {
        Trace.Ran("Tax");
        Assert.Equal(_rate * 100, Cart.Tax(100));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Count(int count)
    {
        Trace.Ran($"Count{count}");
        Assert.Equal(count, await Task.Run(() => Cart.Count(count)));
    }
}

public class NameTests
{
    [Fact]
    public void Name()
    {
        Trace.Ran("Name");
        Assert.Equal("shop", Cart.Name());
    }
}
