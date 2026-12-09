using OrderManagement.Application.Common.Abstractions.Messaging;

namespace OrderManagement.Application.Orders.Commands.SubmitOrder;

public sealed record SubmitOrderCommand(
    Guid OrderId) : ICommand;
