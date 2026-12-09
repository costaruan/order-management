using OrderManagement.Domain.Common;
using OrderManagement.Domain.Orders.Entities;
using OrderManagement.Domain.Orders.Enums;
using OrderManagement.Domain.Orders.Events;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Domain.Orders;

public sealed class Order : AggregateRoot<OrderId>
{
    private readonly List<OrderItem> _items = [];

    public CustomerId CustomerId { get; }

    public string Currency { get; }

    public OrderStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<OrderItem> Items
        => _items.AsReadOnly();

    public Money TotalAmount
        => CalculateTotal(_items.Select(item => item.Subtotal));

    private Order(
        OrderId id,
        CustomerId customerId,
        string currency,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        if (customerId == default)
        {
            throw new ArgumentException(
                "Customer identifier cannot be empty.",
                nameof(customerId));
        }

        CustomerId = customerId;
        Currency = Money.Zero(currency).Currency;
        Status = OrderStatus.Pending;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public static Order Create(
        OrderId id,
        CustomerId customerId,
        string currency,
        DateTimeOffset occurredAtUtc)
    {
        var timestamp = NormalizeTimestamp(occurredAtUtc);

        var order = new Order(
            id,
            customerId,
            currency,
            timestamp);

        order.RaiseDomainEvent(
            new OrderCreatedDomainEvent(
                order.Id,
                order.CustomerId,
                timestamp));

        return order;
    }

    public void AddItem(
        OrderItemId itemId,
        ProductId productId,
        int quantity,
        Money unitPrice,
        DateTimeOffset occurredAtUtc)
    {
        EnsureStatus(OrderStatus.Pending);

        var timestamp = ValidateOperationTimestamp(occurredAtUtc);

        var item = new OrderItem(
            itemId,
            productId,
            quantity,
            unitPrice);

        EnsureMatchingCurrency(item.UnitPrice);
        EnsureUniqueItemId(itemId);
        EnsureUniqueProduct(productId);

        // Ensure the resulting total is representable before mutation.
        _ = TotalAmount + item.Subtotal;

        _items.Add(item);

        UpdatedAtUtc = timestamp;
    }

    public void RemoveItem(
        OrderItemId itemId,
        DateTimeOffset occurredAtUtc)
    {
        EnsureStatus(OrderStatus.Pending);

        var timestamp = ValidateOperationTimestamp(occurredAtUtc);

        var item = GetRequiredItem(itemId);

        _items.Remove(item);

        UpdatedAtUtc = timestamp;
    }

    public void ChangeItemQuantity(
        OrderItemId itemId,
        int quantity,
        DateTimeOffset occurredAtUtc)
    {
        EnsureStatus(OrderStatus.Pending);

        var timestamp = ValidateOperationTimestamp(occurredAtUtc);

        var item = GetRequiredItem(itemId);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        if (item.Quantity == quantity)
            return;

        var newSubtotal = item.UnitPrice * quantity;

        // Validate the prospective total before changing the entity.
        _ = CalculateTotal(
            _items.Select(existingItem =>
                existingItem.Id == itemId
                    ? newSubtotal
                    : existingItem.Subtotal));

        item.ChangeQuantity(quantity);

        UpdatedAtUtc = timestamp;
    }

    public void Submit(DateTimeOffset occurredAtUtc)
    {
        EnsureStatus(OrderStatus.Pending);
        EnsureHasItems();

        var timestamp = ValidateOperationTimestamp(occurredAtUtc);

        var domainEvent = new OrderSubmittedDomainEvent(
            Id,
            TotalAmount,
            timestamp);

        CompleteTransition(
            OrderStatus.Submitted,
            domainEvent);
    }

    public void Pay(
        Money paidAmount,
        DateTimeOffset occurredAtUtc)
    {
        EnsureStatus(OrderStatus.Submitted);

        ArgumentNullException.ThrowIfNull(paidAmount);

        var timestamp = ValidateOperationTimestamp(occurredAtUtc);

        EnsureMatchingCurrency(paidAmount);

        if (!TotalAmount.Equals(paidAmount))
        {
            throw new InvalidOperationException(
                "Paid amount must match the total order amount.");
        }

        var domainEvent = new OrderPaidDomainEvent(
            Id,
            paidAmount,
            timestamp);

        CompleteTransition(
            OrderStatus.Paid,
            domainEvent);
    }

    public void Ship(DateTimeOffset occurredAtUtc)
    {
        EnsureStatus(OrderStatus.Paid);

        var timestamp = ValidateOperationTimestamp(occurredAtUtc);

        var domainEvent = new OrderShippedDomainEvent(
            Id,
            timestamp);

        CompleteTransition(
            OrderStatus.Shipped,
            domainEvent);
    }

    public void Deliver(DateTimeOffset occurredAtUtc)
    {
        EnsureStatus(OrderStatus.Shipped);

        var timestamp = ValidateOperationTimestamp(occurredAtUtc);

        var domainEvent = new OrderDeliveredDomainEvent(
            Id,
            timestamp);

        CompleteTransition(
            OrderStatus.Delivered,
            domainEvent);
    }

    public void Cancel(DateTimeOffset occurredAtUtc)
    {
        if (Status is not (OrderStatus.Pending or OrderStatus.Submitted))
        {
            throw new InvalidOperationException(
                $"An order with status '{Status}' cannot be cancelled.");
        }

        var timestamp = ValidateOperationTimestamp(occurredAtUtc);

        var domainEvent = new OrderCancelledDomainEvent(
            Id,
            Status,
            timestamp);

        CompleteTransition(
            OrderStatus.Cancelled,
            domainEvent);
    }

    private void CompleteTransition(
        OrderStatus newStatus,
        IDomainEvent domainEvent)
    {
        Status = newStatus;
        UpdatedAtUtc = domainEvent.OccurredAtUtc;

        RaiseDomainEvent(domainEvent);
    }

    private Money CalculateTotal(IEnumerable<Money> subtotals)
        => subtotals.Aggregate(
            Money.Zero(Currency),
            (total, subtotal) => total + subtotal);

    private OrderItem GetRequiredItem(OrderItemId itemId)
    {
        if (itemId == default)
        {
            throw new ArgumentException(
                "Order item identifier cannot be empty.",
                nameof(itemId));
        }

        return _items.SingleOrDefault(item => item.Id == itemId)
            ?? throw new KeyNotFoundException(
                $"Order item '{itemId}' was not found.");
    }

    private void EnsureStatus(OrderStatus expectedStatus)
    {
        if (Status != expectedStatus)
        {
            throw new InvalidOperationException(
                $"Operation requires order status '{expectedStatus}', " +
                $"but the current status is '{Status}'.");
        }
    }

    private void EnsureHasItems()
    {
        if (_items.Count == 0)
        {
            throw new InvalidOperationException(
                "An order must contain at least one item.");
        }
    }

    private void EnsureMatchingCurrency(Money money)
    {
        if (!string.Equals(
                Currency,
                money.Currency,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Currency '{money.Currency}' does not match " +
                $"order currency '{Currency}'.");
        }
    }

    private void EnsureUniqueItemId(OrderItemId itemId)
    {
        if (_items.Any(item => item.Id == itemId))
        {
            throw new InvalidOperationException(
                $"Order item identifier '{itemId}' already exists.");
        }
    }

    private void EnsureUniqueProduct(ProductId productId)
    {
        if (_items.Any(item => item.ProductId == productId))
        {
            throw new InvalidOperationException(
                $"Product '{productId}' already exists in the order.");
        }
    }

    private DateTimeOffset ValidateOperationTimestamp(
        DateTimeOffset occurredAtUtc)
    {
        var timestamp = NormalizeTimestamp(occurredAtUtc);

        if (timestamp < UpdatedAtUtc)
        {
            throw new ArgumentOutOfRangeException(
                nameof(occurredAtUtc),
                occurredAtUtc,
                "Operation timestamp cannot precede the last order update.");
        }

        return timestamp;
    }

    private static DateTimeOffset NormalizeTimestamp(
        DateTimeOffset occurredAtUtc)
    {
        if (occurredAtUtc == default)
        {
            throw new ArgumentException(
                "Operation timestamp cannot be default.",
                nameof(occurredAtUtc));
        }

        return occurredAtUtc.ToUniversalTime();
    }
}
