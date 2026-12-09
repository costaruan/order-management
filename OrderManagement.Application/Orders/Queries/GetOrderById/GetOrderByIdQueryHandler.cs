using FluentValidation;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Results;
using OrderManagement.Application.Orders.DTOs;
using OrderManagement.Application.Orders.Errors;
using OrderManagement.Application.Orders.Mappings;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Application.Orders.Queries.GetOrderById;

public sealed class GetOrderByIdQueryHandler(
    IOrderRepository orderRepository,
    IValidator<GetOrderByIdQuery> validator)
        : IQueryHandler<GetOrderByIdQuery, OrderDto>
{
    private readonly IOrderRepository _orderRepository = orderRepository;
    private readonly IValidator<GetOrderByIdQuery> _validator = validator;

    public async Task<Result<OrderDto>> HandleAsync(
        GetOrderByIdQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        cancellationToken.ThrowIfCancellationRequested();

        var validationResult = await _validator.ValidateAsync(
            query,
            cancellationToken);

        if (!validationResult.IsValid)
        {
            var failure = validationResult.Errors[0];

            return Result<OrderDto>.Failure(
                Error.Validation(
                    failure.ErrorCode,
                    failure.ErrorMessage));
        }

        var orderId = new OrderId(query.OrderId);

        var order = await _orderRepository.GetByIdAsync(
            orderId,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        if (order is null)
        {
            return Result<OrderDto>.Failure(
                OrderErrors.NotFound(query.OrderId));
        }

        var orderDto = order.ToDto();

        return Result<OrderDto>.Success(orderDto);
    }
}
