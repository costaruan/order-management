namespace OrderManagement.Application.Orders.DTOs;

public sealed record OrderItemDto(
    Guid Id,
    Guid ProductId,
    int Quantity,
    decimal UnitPrice,
    decimal Subtotal,
    string Currency);
