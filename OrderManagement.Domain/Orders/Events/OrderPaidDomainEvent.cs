using OrderManagement.Domain.Common;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Domain.Orders.Events;

public sealed record OrderPaidDomainEvent : IDomainEvent
{
    public OrderId OrderId { get; }

    public Money PaidAmount { get; }

    public DateTimeOffset OccurredAtUtc { get; }

    public OrderPaidDomainEvent(
        OrderId orderId,
        Money paidAmount,
        DateTimeOffset occurredAtUtc)
    {
        if (orderId == default)
        {
            throw new ArgumentException(
                "Order identifier cannot be empty.",
                nameof(orderId));
        }

        ArgumentNullException.ThrowIfNull(paidAmount);

        OrderId = orderId;
        PaidAmount = paidAmount;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
    }
}
