namespace OrderManagement.Domain.Orders.ValueObjects;

public readonly record struct OrderId
{
    public Guid Value { get; }

    public OrderId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException(
                "Order identifier cannot be empty.",
                nameof(value));
        }

        Value = value;
    }

    public static OrderId Parse(string value)
        => new(Guid.Parse(value));

    public override string ToString()
        => Value.ToString();
}
