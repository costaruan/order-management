namespace OrderManagement.Domain.Orders.ValueObjects;

public readonly record struct OrderItemId
{
    public Guid Value { get; }

    public OrderItemId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException(
                "Order item identifier cannot be empty.",
                nameof(value));
        }

        Value = value;
    }

    public static OrderItemId Parse(string value)
        => new(Guid.Parse(value));

    public override string ToString()
        => Value.ToString();
}
