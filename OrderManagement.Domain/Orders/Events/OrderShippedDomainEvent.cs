using OrderManagement.Domain.Common;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Domain.Orders.Events;

public sealed record OrderShippedDomainEvent : IDomainEvent
{
    public OrderId OrderId { get; }

    public DateTimeOffset OccurredAtUtc { get; }

    public OrderShippedDomainEvent(
        OrderId orderId,
        DateTimeOffset occurredAtUtc)
    {
        if (orderId == default)
        {
            throw new ArgumentException(
                "Order identifier cannot be empty.",
                nameof(orderId));
        }

        OrderId = orderId;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
    }
}
