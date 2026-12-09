using OrderManagement.Application.Common.Abstractions.Messaging;

namespace OrderManagement.Application.Orders.Commands.DeliverOrder;

public sealed record DeliverOrderCommand(
    Guid OrderId) : ICommand;
