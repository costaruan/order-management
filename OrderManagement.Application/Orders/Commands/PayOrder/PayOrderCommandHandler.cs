using FluentValidation;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Application.Common.Abstractions.Services;
using OrderManagement.Application.Common.Results;
using OrderManagement.Application.Orders.Errors;
using OrderManagement.Domain.Orders.Enums;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Application.Orders.Commands.PayOrder;

public sealed class PayOrderCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IValidator<PayOrderCommand> validator)
        : ICommandHandler<PayOrderCommand>
{
    private readonly IOrderRepository _orderRepository = orderRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly IValidator<PayOrderCommand> _validator = validator;

    public async Task<Result> HandleAsync(
        PayOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        cancellationToken.ThrowIfCancellationRequested();

        var validationResult = await _validator.ValidateAsync(
            command,
            cancellationToken);

        if (!validationResult.IsValid)
        {
            var failure = validationResult.Errors[0];

            return Result.Failure(
                Error.Validation(
                    failure.ErrorCode,
                    failure.ErrorMessage));
        }

        var orderId = new OrderId(command.OrderId);

        var order = await _orderRepository.GetByIdAsync(
            orderId,
            cancellationToken);

        if (order is null)
        {
            return Result.Failure(
                OrderErrors.NotFound(command.OrderId));
        }

        if (order.Status != OrderStatus.Submitted)
        {
            return Result.Failure(
                OrderErrors.InvalidStatus(
                    order.Status,
                    OrderStatus.Submitted));
        }

        var paidAmount = new Money(
            command.PaidAmount,
            command.Currency);

        if (!string.Equals(
                order.Currency,
                paidAmount.Currency,
                StringComparison.Ordinal))
        {
            return Result.Failure(
                OrderErrors.CurrencyMismatch(
                    order.Currency,
                    paidAmount.Currency));
        }

        if (!order.TotalAmount.Equals(paidAmount))
        {
            return Result.Failure(
                OrderErrors.PaymentAmountMismatch);
        }

        cancellationToken.ThrowIfCancellationRequested();

        var occurredAtUtc = _dateTimeProvider.UtcNow;

        order.Pay(
            paidAmount,
            occurredAtUtc);

        _orderRepository.Update(order);

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

        return Result.Success();
    }
}
