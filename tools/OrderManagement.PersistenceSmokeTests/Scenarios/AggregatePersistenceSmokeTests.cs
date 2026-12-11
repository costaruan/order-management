using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Application.Common.Results;
using OrderManagement.Application.Orders.Commands.AddOrderItem;
using OrderManagement.Application.Orders.Commands.CancelOrder;
using OrderManagement.Application.Orders.Commands.ChangeOrderItemQuantity;
using OrderManagement.Application.Orders.Commands.CreateOrder;
using OrderManagement.Application.Orders.Commands.DeliverOrder;
using OrderManagement.Application.Orders.Commands.PayOrder;
using OrderManagement.Application.Orders.Commands.RemoveOrderItem;
using OrderManagement.Application.Orders.Commands.ShipOrder;
using OrderManagement.Application.Orders.Commands.SubmitOrder;
using OrderManagement.Application.Orders.DTOs;
using OrderManagement.Application.Orders.Errors;
using OrderManagement.Application.Orders.Queries.GetOrderById;
using OrderManagement.Application.Orders.Queries.GetOrdersByCustomerId;
using OrderManagement.Domain.Orders.Entities;
using OrderManagement.Domain.Orders.Enums;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Domain.Orders.ValueObjects;
using OrderManagement.Infrastructure.Persistence;
using OrderManagement.PersistenceSmokeTests.Common;
using OrderManagement.PersistenceSmokeTests.Fixtures;

namespace OrderManagement.PersistenceSmokeTests.Scenarios;

