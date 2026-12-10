using OrderManagement.Domain.Common;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Domain.Orders.Entities;

public sealed class OrderItem : Entity<OrderItemId>
{
    public ProductId ProductId { get; }

    public int Quantity { get; private set; }

    public Money UnitPrice { get; private set; } = null!;

    public Money Subtotal => UnitPrice * Quantity;

    private OrderItem(
        OrderItemId id,
        ProductId productId,
        int quantity)
        : base(id)
    {
        if (productId == default)
        {
            throw new ArgumentException(
                "Product identifier cannot be empty.",
                nameof(productId));
        }

        ValidateQuantity(quantity);

        ProductId = productId;
        Quantity = quantity;
    }

    internal OrderItem(
        OrderItemId id,
        ProductId productId,
        int quantity,
        Money unitPrice)
        : this(id, productId, quantity)
    {
        ArgumentNullException.ThrowIfNull(unitPrice);

        UnitPrice = unitPrice;
    }

    internal void ChangeQuantity(int quantity)
    {
        ValidateQuantity(quantity);

        Quantity = quantity;
    }

    private static void ValidateQuantity(int quantity)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(quantity),
                quantity,
                "Order item quantity must be greater than zero.");
        }
    }
}
