namespace Shop;

// Sales tax at a rate, rounded to the cent.
public class Tax(decimal rate)
{
    public decimal Amount(decimal subtotal) => Math.Round(subtotal * rate, 2, MidpointRounding.AwayFromZero);
}
