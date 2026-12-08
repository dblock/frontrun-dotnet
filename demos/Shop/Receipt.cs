using System.Globalization;

namespace Shop;

// A printed receipt for a cart, with tax.
public class Receipt(Cart cart, Tax? tax = null)
{
    private readonly Tax _tax = tax ?? new Tax(0.08m);

    public IEnumerable<string> Lines =>
        cart.Items.GroupBy(item => item).Select(group => $"{group.Key.Name} x{group.Count()} {Money(group.Key.Price * group.Count())}");

    public decimal Total => cart.Total + _tax.Amount(cart.Total);

    public override string ToString() => string.Join("\n", [.. Lines, $"Total {Money(Total)}"]);

    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
