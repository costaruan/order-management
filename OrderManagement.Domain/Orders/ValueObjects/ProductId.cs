namespace OrderManagement.Domain.Orders.ValueObjects;

public readonly record struct ProductId
{
    public Guid Value { get; }

    public ProductId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException(
                "Product identifier cannot be empty.",
                nameof(value));
        }

        Value = value;
    }

    public static ProductId Parse(string value)
        => new(Guid.Parse(value));

    public override string ToString()
        => Value.ToString();
}
