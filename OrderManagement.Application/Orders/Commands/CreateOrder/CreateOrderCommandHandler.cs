using FluentValidation;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Application.Common.Abstractions.Services;
using OrderManagement.Application.Common.Results;
using OrderManagement.Domain.Orders;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Application.Orders.Commands.CreateOrder;

public sealed class CreateOrderCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IGuidGenerator guidGenerator,
    IValidator<CreateOrderCommand> validator)
        : ICommandHandler<CreateOrderCommand, Guid>
{
    private readonly IOrderRepository _orderRepository = orderRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly IGuidGenerator _guidGenerator = guidGenerator;
    private readonly IValidator<CreateOrderCommand> _validator = validator;

    public async Task<Result<Guid>> HandleAsync(
        CreateOrderCommand command,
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

        var orderId = new OrderId(
            _guidGenerator.NewGuid());

        var customerId = new CustomerId(
            command.CustomerId);

        var occurredAtUtc = _dateTimeProvider.UtcNow;

        var order = Order.Create(
            orderId,
            customerId,
            command.Currency,
            occurredAtUtc);

        await _orderRepository.AddAsync(
            order,
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

        return Result<Guid>.Success(order.Id.Value);
    }
}
