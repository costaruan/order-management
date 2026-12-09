using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Orders.DTOs;

namespace OrderManagement.Application.Orders.Queries.GetOrderById;

public sealed record GetOrderByIdQuery(
    Guid OrderId) : IQuery<OrderDto>;
