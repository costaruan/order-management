namespace OrderManagement.Domain.Orders.ValueObjects;

public readonly record struct CustomerId
{
    public Guid Value { get; }

    public CustomerId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException(
                "Customer identifier cannot be empty.",
                nameof(value));
        }

        Value = value;
    }

    public static CustomerId Parse(string value)
        => new(Guid.Parse(value));

    public override string ToString()
        => Value.ToString();
}
