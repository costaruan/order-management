using OrderManagement.Domain.Common;
using OrderManagement.Domain.Orders.Enums;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Domain.Orders.Events;

public sealed record OrderCancelledDomainEvent : IDomainEvent
{
    public OrderId OrderId { get; }

    public OrderStatus PreviousStatus { get; }

    public DateTimeOffset OccurredAtUtc { get; }

    public OrderCancelledDomainEvent(
        OrderId orderId,
        OrderStatus previousStatus,
        DateTimeOffset occurredAtUtc)
    {
        if (orderId == default)
        {
            throw new ArgumentException(
                "Order identifier cannot be empty.",
                nameof(orderId));
        }

        if (!Enum.IsDefined(previousStatus))
        {
            throw new ArgumentOutOfRangeException(
                nameof(previousStatus),
                previousStatus,
                "Invalid order status.");
        }

        OrderId = orderId;
        PreviousStatus = previousStatus;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
    }
}
