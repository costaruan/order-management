using FluentValidation;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Application.Common.Abstractions.Services;
using OrderManagement.Application.Common.Results;
using OrderManagement.Application.Orders.Errors;
using OrderManagement.Domain.Orders.Enums;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Application.Orders.Commands.AddOrderItem;

public sealed class AddOrderItemCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IGuidGenerator guidGenerator,
    IValidator<AddOrderItemCommand> validator)
        : ICommandHandler<AddOrderItemCommand, Guid>
{
    private readonly IOrderRepository _orderRepository = orderRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly IGuidGenerator _guidGenerator = guidGenerator;
    private readonly IValidator<AddOrderItemCommand> _validator = validator;

    public async Task<Result<Guid>> HandleAsync(
        AddOrderItemCommand command,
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

            return Result<Guid>.Failure(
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
            return Result<Guid>.Failure(
                OrderErrors.NotFound(command.OrderId));
        }

        if (order.Status != OrderStatus.Pending)
        {
            return Result<Guid>.Failure(
                OrderErrors.InvalidStatus(
                    order.Status,
                    OrderStatus.Pending));
        }

        var productId = new ProductId(command.ProductId);

        var unitPrice = new Money(
            command.UnitPrice,
            command.Currency);

        if (!string.Equals(
                order.Currency,
                unitPrice.Currency,
                StringComparison.Ordinal))
        {
            return Result<Guid>.Failure(
                OrderErrors.CurrencyMismatch(
                    order.Currency,
                    unitPrice.Currency));
        }

        if (order.Items.Any(item => item.ProductId == productId))
        {
            return Result<Guid>.Failure(
                OrderErrors.DuplicateProduct(command.ProductId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var itemId = new OrderItemId(
            _guidGenerator.NewGuid());

        var occurredAtUtc = _dateTimeProvider.UtcNow;

        try
        {
            order.AddItem(
                itemId,
                productId,
                command.Quantity,
                unitPrice,
                occurredAtUtc);
        }
        catch (OverflowException)
        {
            return Result<Guid>.Failure(
                OrderErrors.AmountOverflow);
        }

        _orderRepository.Update(order);

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

        return Result<Guid>.Success(itemId.Value);
    }
}
