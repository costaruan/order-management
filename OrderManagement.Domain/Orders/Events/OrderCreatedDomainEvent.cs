using OrderManagement.Domain.Common;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Domain.Orders.Events;

public sealed record OrderCreatedDomainEvent : IDomainEvent
{
    public OrderId OrderId { get; }

    public CustomerId CustomerId { get; }

    public DateTimeOffset OccurredAtUtc { get; }

    public OrderCreatedDomainEvent(
        OrderId orderId,
        CustomerId customerId,
        DateTimeOffset occurredAtUtc)
    {
        if (orderId == default)
        {
            throw new ArgumentException(
                "Order identifier cannot be empty.",
                nameof(orderId));
        }

        if (customerId == default)
        {
            throw new ArgumentException(
                "Customer identifier cannot be empty.",
                nameof(customerId));
        }

        OrderId = orderId;
        CustomerId = customerId;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
    }
}
