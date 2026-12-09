using OrderManagement.Application.Common.Abstractions.Messaging;

namespace OrderManagement.Application.Orders.Commands.ChangeOrderItemQuantity;

public sealed record ChangeOrderItemQuantityCommand(
    Guid OrderId,
    Guid OrderItemId,
    int Quantity) : ICommand;
