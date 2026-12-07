namespace Sample;

public static class Shop
{
    private static readonly decimal Rate = Load();

    public static decimal Discount(decimal subtotal)
    {
        if (subtotal >= 100)
        {
            return subtotal / 10;
        }

        return 0;
    }

    public static decimal Tax(decimal amount) => amount * Rate;

    public static async Task<int> CountAsync(int count)
    {
        var total = 0;
        for (var i = 0; i < count; i++)
        {
            await Task.Yield();
            total += await Task.Run(() => 1);
        }

        return total;
    }

    public static string Safe(string? text)
    {
        try
        {
            return text!.Trim();
        }
        catch (NullReferenceException)
        {
            return "none";
        }
        finally
        {
            Rate.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    public static string Size(int value) => value switch
    {
        < 10 => "small",
        < 100 => "medium",
        _ => "large",
    };

    public static int Throw() =>
        throw new InvalidOperationException("Throw.");

    private static decimal Load()
    {
        return 0.1m;
    }

    public static string Day(int day)
    {
        switch (day)
        {
            case 0:
                return "sunday";
            case 1:
                return "monday";
            case 2:
                return "tuesday";
            default:
                return "later";
        }
    }
}
