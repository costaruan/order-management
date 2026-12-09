using FluentValidation;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Application.Common.Abstractions.Services;
using OrderManagement.Application.Common.Results;
using OrderManagement.Application.Orders.Errors;
using OrderManagement.Domain.Orders.Enums;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Application.Orders.Commands.SubmitOrder;

public sealed class SubmitOrderCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IValidator<SubmitOrderCommand> validator)
        : ICommandHandler<SubmitOrderCommand>
{
    private readonly IOrderRepository _orderRepository = orderRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly IValidator<SubmitOrderCommand> _validator = validator;

    public async Task<Result> HandleAsync(
        SubmitOrderCommand command,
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

        if (order.Status != OrderStatus.Pending)
        {
            return Result.Failure(
                OrderErrors.InvalidStatus(
                    order.Status,
                    OrderStatus.Pending));
        }

        if (order.Items.Count == 0)
        {
            return Result.Failure(
                OrderErrors.EmptyOrder);
        }

        cancellationToken.ThrowIfCancellationRequested();

        var occurredAtUtc = _dateTimeProvider.UtcNow;

        order.Submit(occurredAtUtc);

        _orderRepository.Update(order);

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

        return Result.Success();
    }
}
