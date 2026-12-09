using OrderManagement.Domain.Common;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Domain.Orders.Events;

public sealed record OrderSubmittedDomainEvent : IDomainEvent
{
    public OrderId OrderId { get; }

    public Money TotalAmount { get; }

    public DateTimeOffset OccurredAtUtc { get; }

    public OrderSubmittedDomainEvent(
        OrderId orderId,
        Money totalAmount,
        DateTimeOffset occurredAtUtc)
    {
        if (orderId == default)
        {
            throw new ArgumentException(
                "Order identifier cannot be empty.",
                nameof(orderId));
        }

        ArgumentNullException.ThrowIfNull(totalAmount);

        OrderId = orderId;
        TotalAmount = totalAmount;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
    }
}
