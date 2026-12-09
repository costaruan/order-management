using FluentValidation;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Results;
using OrderManagement.Application.Common.Validation;
using OrderManagement.Application.Orders.DTOs;
using OrderManagement.Application.Orders.Mappings;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Domain.Orders.ValueObjects;
using System.Collections.Immutable;

namespace OrderManagement.Application.Orders.Queries.GetOrdersByCustomerId;

public sealed class GetOrdersByCustomerIdQueryHandler(
    IOrderRepository orderRepository,
    IValidator<GetOrdersByCustomerIdQuery> validator)
        : IQueryHandler<
            GetOrdersByCustomerIdQuery,
            IReadOnlyCollection<OrderSummaryDto>>
{
    private readonly IOrderRepository _orderRepository = orderRepository;
    private readonly IValidator<GetOrdersByCustomerIdQuery> _validator = validator;

    public async Task<Result<IReadOnlyCollection<OrderSummaryDto>>> HandleAsync(
        GetOrdersByCustomerIdQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        cancellationToken.ThrowIfCancellationRequested();

        var validationResult = await _validator.ValidateAsync(
            query,
            cancellationToken);

        if (!validationResult.IsValid)
        {
            return validationResult
                .ToFailureResult<IReadOnlyCollection<OrderSummaryDto>>();
        }

        var customerId = new CustomerId(query.CustomerId);

        var orders = await _orderRepository.GetByCustomerIdAsync(
            customerId,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        var orderDtos = orders
            .Select(static order => order.ToSummaryDto())
            .ToImmutableArray();

        cancellationToken.ThrowIfCancellationRequested();

        return Result<IReadOnlyCollection<OrderSummaryDto>>.Success(
            orderDtos);
    }
}
