namespace Shop;

// Takes 10% off orders of 100.00 or more.
public class Discount
{
    public decimal Amount(decimal subtotal)
    {
        if (subtotal < 100)
        {
            return 0;
        }

        return subtotal / 10;
    }
}
