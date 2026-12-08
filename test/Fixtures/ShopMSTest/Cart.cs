namespace Shop;

public static class Cart
{
    public static decimal Discount(decimal subtotal)
    {
        if (subtotal >= 100)
        {
            return subtotal / 10;
        }

        return 0;
    }

    public static decimal Rate()
    {
        return 0.1m;
    }

    public static decimal Tax(decimal amount)
    {
        return amount * 0.1m;
    }

    public static int Count(int count)
    {
        return count;
    }

    public static string Name()
    {
        return "shop";
    }

    public static string Currency()
    {
        return "USD";
    }
}
