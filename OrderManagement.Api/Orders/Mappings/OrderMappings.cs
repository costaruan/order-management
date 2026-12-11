using OrderManagement.Api.Orders.Contracts.Requests;
using OrderManagement.Api.Orders.Contracts.Responses;
using OrderManagement.Application.Orders.Commands.AddOrderItem;
using OrderManagement.Application.Orders.Commands.ChangeOrderItemQuantity;
using OrderManagement.Application.Orders.Commands.CreateOrder;
using OrderManagement.Application.Orders.Commands.PayOrder;
using OrderManagement.Application.Orders.DTOs;

namespace OrderManagement.Api.Orders.Mappings;

public static class OrderMappings
{
    public static CreateOrderCommand ToCommand(this CreateOrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new CreateOrderCommand(request.CustomerId, request.Currency);
    }

    public static AddOrderItemCommand ToCommand(
        this AddOrderItemRequest request,
        Guid orderId)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new AddOrderItemCommand(
            orderId,
            request.ProductId,
            request.Quantity,
            request.UnitPrice,
            request.Currency);
    }

    public static ChangeOrderItemQuantityCommand ToCommand(
        this ChangeOrderItemQuantityRequest request,
        Guid orderId,
        Guid itemId)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new ChangeOrderItemQuantityCommand(orderId, itemId, request.Quantity);
    }

    public static PayOrderCommand ToCommand(
        this PayOrderRequest request,
        Guid orderId)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new PayOrderCommand(orderId, request.PaidAmount, request.Currency);
    }

    public static OrderItemResponse ToResponse(this OrderItemDto item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new OrderItemResponse(
            item.Id,
            item.ProductId,
            item.Quantity,
            item.UnitPrice,
            item.Subtotal,
            item.Currency);
    }

    public static OrderSummaryResponse ToResponse(this OrderSummaryDto order)
    {
        ArgumentNullException.ThrowIfNull(order);

        return new OrderSummaryResponse(
            order.Id,
            order.CustomerId,
            order.Status,
            order.Currency,
            order.TotalAmount,
            order.ItemCount,
            order.CreatedAtUtc.ToUniversalTime(),
            order.UpdatedAtUtc.ToUniversalTime());
    }

    public static OrderResponse ToResponse(this OrderDto order)
    {
        ArgumentNullException.ThrowIfNull(order);

        return new OrderResponse(
            order.Id,
            order.CustomerId,
            order.Status,
            order.Currency,
            order.TotalAmount,
            order.ItemCount,
            order.CreatedAtUtc.ToUniversalTime(),
            order.UpdatedAtUtc.ToUniversalTime(),
            [.. order.Items.Select(static item => item.ToResponse())]);
    }
}
