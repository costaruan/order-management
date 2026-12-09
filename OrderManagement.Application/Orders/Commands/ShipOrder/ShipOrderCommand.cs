using OrderManagement.Application.Common.Abstractions.Messaging;

namespace OrderManagement.Application.Orders.Commands.ShipOrder;

public sealed record ShipOrderCommand(
    Guid OrderId) : ICommand;
