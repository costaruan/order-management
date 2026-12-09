using OrderManagement.Domain.Common;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Domain.Orders.Entities;

public sealed class OrderItem : Entity<OrderItemId>
{
    public ProductId ProductId { get; }

    public int Quantity { get; private set; }

    public Money UnitPrice { get; }

    public Money Subtotal => UnitPrice * Quantity;

    internal OrderItem(
        OrderItemId id,
        ProductId productId,
        int quantity,
        Money unitPrice)
        : base(id)
    {
        if (productId == default)
        {
            throw new ArgumentException(
                "Product identifier cannot be empty.",
                nameof(productId));
        }

        ArgumentNullException.ThrowIfNull(unitPrice);

        ValidateQuantity(quantity);

        ProductId = productId;
        Quantity = quantity;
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