internal sealed class AggregatePersistenceSmokeTests(
    IServiceScopeFactory scopeFactory,
    DeterministicTimeProvider clock)
{
    private static readonly Guid CustomerId =
        Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherCustomerId =
        Guid.Parse("10000000-0000-4000-8000-000000000002");

    private static readonly Guid UnknownCustomerId =
        Guid.Parse("10000000-0000-4000-8000-000000000003");

    private static readonly Guid ProductId =
        Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherProductId =
        Guid.Parse("20000000-0000-4000-8000-000000000002");

    private const string Currency = "BRL";

    public async Task RunAsync(
        CancellationToken cancellationToken = default)
    {
        Console.WriteLine();
        Console.WriteLine("Aggregate persistence smoke tests");

        var deliveredOrder = await VerifyOrderLifecycleAsync(
            cancellationToken);

        var cancelledPendingOrder = await VerifyCancellationAsync(
            CustomerId,
            submitBeforeCancellation: false,
            cancellationToken);

        var cancelledSubmittedOrder = await VerifyCancellationAsync(
            OtherCustomerId,
            submitBeforeCancellation: true,
            cancellationToken);

        await VerifyCustomerQueriesAsync(
            deliveredOrder,
            cancelledPendingOrder,
            cancelledSubmittedOrder,
            cancellationToken);

        await VerifyRepositoryRemovalAsync(
            deliveredOrder,
            cancellationToken);

        await VerifyDatabaseCascadeDeletionAsync(
            cancelledSubmittedOrder,
            cancellationToken);

        await VerifyRepositoryRemovalAsync(
            cancelledPendingOrder,
            cancellationToken);

        await VerifyEmptyDatabaseAsync(
            cancellationToken);

        Console.WriteLine();
        Console.WriteLine(
            "Aggregate persistence smoke tests completed.");
    }

    private async Task<ExpectedOrder> VerifyOrderLifecycleAsync(
        CancellationToken cancellationToken)
    {
        var order = await CreateOrderAsync(
            CustomerId,
            cancellationToken);

        // Submission without items must be rejected.
        RequireFailure(
            await ExecuteCommandAsync(
                new SubmitOrderCommand(order.Id),
                cancellationToken),
            OrderErrors.EmptyOrder);

        await VerifyPersistedOrderAsync(
            order,
            cancellationToken);

        // Insert the first dependent entity.
        order = await AddItemAsync(
            order,
            ProductId,
            quantity: 2,
            unitPrice: 12.3456m,
            cancellationToken);

        var firstItem = order.Items.Single();

        // Insert another dependent with four fractional digits.
        order = await AddItemAsync(
            order,
            OtherProductId,
            quantity: 1,
            unitPrice: 0.0001m,
            cancellationToken);

        var secondItem = order.Items.Single(
            item => item.ProductId == OtherProductId);

        SmokeTestAssert.Equal(
            24.6913m,
            CalculateExpectedTotal(order),
            "Initial exact monetary total.");

        // Duplicate products must not be accepted.
        RequireFailure(
            await ExecuteCommandAsync<AddOrderItemCommand, Guid>(
                new AddOrderItemCommand(
                    order.Id,
                    ProductId,
                    1,
                    10m,
                    Currency),
                cancellationToken),
            OrderErrors.DuplicateProduct(ProductId));

        // Excessive fractional precision must not be rounded silently.
        RequireFailure(
            await ExecuteCommandAsync<AddOrderItemCommand, Guid>(
                new AddOrderItemCommand(
                    order.Id,
                    OtherProductId,
                    1,
                    1.00001m,
                    Currency),
                cancellationToken),
            OrderErrors.InvalidUnitPrice);

        await VerifyPersistedOrderAsync(
            order,
            cancellationToken);

        // Modify the quantity of an existing dependent.
        var changedAt = AdvanceClock();

        RequireSuccess(
            await ExecuteCommandAsync(
                new ChangeOrderItemQuantityCommand(
                    order.Id,
                    firstItem.Id,
                    3),
                cancellationToken),
            "Change item quantity.");

        firstItem = firstItem with { Quantity = 3 };

        order = order with
        {
            UpdatedAtUtc = changedAt,
            Items = [firstItem, secondItem]
        };

        var versionBeforeNoOp = await VerifyPersistedOrderAsync(
            order,
            cancellationToken);

        SmokeTestAssert.Equal(
            37.0369m,
            CalculateExpectedTotal(order),
            "Total after quantity modification.");

        // Repeating the existing quantity must not update the root.
        AdvanceClock();

        RequireSuccess(
            await ExecuteCommandAsync(
                new ChangeOrderItemQuantityCommand(
                    order.Id,
                    firstItem.Id,
                    firstItem.Quantity),
                cancellationToken),
            "Repeated quantity is a successful no-op.");

        var versionAfterNoOp = await VerifyPersistedOrderAsync(
            order,
            cancellationToken);

        SmokeTestAssert.Require(
            versionBeforeNoOp.SequenceEqual(versionAfterNoOp),
            "No-op preserves the original rowversion.");

        // Remove the second dependent through the aggregate.
        changedAt = AdvanceClock();

        RequireSuccess(
            await ExecuteCommandAsync(
                new RemoveOrderItemCommand(
                    order.Id,
                    secondItem.Id),
                cancellationToken),
            "Remove order item.");

        order = order with
        {
            UpdatedAtUtc = changedAt,
            Items = [firstItem]
        };

        await VerifyPersistedOrderAsync(
            order,
            cancellationToken);

        await VerifyItemDoesNotExistAsync(
            secondItem.Id,
            cancellationToken);

        SmokeTestAssert.Equal(
            37.0368m,
            CalculateExpectedTotal(order),
            "Total after orphan removal.");

        // Pending -> Submitted.
        order = await TransitionAsync(
            order,
            new SubmitOrderCommand(order.Id),
            OrderStatus.Submitted,
            cancellationToken);

        // Submitted orders cannot be modified.
        RequireFailure(
            await ExecuteCommandAsync(
                new ChangeOrderItemQuantityCommand(
                    order.Id,
                    firstItem.Id,
                    10),
                cancellationToken),
            OrderErrors.InvalidStatus(
                OrderStatus.Submitted,
                OrderStatus.Pending));

        // Payment must match the total exactly.
        RequireFailure(
            await ExecuteCommandAsync(
                new PayOrderCommand(
                    order.Id,
                    37.0367m,
                    Currency),
                cancellationToken),
            OrderErrors.PaymentAmountMismatch);

        // Numerically correct payment with incorrect currency.
        RequireFailure(
            await ExecuteCommandAsync(
                new PayOrderCommand(
                    order.Id,
                    37.0368m,
                    "USD"),
                cancellationToken),
            OrderErrors.CurrencyMismatch(
                Currency,
                "USD"));

        // Payment with unsupported precision.
        RequireFailure(
            await ExecuteCommandAsync(
                new PayOrderCommand(
                    order.Id,
                    37.03681m,
                    Currency),
                cancellationToken),
            OrderErrors.InvalidPaymentAmount);

        await VerifyPersistedOrderAsync(
            order,
            cancellationToken);

        // Submitted -> Paid.
        order = await TransitionAsync(
            order,
            new PayOrderCommand(
                order.Id,
                37.0368m,
                Currency),
            OrderStatus.Paid,
            cancellationToken);

        // Paid orders cannot be cancelled.
        RequireFailure(
            await ExecuteCommandAsync(
                new CancelOrderCommand(order.Id),
                cancellationToken),
            OrderErrors.CannotCancel(OrderStatus.Paid));

        await VerifyPersistedOrderAsync(
            order,
            cancellationToken);

        // Paid -> Shipped.
        order = await TransitionAsync(
            order,
            new ShipOrderCommand(order.Id),
            OrderStatus.Shipped,
            cancellationToken);

        // Shipped -> Delivered.
        order = await TransitionAsync(
            order,
            new DeliverOrderCommand(order.Id),
            OrderStatus.Delivered,
            cancellationToken);

        return order;
    }

    private async Task<ExpectedOrder> VerifyCancellationAsync(
        Guid customerId,
        bool submitBeforeCancellation,
        CancellationToken cancellationToken)
    {
        var order = await CreateOrderAsync(
            customerId,
            cancellationToken);

        // Exercise the upper monetary boundary without overflow.
        order = await AddItemAsync(
            order,
            ProductId,
            quantity: 1,
            unitPrice: Money.MaxAmount,
            cancellationToken);

        if (submitBeforeCancellation)
        {
            order = await TransitionAsync(
                order,
                new SubmitOrderCommand(order.Id),
                OrderStatus.Submitted,
                cancellationToken);
        }

        order = await TransitionAsync(
            order,
            new CancelOrderCommand(order.Id),
            OrderStatus.Cancelled,
            cancellationToken);

        SmokeTestAssert.Equal(
            Money.MaxAmount,
            CalculateExpectedTotal(order),
            "Cancellation preserves the maximum monetary amount.");

        return order;
    }

    private async Task<ExpectedOrder> CreateOrderAsync(
        Guid customerId,
        CancellationToken cancellationToken)
    {
        var createdAt = AdvanceClock();

        var result =
            await ExecuteCommandAsync<CreateOrderCommand, Guid>(
                new CreateOrderCommand(
                    customerId,
                    " brl "),
                cancellationToken);

        RequireSuccess(
            result,
            "Create order.");

        SmokeTestAssert.Require(
            result.Value != Guid.Empty,
            "Application-generated order identifier.");

        var order = new ExpectedOrder(
            result.Value,
            customerId,
            OrderStatus.Pending,
            createdAt,
            createdAt,
            []);

        await VerifyPersistedOrderAsync(
            order,
            cancellationToken);

        return order;
    }

    private async Task<ExpectedOrder> AddItemAsync(
        ExpectedOrder order,
        Guid productId,
        int quantity,
        decimal unitPrice,
        CancellationToken cancellationToken)
    {
        var updatedAt = AdvanceClock();

        var result =
            await ExecuteCommandAsync<AddOrderItemCommand, Guid>(
                new AddOrderItemCommand(
                    order.Id,
                    productId,
                    quantity,
                    unitPrice,
                    " brl "),
                cancellationToken);

        RequireSuccess(
            result,
            "Add order item.");

        SmokeTestAssert.Require(
            result.Value != Guid.Empty,
            "Application-generated order item identifier.");

        var item = new ExpectedItem(
            result.Value,
            productId,
            quantity,
            unitPrice);

        order = order with
        {
            UpdatedAtUtc = updatedAt,
            Items = [.. order.Items, item]
        };

        await VerifyPersistedOrderAsync(
            order,
            cancellationToken);

        return order;
    }

    private async Task<ExpectedOrder> TransitionAsync<TCommand>(
        ExpectedOrder order,
        TCommand command,
        OrderStatus expectedStatus,
        CancellationToken cancellationToken)
        where TCommand : ICommand
    {
        var updatedAt = AdvanceClock();

        RequireSuccess(
            await ExecuteCommandAsync(
                command,
                cancellationToken),
            $"Transition to {expectedStatus}.");

        order = order with
        {
            Status = expectedStatus,
            UpdatedAtUtc = updatedAt
        };

        await VerifyPersistedOrderAsync(
            order,
            cancellationToken);

        return order;
    }

    private async Task<byte[]> VerifyPersistedOrderAsync(
        ExpectedOrder expected,
        CancellationToken cancellationToken)
    {
        // Query handler and repository verification use separate scopes.
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider
                .GetRequiredService<
                    IQueryHandler<GetOrderByIdQuery, OrderDto>>();

            var result = await handler.HandleAsync(
                new GetOrderByIdQuery(expected.Id),
                cancellationToken);

            RequireSuccess(
                result,
                "Retrieve persisted order through query handler.");

            VerifyOrderDto(
                expected,
                result.Value);
        }

        await using var repositoryScope =
            scopeFactory.CreateAsyncScope();

        var provider = repositoryScope.ServiceProvider;

        var repository =
            provider.GetRequiredService<IOrderRepository>();

        var context =
            provider.GetRequiredService<OrderManagementDbContext>();

        var orderId = new OrderId(expected.Id);

        SmokeTestAssert.Require(
            await repository.ExistsAsync(
                orderId,
                cancellationToken),
            "Persisted order exists.");

        var order = await repository.GetByIdAsync(
            orderId,
            cancellationToken)
            ?? throw new InvalidOperationException(
                "The persisted order was not found.");

        SmokeTestAssert.Equal(
            orderId,
            order.Id,
            "Strongly typed OrderId round trip.");

        SmokeTestAssert.Equal(
            new CustomerId(expected.CustomerId),
            order.CustomerId,
            "Strongly typed CustomerId round trip.");

        SmokeTestAssert.Equal(
            Currency,
            order.Currency,
            "Normalized order currency.");

        SmokeTestAssert.Equal(
            expected.Status,
            order.Status,
            "Persisted lifecycle status.");

        SmokeTestAssert.Require(
            order.CreatedAtUtc.EqualsExact(expected.CreatedAtUtc),
            "Creation timestamp and UTC offset preserved.");

        SmokeTestAssert.Require(
            order.UpdatedAtUtc.EqualsExact(expected.UpdatedAtUtc),
            "Update timestamp and UTC offset preserved.");

        SmokeTestAssert.Require(
            context.Entry(order)
                .Collection(entity => entity.Items)
                .IsLoaded,
            "Complete aggregate collection loaded.");

        SmokeTestAssert.Equal(
            expected.Items.Length,
            order.Items.Count,
            "Persisted item count.");

        SmokeTestAssert.Require(
            order.DomainEvents.Count == 0,
            "Materialization does not raise Domain events.");

        foreach (var expectedItem in expected.Items)
        {
            var item = order.Items.Single(
                entity => entity.Id.Value == expectedItem.Id);

            SmokeTestAssert.Equal(
                new OrderItemId(expectedItem.Id),
                item.Id,
                "Strongly typed OrderItemId round trip.");

            SmokeTestAssert.Equal(
                new ProductId(expectedItem.ProductId),
                item.ProductId,
                "Strongly typed ProductId round trip.");

            SmokeTestAssert.Equal(
                expectedItem.Quantity,
                item.Quantity,
                "Persisted item quantity.");

            SmokeTestAssert.Equal(
                expectedItem.UnitPrice,
                item.UnitPrice.Amount,
                "Exact unit price round trip.");

            SmokeTestAssert.Equal(
                Currency,
                item.UnitPrice.Currency,
                "Normalized unit price currency.");

            SmokeTestAssert.Require(
                item.UnitPrice.Equals(
                    new Money(
                        expectedItem.UnitPrice,
                        Currency)),
                "Immutable Money value equality.");

            SmokeTestAssert.Equal(
                expectedItem.UnitPrice * expectedItem.Quantity,
                item.Subtotal.Amount,
                "Computed item subtotal.");

            SmokeTestAssert.Equal(
                orderId,
                context.Entry(item)
                    .Property<OrderId>("OrderId")
                    .CurrentValue,
                "Strongly typed shadow foreign key.");
        }

        SmokeTestAssert.Require(
            order.TotalAmount.Equals(
                new Money(
                    CalculateExpectedTotal(expected),
                    Currency)),
            "Exact computed aggregate total.");

        var rowVersion = context.Entry(order)
            .Property<byte[]>("RowVersion")
            .OriginalValue;

        SmokeTestAssert.Require(
            rowVersion is { Length: 8 },
            "Original SQL Server rowversion materialized.");

        return rowVersion!.ToArray();
    }

    private static void VerifyOrderDto(
        ExpectedOrder expected,
        OrderDto actual)
    {
        SmokeTestAssert.Equal(
            expected.Id,
            actual.Id,
            "Order DTO identifier.");

        SmokeTestAssert.Equal(
            expected.CustomerId,
            actual.CustomerId,
            "Order DTO customer identifier.");

        SmokeTestAssert.Equal(
            expected.Status.ToString(),
            actual.Status,
            "Order DTO lifecycle status.");

        SmokeTestAssert.Equal(
            Currency,
            actual.Currency,
            "Order DTO currency.");

        SmokeTestAssert.Equal(
            expected.Items.Length,
            actual.ItemCount,
            "Order DTO item count.");

        SmokeTestAssert.Equal(
            expected.Items.Length,
            actual.Items.Length,
            "Order DTO item collection.");

        SmokeTestAssert.Equal(
            CalculateExpectedTotal(expected),
            actual.TotalAmount,
            "Order DTO total.");

        SmokeTestAssert.Require(
            actual.CreatedAtUtc.EqualsExact(expected.CreatedAtUtc) &&
            actual.UpdatedAtUtc.EqualsExact(expected.UpdatedAtUtc),
            "Order DTO timestamps.");

        foreach (var expectedItem in expected.Items)
        {
            var item = actual.Items.Single(
                entity => entity.Id == expectedItem.Id);

            SmokeTestAssert.Require(
                item.ProductId == expectedItem.ProductId &&
                item.Quantity == expectedItem.Quantity &&
                item.UnitPrice == expectedItem.UnitPrice &&
                item.Subtotal ==
                    expectedItem.UnitPrice * expectedItem.Quantity &&
                item.Currency == Currency,
                "Order item DTO values.");
        }
    }

    private async Task VerifyCustomerQueriesAsync(
        ExpectedOrder first,
        ExpectedOrder second,
        ExpectedOrder third,
        CancellationToken cancellationToken)
    {
        await VerifyCustomerOrdersAsync(
            CustomerId,
            [first, second],
            cancellationToken);

        await VerifyCustomerOrdersAsync(
            OtherCustomerId,
            [third],
            cancellationToken);

        await VerifyCustomerOrdersAsync(
            UnknownCustomerId,
            [],
            cancellationToken);
    }

    private async Task VerifyCustomerOrdersAsync(
        Guid customerId,
        ExpectedOrder[] expected,
        CancellationToken cancellationToken)
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var handler = scope.ServiceProvider
            .GetRequiredService<
                IQueryHandler<
                    GetOrdersByCustomerIdQuery,
                    IReadOnlyCollection<OrderSummaryDto>>>();

        var result = await handler.HandleAsync(
            new GetOrdersByCustomerIdQuery(customerId),
            cancellationToken);

        RequireSuccess(
            result,
            "Query orders by customer.");

        SmokeTestAssert.Equal(
            expected.Length,
            result.Value.Count,
            "Customer query result count.");

        SmokeTestAssert.Require(
            result.Value.Select(order => order.Id)
                .ToHashSet()
                .SetEquals(expected.Select(order => order.Id)),
            "Customer query returns only expected orders.");

        foreach (var expectedOrder in expected)
        {
            var summary = result.Value.Single(
                order => order.Id == expectedOrder.Id);

            SmokeTestAssert.Require(
                summary.CustomerId == customerId &&
                summary.Status == expectedOrder.Status.ToString() &&
                summary.Currency == Currency &&
                summary.ItemCount == expectedOrder.Items.Length &&
                summary.TotalAmount ==
                    CalculateExpectedTotal(expectedOrder) &&
                summary.CreatedAtUtc.EqualsExact(
                    expectedOrder.CreatedAtUtc) &&
                summary.UpdatedAtUtc.EqualsExact(
                    expectedOrder.UpdatedAtUtc),
                "Customer order summary values.");
        }
    }

    private async Task VerifyItemDoesNotExistAsync(
        Guid itemId,
        CancellationToken cancellationToken)
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var context = scope.ServiceProvider
            .GetRequiredService<OrderManagementDbContext>();

        var typedItemId = new OrderItemId(itemId);

        SmokeTestAssert.Require(
            !await context.Set<OrderItem>().AnyAsync(
                item => item.Id == typedItemId,
                cancellationToken),
            "Removed item no longer exists in SQL Server.");
    }

    private async Task VerifyRepositoryRemovalAsync(
        ExpectedOrder expected,
        CancellationToken cancellationToken)
    {
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var provider = scope.ServiceProvider;

            var repository =
                provider.GetRequiredService<IOrderRepository>();

            var unitOfWork =
                provider.GetRequiredService<IUnitOfWork>();

            var order = await repository.GetByIdAsync(
                new OrderId(expected.Id),
                cancellationToken)
                ?? throw new InvalidOperationException(
                    "Order to remove was not found.");

            repository.Remove(order);

            SmokeTestAssert.Require(
                await unitOfWork.SaveChangesAsync(
                    cancellationToken) > 0,
                "Physical aggregate removal committed.");
        }

        await VerifyDeletedOrderAsync(
            expected,
            cancellationToken);
    }

    private async Task VerifyDatabaseCascadeDeletionAsync(
        ExpectedOrder expected,
        CancellationToken cancellationToken)
    {
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<OrderManagementDbContext>();

            var orderId = new OrderId(expected.Id);

            SmokeTestAssert.Equal(
                expected.Items.Length,
                await context.Set<OrderItem>()
                    .CountAsync(
                        item =>
                            EF.Property<OrderId>(item, "OrderId")
                                == orderId,
                        cancellationToken),
                "Dependent rows exist before database cascade.");

            // Diagnostic-only operation against the isolated database.
            // Deliberately bypass EF Core's tracked cascade behavior.
            var affectedRows = await context.Orders
                .Where(order => order.Id == orderId)
                .ExecuteDeleteAsync(cancellationToken);

            SmokeTestAssert.Equal(
                1,
                affectedRows,
                "Database-level principal deletion.");
        }

        await VerifyDeletedOrderAsync(
            expected,
            cancellationToken);
    }

    private async Task VerifyDeletedOrderAsync(
        ExpectedOrder expected,
        CancellationToken cancellationToken)
    {
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider
                .GetRequiredService<IOrderRepository>();

            var context = scope.ServiceProvider
                .GetRequiredService<OrderManagementDbContext>();

            var orderId = new OrderId(expected.Id);

            SmokeTestAssert.Require(
                !await repository.ExistsAsync(
                    orderId,
                    cancellationToken),
                "Deleted order no longer exists.");

            SmokeTestAssert.Require(
                await repository.GetByIdAsync(
                    orderId,
                    cancellationToken) is null,
                "Repository returns null for deleted order.");

            SmokeTestAssert.Require(
                !await context.Set<OrderItem>().AnyAsync(
                    item =>
                        EF.Property<OrderId>(item, "OrderId") == orderId,
                    cancellationToken),
                "All dependent rows have been deleted.");
        }

        foreach (var item in expected.Items)
        {
            await VerifyItemDoesNotExistAsync(
                item.Id,
                cancellationToken);
        }

        await using var queryScope =
            scopeFactory.CreateAsyncScope();

        var handler = queryScope.ServiceProvider
            .GetRequiredService<
                IQueryHandler<GetOrderByIdQuery, OrderDto>>();

        RequireFailure(
            await handler.HandleAsync(
                new GetOrderByIdQuery(expected.Id),
                cancellationToken),
            OrderErrors.NotFound(expected.Id));
    }

    private async Task VerifyEmptyDatabaseAsync(
        CancellationToken cancellationToken)
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var context = scope.ServiceProvider
            .GetRequiredService<OrderManagementDbContext>();

        SmokeTestAssert.Require(
            !await context.Orders.AnyAsync(cancellationToken),
            "Orders table is empty after scenario cleanup.");

        SmokeTestAssert.Require(
            !await context.Set<OrderItem>().AnyAsync(
                cancellationToken),
            "OrderItems table is empty after scenario cleanup.");
    }

    private async Task<Result> ExecuteCommandAsync<TCommand>(
        TCommand command,
        CancellationToken cancellationToken)
        where TCommand : ICommand
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var handler = scope.ServiceProvider
            .GetRequiredService<ICommandHandler<TCommand>>();

        return await handler.HandleAsync(
            command,
            cancellationToken);
    }

    private async Task<Result<TResponse>>
        ExecuteCommandAsync<TCommand, TResponse>(
            TCommand command,
            CancellationToken cancellationToken)
        where TCommand : ICommand<TResponse>
        where TResponse : notnull
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var handler = scope.ServiceProvider
            .GetRequiredService<
                ICommandHandler<TCommand, TResponse>>();

        return await handler.HandleAsync(
            command,
            cancellationToken);
    }

    private DateTimeOffset AdvanceClock()
    {
        clock.Advance(TimeSpan.FromSeconds(1));

        return clock.GetUtcNow();
    }

    private static decimal CalculateExpectedTotal(
        ExpectedOrder order)
        => order.Items.Sum(
            item => item.UnitPrice * item.Quantity);

    private static void RequireSuccess(
        Result result,
        string description)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException(
                $"Smoke test failed: {description} " +
                $"Error: {result.Error.Code}. " +
                result.Error.Description);
        }

        SmokeTestAssert.Require(
            result.IsSuccess,
            description);
    }

    private static void RequireFailure(
        Result result,
        Error expectedError)
    {
        SmokeTestAssert.Require(
            result.IsFailure,
            $"Operation rejected: {expectedError.Code}.");

        SmokeTestAssert.Equal(
            expectedError.Code,
            result.Error.Code,
            "Expected error code.");

        SmokeTestAssert.Equal(
            expectedError.Type,
            result.Error.Type,
            "Expected error classification.");
    }

    private sealed record ExpectedOrder(
        Guid Id,
        Guid CustomerId,
        OrderStatus Status,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset UpdatedAtUtc,
        ExpectedItem[] Items);

    private sealed record ExpectedItem(
        Guid Id,
        Guid ProductId,
        int Quantity,
        decimal UnitPrice);
}
