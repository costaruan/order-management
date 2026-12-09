using OrderManagement.Domain.Common;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Domain.Orders.Events;

public sealed record OrderDeliveredDomainEvent : IDomainEvent
{
    public OrderId OrderId { get; }

    public DateTimeOffset OccurredAtUtc { get; }

    public OrderDeliveredDomainEvent(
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
