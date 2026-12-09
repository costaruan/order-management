using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Orders.DTOs;

namespace OrderManagement.Application.Orders.Queries.GetOrdersByCustomerId;

public sealed record GetOrdersByCustomerIdQuery(
    Guid CustomerId) : IQuery<IReadOnlyCollection<OrderSummaryDto>>;
