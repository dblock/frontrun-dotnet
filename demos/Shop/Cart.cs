namespace Shop;

// Items to buy, with a discount on large orders.
public class Cart(Discount? discount = null)
{
    private readonly Discount _discount = discount ?? new Discount();

    public List<Item> Items { get; } = [];

    public decimal Subtotal => Items.Sum(item => item.Price);

    public decimal Total => Subtotal - _discount.Amount(Subtotal);

    public Cart Add(Item item, int quantity = 1)
    {
        for (var i = 0; i < quantity; i++)
        {
            Items.Add(item);
        }

        return this;
    }
}
