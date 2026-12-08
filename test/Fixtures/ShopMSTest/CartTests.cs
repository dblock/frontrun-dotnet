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

        Assert.AreNotEqual(Environment.GetEnvironmentVariable("FAIL"), name);
    }
}

[TestClass]
public class DiscountTests
{
    [TestMethod]
    public void Large()
    {
        Trace.Ran("Large");
        Assert.AreEqual(20m, Cart.Discount(200));
    }

    [TestMethod]
    public void Small()
    {
        Trace.Ran("Small");
        Assert.AreEqual(0m, Cart.Discount(50));
    }
}

[TestClass]
public class TaxTests
{
    private static decimal _rate;

    [ClassInitialize]
    public static void Rate(TestContext context) => _rate = Cart.Rate();

    [TestMethod]
    public void Tax()
    {
        Trace.Ran("Tax");
        Assert.AreEqual(_rate * 100, Cart.Tax(100));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public async Task Count(int count)
    {
        Trace.Ran($"Count{count}");
        Assert.AreEqual(count, await Task.Run(() => Cart.Count(count)));
    }
}

[TestClass]
public class NameTests
{
    [TestMethod]
    public void Name()
    {
        Trace.Ran("Name");
        Assert.AreEqual("shop", Cart.Name());
    }

    [TestMethod]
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

        Assert.AreEqual("USD", currency);
    }

    [TestMethod]
    [Ignore("Never runs.")]
    public void Ignored() => Trace.Ran("Ignored");
}
