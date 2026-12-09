using FluentValidation;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Application.Common.Abstractions.Services;
using OrderManagement.Application.Common.Results;
using OrderManagement.Application.Orders.Errors;
using OrderManagement.Domain.Orders.Enums;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Application.Orders.Commands.ChangeOrderItemQuantity;

public sealed class ChangeOrderItemQuantityCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IValidator<ChangeOrderItemQuantityCommand> validator)
        : ICommandHandler<ChangeOrderItemQuantityCommand>
{
    private readonly IOrderRepository _orderRepository = orderRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly IValidator<ChangeOrderItemQuantityCommand> _validator = validator;

    public async Task<Result> HandleAsync(
        ChangeOrderItemQuantityCommand command,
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

        var itemId = new OrderItemId(command.OrderItemId);

        var item = order.Items.SingleOrDefault(
            item => item.Id == itemId);

        if (item is null)
        {
            return Result.Failure(
                OrderErrors.ItemNotFound(command.OrderItemId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var previousQuantity = item.Quantity;

        var occurredAtUtc = _dateTimeProvider.UtcNow;

        try
        {
            order.ChangeItemQuantity(
                itemId,
                command.Quantity,
                occurredAtUtc);
        }
        catch (OverflowException)
        {
            return Result.Failure(
                OrderErrors.AmountOverflow);
        }

        if (item.Quantity == previousQuantity)
        {
            return Result.Success();
        }

        _orderRepository.Update(order);

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

        return Result.Success();
    }
}
