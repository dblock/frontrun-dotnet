using NUnit.Framework;
using Shop;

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

        Assert.That(name, Is.Not.EqualTo(Environment.GetEnvironmentVariable("FAIL")));
    }
}

public class DiscountTests
{
    [Test]
    [Order(2)]
    public void Large()
    {
        Trace.Ran("Large");
        Assert.That(Cart.Discount(200), Is.EqualTo(20m));
    }

    [Test]
    [Order(1)]
    public void Small()
    {
        Trace.Ran("Small");
        Assert.That(Cart.Discount(50), Is.EqualTo(0m));
    }
}

public class TaxTests
{
    private decimal _rate;

    [OneTimeSetUp]
    public void Rate() => _rate = Cart.Rate();

    [Test]
    public void Tax()
    {
        Trace.Ran("Tax");
        Assert.That(Cart.Tax(100), Is.EqualTo(_rate * 100));
    }

    [TestCase(1)]
    [TestCase(2)]
    public async Task Count(int count)
    {
        Trace.Ran($"Count{count}");
        Assert.That(await Task.Run(() => Cart.Count(count)), Is.EqualTo(count));
    }
}

public class NameTests
{
    [Test]
    public void Name()
    {
        Trace.Ran("Name");
        Assert.That(Cart.Name(), Is.EqualTo("shop"));
    }

    [Test]
    public void Currency()
    {
        Trace.Ran("Currency");

        // A thread that does not flow the test's context runs code outside any test.
        var currency = "";
        using (ExecutionContext.SuppressFlow())
        {
            var thread = new Thread(() => currency = Cart.Currency());
            thread.Start();
            thread.Join();
        }

        Assert.That(currency, Is.EqualTo("USD"));
    }

    [Test]
    [Ignore("Never runs.")]
    public void Ignored() => Trace.Ran("Ignored");
}
