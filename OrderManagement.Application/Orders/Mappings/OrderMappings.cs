using OrderManagement.Application.Orders.DTOs;
using OrderManagement.Domain.Orders;
using OrderManagement.Domain.Orders.Entities;
using OrderManagement.Domain.Orders.Enums;
using System.Collections.Immutable;

namespace OrderManagement.Application.Orders.Mappings;

public static class OrderMappings
{
    public static OrderItemDto ToDto(this OrderItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new OrderItemDto(
            Id: item.Id.Value,
            ProductId: item.ProductId.Value,
            Quantity: item.Quantity,
            UnitPrice: item.UnitPrice.Amount,
            Subtotal: item.Subtotal.Amount,
            Currency: item.UnitPrice.Currency);
    }

    public static OrderSummaryDto ToSummaryDto(this Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        return new OrderSummaryDto(
            Id: order.Id.Value,
            CustomerId: order.CustomerId.Value,
            Status: MapStatus(order.Status),
            Currency: order.Currency,
            TotalAmount: order.TotalAmount.Amount,
            ItemCount: order.Items.Count,
            CreatedAtUtc: order.CreatedAtUtc,
            UpdatedAtUtc: order.UpdatedAtUtc);
    }

    public static OrderDto ToDto(this Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var items = order.Items
            .Select(static item => item.ToDto())
            .ToImmutableArray();

        return new OrderDto(
            Id: order.Id.Value,
            CustomerId: order.CustomerId.Value,
            Status: MapStatus(order.Status),
            Currency: order.Currency,
            TotalAmount: order.TotalAmount.Amount,
            ItemCount: items.Length,
            CreatedAtUtc: order.CreatedAtUtc,
            UpdatedAtUtc: order.UpdatedAtUtc,
            Items: items);
    }

    private static string MapStatus(OrderStatus status)
        => status switch
        {
            OrderStatus.Pending => "Pending",
            OrderStatus.Submitted => "Submitted",
            OrderStatus.Paid => "Paid",
            OrderStatus.Shipped => "Shipped",
            OrderStatus.Delivered => "Delivered",
            OrderStatus.Cancelled => "Cancelled",

            _ => throw new ArgumentOutOfRangeException(
                nameof(status),
                status,
                "Unsupported order status.")
        };
}
