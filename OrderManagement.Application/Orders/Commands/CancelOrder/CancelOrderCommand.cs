using OrderManagement.Application.Common.Abstractions.Messaging;

namespace OrderManagement.Application.Orders.Commands.CancelOrder;

public sealed record CancelOrderCommand(
    Guid OrderId) : ICommand;
