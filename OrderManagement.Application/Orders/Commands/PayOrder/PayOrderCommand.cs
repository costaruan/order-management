using OrderManagement.Application.Common.Abstractions.Messaging;

namespace OrderManagement.Application.Orders.Commands.PayOrder;

public sealed record PayOrderCommand(
    Guid OrderId,
    decimal PaidAmount,
    string Currency) : ICommand;
