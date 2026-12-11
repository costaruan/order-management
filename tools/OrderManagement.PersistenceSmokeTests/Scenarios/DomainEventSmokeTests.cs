using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Exceptions;
using OrderManagement.Domain.Common;
using OrderManagement.Domain.Orders;
using OrderManagement.Domain.Orders.Entities;
using OrderManagement.Domain.Orders.Enums;
using OrderManagement.Domain.Orders.Events;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Domain.Orders.ValueObjects;
using OrderManagement.Infrastructure.Persistence;
using OrderManagement.PersistenceSmokeTests.Common;
using OrderManagement.PersistenceSmokeTests.Messaging;

namespace OrderManagement.PersistenceSmokeTests.Scenarios;

internal sealed class DomainEventSmokeTests(
    IServiceScopeFactory scopeFactory)
{
    private static readonly CustomerId TestCustomerId = new(
        Guid.Parse("30000000-0000-4000-8000-000000000001"));

    private static readonly ProductId TestProductId = new(
        Guid.Parse("40000000-0000-4000-8000-000000000001"));

    private const string Currency = "BRL";

    private const decimal UnitPrice = 12.3456m;

    private const decimal ExpectedTotal = 24.6912m;

    private const int ExpectedMaximumBatches = 100;

    public async Task RunAsync(
        CancellationToken cancellationToken = default)
    {
        Console.WriteLine();
        Console.WriteLine("Domain event and transaction smoke tests");

        await VerifyEmptyDatabaseAsync(cancellationToken);

        await VerifyDispatcherAsync(cancellationToken);

        await VerifySuccessfulCommitAsync(cancellationToken);

        await VerifyEmptyDatabaseAsync(cancellationToken);

        await VerifyHandlerFailureAsync(cancellationToken);

        await VerifyEmptyDatabaseAsync(cancellationToken);

        await VerifyRecursiveCommitAsync(cancellationToken);

        await VerifyEmptyDatabaseAsync(cancellationToken);

        await VerifyCyclicEventsAsync(cancellationToken);

        await VerifyEmptyDatabaseAsync(cancellationToken);

        await VerifyCancellationDuringDispatchAsync(
            cancellationToken);

        await VerifyEmptyDatabaseAsync(cancellationToken);

        await VerifyDatabaseRollbackAsync(cancellationToken);

        await VerifyEmptyDatabaseAsync(cancellationToken);

        Console.WriteLine();
        Console.WriteLine(
            "Domain event and transaction smoke tests completed.");
    }

    private async Task VerifyDispatcherAsync(
        CancellationToken cancellationToken)
    {
        Console.WriteLine();
        Console.WriteLine("Scenario 1: Dispatcher behavior");

        await using var scope =
            scopeFactory.CreateAsyncScope();

        await using var independentScope =
            scopeFactory.CreateAsyncScope();

        var provider = scope.ServiceProvider;

        var probe = provider
            .GetRequiredService<DomainEventProbe>();

        var independentProbe = independentScope.ServiceProvider
            .GetRequiredService<DomainEventProbe>();

        probe.Enable(cancellationToken);

        SmokeTestAssert.Require(
            !ReferenceEquals(probe, independentProbe),
            "Event probes are isolated between scopes.");

        SmokeTestAssert.Require(
            !ReferenceEquals(
                probe.Context,
                independentProbe.Context),
            "Event handler contexts are isolated between scopes.");

        SmokeTestAssert.Require(
            !independentProbe.Enabled,
            "Independent diagnostic handlers remain disabled.");

        var dispatcher = provider
            .GetRequiredService<IDomainEventDispatcher>();

        var orderId = new OrderId(
            probe.GuidGenerator.NewGuid());

        var timestamp = probe.Clock.UtcNow;

        var created = new OrderCreatedDomainEvent(
            orderId,
            TestCustomerId,
            timestamp);

        var submitted = new OrderSubmittedDomainEvent(
            orderId,
            new Money(ExpectedTotal, Currency),
            timestamp);

        var unobserved = new UnobservedDomainEvent(timestamp);

        IDomainEvent[] events =
        [
            created,
            submitted,
            unobserved
        ];

        await dispatcher.DispatchAsync(
            events,
            cancellationToken);

        AssertTrace(
            probe,
            "Heterogeneous events and handlers execute sequentially.",
            "created:first:start",
            "created:first:end",
            "created:second:start",
            "created:second:end",
            "submitted:start",
            "submitted:end");

        SmokeTestAssert.Equal(
            3,
            probe.ReceivedEvents.Count,
            "Exactly three registered handler invocations.");

        SmokeTestAssert.Require(
            ReferenceEquals(probe.ReceivedEvents[0], created) &&
            ReferenceEquals(probe.ReceivedEvents[1], created) &&
            ReferenceEquals(probe.ReceivedEvents[2], submitted),
            "Original event instances are delivered to handlers.");

        await dispatcher.DispatchAsync(
            [],
            cancellationToken);

        SmokeTestAssert.Equal(
            3,
            probe.ReceivedEvents.Count,
            "Empty dispatch does not invoke handlers.");

        using var cancelledSource =
            new CancellationTokenSource();

        cancelledSource.Cancel();

        await SmokeTestAssert.ThrowsAsync<OperationCanceledException>(
            () => dispatcher.DispatchAsync(
                events,
                cancelledSource.Token),
            "Pre-cancelled dispatch is rejected.");

        SmokeTestAssert.Equal(
            3,
            probe.ReceivedEvents.Count,
            "Cancelled dispatch invokes no additional handlers.");
    }

    private async Task VerifySuccessfulCommitAsync(
        CancellationToken cancellationToken)
    {
        Console.WriteLine();
        Console.WriteLine(
            "Scenario 2: Pre-commit reactions and successful persistence");

        OrderId originalId;
        OrderId followUpId;

        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var probe = GetEnabledProbe(
                scope.ServiceProvider,
                cancellationToken);

            var original = await StageOrderAsync(
                probe,
                cancellationToken);

            originalId = original.Id;

            Order? followUp = null;

            SmokeTestAssert.Require(
                original.DomainEvents.Single()
                    is OrderCreatedDomainEvent,
                "Order creation registers a Domain event.");

            probe.OnCreated = async (
                handlerProbe,
                domainEvent,
                token) =>
            {
                // The follow-up aggregate also raises a creation event.
                // Only the original aggregate receives this reaction.
                if (domainEvent.OrderId != original.Id)
                {
                    return;
                }

                var trackedOrder = handlerProbe.Context
                    .ChangeTracker
                    .Entries<Order>()
                    .Single(entry =>
                        entry.Entity.Id == domainEvent.OrderId)
                    .Entity;

                SmokeTestAssert.Require(
                    ReferenceEquals(original, trackedOrder),
                    "Handler operates on the original tracked aggregate.");

                SmokeTestAssert.Require(
                    !await handlerProbe.Repository.ExistsAsync(
                        domainEvent.OrderId,
                        token),
                    "Creation handler executes before database insertion.");

                SmokeTestAssert.Equal(
                    0,
                    trackedOrder.DomainEvents.Count,
                    "Captured events are cleared before dispatch.");

                AddItem(handlerProbe, trackedOrder);

                trackedOrder.Submit(
                    handlerProbe.Clock.UtcNow);

                SmokeTestAssert.Require(
                    trackedOrder.DomainEvents.Single()
                        is OrderSubmittedDomainEvent,
                    "Handler-generated event remains pending.");
            };

            probe.OnSubmitted = async (
                handlerProbe,
                domainEvent,
                token) =>
            {
                SmokeTestAssert.Equal(
                    original.Id,
                    domainEvent.OrderId,
                    "Newly raised submission event delivered.");

                SmokeTestAssert.Require(
                    domainEvent.TotalAmount.Equals(
                        new Money(ExpectedTotal, Currency)),
                    "Submission event contains the exact monetary total.");

                SmokeTestAssert.Equal(
                    0,
                    original.DomainEvents.Count,
                    "Submission event consumed in a subsequent batch.");

                SmokeTestAssert.Require(
                    !await handlerProbe.Repository.ExistsAsync(
                        original.Id,
                        token),
                    "Subsequent event also executes before persistence.");

                // Stage another aggregate in the same Unit of Work.
                followUp = await StageOrderAsync(
                    handlerProbe,
                    token);
            };

            SmokeTestAssert.Require(
                await probe.UnitOfWork.SaveChangesAsync(
                    cancellationToken) > 0,
                "Original and handler-staged changes committed.");

            var committedFollowUp = followUp
                ?? throw new InvalidOperationException(
                    "The submission handler did not stage an order.");

            followUpId = committedFollowUp.Id;

            AssertTrace(
                probe,
                "Newly raised events execute in subsequent batches.",
                "created:first:start",
                "created:first:end",
                "created:second:start",
                "created:second:end",
                "submitted:start",
                "submitted:end",
                "created:first:start",
                "created:first:end",
                "created:second:start",
                "created:second:end");

            SmokeTestAssert.Equal(
                5,
                probe.ReceivedEvents.Count,
                "Expected handler invocations across three batches.");

            SmokeTestAssert.Require(
                probe.ReceivedEvents[3]
                    is OrderCreatedDomainEvent followUpEvent &&
                followUpEvent.OrderId == followUpId,
                "Handler-created aggregate event delivered.");

            SmokeTestAssert.Require(
                probe.Context.ChangeTracker
                    .Entries<IHasDomainEvents>()
                    .All(entry =>
                        entry.Entity.DomainEvents.Count == 0),
                "All pending Domain event collections consumed.");

            var invocationCount = probe.ReceivedEvents.Count;

            SmokeTestAssert.Equal(
                0,
                await probe.UnitOfWork.SaveChangesAsync(
                    cancellationToken),
                "Repeated commitment persists no additional entries.");

            SmokeTestAssert.Equal(
                invocationCount,
                probe.ReceivedEvents.Count,
                "Previously consumed events are not redispatched.");
        }

        // Verify both aggregates through a fresh persistence context.
        await using var verificationScope =
            scopeFactory.CreateAsyncScope();

        var verificationProbe = verificationScope.ServiceProvider
            .GetRequiredService<DomainEventProbe>();

        var originalOrder =
            await verificationProbe.Repository.GetByIdAsync(
                originalId,
                cancellationToken)
            ?? throw new InvalidOperationException(
                "The original committed order was not found.");

        var followUpOrder =
            await verificationProbe.Repository.GetByIdAsync(
                followUpId,
                cancellationToken)
            ?? throw new InvalidOperationException(
                "The handler-created order was not found.");

        SmokeTestAssert.Equal(
            OrderStatus.Submitted,
            originalOrder.Status,
            "Handler-driven lifecycle transition persisted.");

        SmokeTestAssert.Equal(
            1,
            originalOrder.Items.Count,
            "Handler-staged dependent entity persisted.");

        SmokeTestAssert.Equal(
            2,
            originalOrder.Items.Single().Quantity,
            "Handler-staged item quantity persisted.");

        SmokeTestAssert.Require(
            originalOrder.TotalAmount.Equals(
                new Money(ExpectedTotal, Currency)),
            "Handler-staged monetary total persisted exactly.");

        SmokeTestAssert.Equal(
            OrderStatus.Pending,
            followUpOrder.Status,
            "Handler-created aggregate persisted.");

        SmokeTestAssert.Equal(
            0,
            followUpOrder.Items.Count,
            "Follow-up aggregate contains no unexpected items.");

        SmokeTestAssert.Require(
            originalOrder.DomainEvents.Count == 0 &&
            followUpOrder.DomainEvents.Count == 0,
            "Materialized aggregates contain no pending events.");

        verificationProbe.Repository.Remove(originalOrder);
        verificationProbe.Repository.Remove(followUpOrder);

        SmokeTestAssert.Require(
            await verificationProbe.UnitOfWork.SaveChangesAsync(
                cancellationToken) > 0,
            "Successfully committed scenario data removed.");
    }

    private async Task VerifyHandlerFailureAsync(
        CancellationToken cancellationToken)
    {
        Console.WriteLine();
        Console.WriteLine("Scenario 3: Handler failure");

        await using var scope =
            scopeFactory.CreateAsyncScope();

        var probe = GetEnabledProbe(
            scope.ServiceProvider,
            cancellationToken);

        var order = await StageOrderAsync(
            probe,
            cancellationToken);

        var expectedException = new InvalidOperationException(
            "Intentional diagnostic handler failure.");

        probe.OnCreated = (handlerProbe, _, _) =>
        {
            AddItem(handlerProbe, order);

            return Task.FromException(expectedException);
        };

        var actualException =
            await SmokeTestAssert.ThrowsAsync<InvalidOperationException>(
                () => probe.UnitOfWork.SaveChangesAsync(
                    cancellationToken),
                "Handler failure aborts persistence.");

        SmokeTestAssert.Require(
            ReferenceEquals(expectedException, actualException),
            "Original handler exception instance preserved.");

        AssertTrace(
            probe,
            "Handler failure prevents subsequent handler execution.",
            "created:first:start");

        await VerifyFailedContextAsync(
            probe,
            cancellationToken);
    }

    private async Task VerifyRecursiveCommitAsync(
        CancellationToken cancellationToken)
    {
        Console.WriteLine();
        Console.WriteLine("Scenario 4: Recursive commitment");

        await using var scope =
            scopeFactory.CreateAsyncScope();

        var probe = GetEnabledProbe(
            scope.ServiceProvider,
            cancellationToken);

        var order = await StageOrderAsync(
            probe,
            cancellationToken);

        probe.OnCreated = async (handlerProbe, _, token) =>
        {
            AddItem(handlerProbe, order);

            // Intentionally violate the Unit of Work policy.
            await handlerProbe.UnitOfWork.SaveChangesAsync(token);
        };

        var exception =
            await SmokeTestAssert.ThrowsAsync<InvalidOperationException>(
                () => probe.UnitOfWork.SaveChangesAsync(
                    cancellationToken),
                "Recursive persistence commitment rejected.");

        SmokeTestAssert.Require(
            exception.Message.Contains(
                "Recursive persistence commitment",
                StringComparison.Ordinal),
            "Failure originates from the recursive commitment guard.");

        AssertTrace(
            probe,
            "Recursive commitment stops event processing.",
            "created:first:start");

        await VerifyFailedContextAsync(
            probe,
            cancellationToken);
    }

    private async Task VerifyCyclicEventsAsync(
        CancellationToken cancellationToken)
    {
        Console.WriteLine();
        Console.WriteLine("Scenario 5: Cyclic event generation");

        await using var scope =
            scopeFactory.CreateAsyncScope();

        var probe = GetEnabledProbe(
            scope.ServiceProvider,
            cancellationToken);

        await StageOrderAsync(
            probe,
            cancellationToken);

        probe.OnCreated = async (handlerProbe, _, token) =>
        {
            // Every creation event stages another new aggregate,
            // which raises another creation event.
            await StageOrderAsync(
                handlerProbe,
                token);
        };

        var exception =
            await SmokeTestAssert.ThrowsAsync<InvalidOperationException>(
                () => probe.UnitOfWork.SaveChangesAsync(
                    cancellationToken),
                "Cyclic event processing rejected.");

        SmokeTestAssert.Require(
            exception.Message.Contains(
                "maximum number of domain event dispatch batches",
                StringComparison.Ordinal),
            "Failure originates from the dispatch batch limit.");

        SmokeTestAssert.Equal(
            ExpectedMaximumBatches,
            probe.Trace.Count(
                entry => entry == "created:first:start"),
            "Configured maximum event batch count enforced.");

        SmokeTestAssert.Equal(
            ExpectedMaximumBatches,
            probe.Trace.Count(
                entry => entry == "created:second:end"),
            "All permitted batches completed sequentially.");

        SmokeTestAssert.Equal(
            ExpectedMaximumBatches * 2,
            probe.ReceivedEvents.Count,
            "Exactly two handler invocations per permitted batch.");

        SmokeTestAssert.Equal(
            ExpectedMaximumBatches + 1,
            probe.Context.ChangeTracker
                .Entries<Order>()
                .Count(),
            "Additional aggregate staged but not dispatched.");

        SmokeTestAssert.Equal(
            1,
            probe.Context.ChangeTracker
                .Entries<IHasDomainEvents>()
                .Count(entry =>
                    entry.Entity.DomainEvents.Count > 0),
            "Undispatched event remains pending at the batch limit.");

        await VerifyFailedContextAsync(
            probe,
            cancellationToken);
    }

    private async Task VerifyCancellationDuringDispatchAsync(
        CancellationToken cancellationToken)
    {
        Console.WriteLine();
        Console.WriteLine("Scenario 6: Cancellation during dispatch");

        using var linkedSource =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

        await using var scope =
            scopeFactory.CreateAsyncScope();

        var probe = GetEnabledProbe(
            scope.ServiceProvider,
            linkedSource.Token);

        var order = await StageOrderAsync(
            probe,
            linkedSource.Token);

        probe.OnCreated = (handlerProbe, _, _) =>
        {
            AddItem(handlerProbe, order);

            linkedSource.Cancel();

            return Task.CompletedTask;
        };

        var exception =
            await SmokeTestAssert.ThrowsAsync<OperationCanceledException>(
                () => probe.UnitOfWork.SaveChangesAsync(
                    linkedSource.Token),
                "Cancellation during dispatch aborts persistence.");

        SmokeTestAssert.Equal(
            linkedSource.Token,
            exception.CancellationToken,
            "Original cancellation token preserved.");

        AssertTrace(
            probe,
            "Cancellation prevents the second handler from executing.",
            "created:first:start",
            "created:first:end");

        // Use the original, non-cancelled token to verify that
        // the failed context cannot be reused.
        await VerifyFailedContextAsync(
            probe,
            cancellationToken);
    }

    private async Task VerifyDatabaseRollbackAsync(
        CancellationToken cancellationToken)
    {
        Console.WriteLine();
        Console.WriteLine("Scenario 7: SQL Server transaction rollback");

        await using var scope =
            scopeFactory.CreateAsyncScope();

        var probe = GetEnabledProbe(
            scope.ServiceProvider,
            cancellationToken);

        var order = await StageOrderAsync(
            probe,
            cancellationToken);

        probe.OnCreated = (handlerProbe, _, _) =>
        {
            var item = AddItem(
                handlerProbe,
                order);

            handlerProbe.Context.ChangeTracker.DetectChanges();

            var entry = handlerProbe.Context.Entry(item);

            SmokeTestAssert.Equal(
                EntityState.Added,
                entry.State,
                "Handler-staged dependent registered for insertion.");

            // Diagnostic-only fault injection.
            // Deliberately bypass the Domain quantity invariant
            // to provoke an actual SQL Server CHECK violation.
            entry.Property(entity => entity.Quantity)
                .CurrentValue = 0;

            return Task.CompletedTask;
        };

        var exception =
            await SmokeTestAssert.ThrowsAsync<PersistenceException>(
                () => probe.UnitOfWork.SaveChangesAsync(
                    cancellationToken),
                "Database constraint violation translated.");

        SmokeTestAssert.Require(
            exception.InnerException is DbUpdateException
            {
                InnerException: SqlException sqlException
            } &&
            sqlException.Errors.Cast<SqlError>().Any(error =>
                error.Number == 547 &&
                error.Message.Contains(
                    "CK_OrderItems_Quantity",
                    StringComparison.OrdinalIgnoreCase)),
            "Failure originates from the expected SQL Server constraint.");

        AssertTrace(
            probe,
            "Both handlers completed before the database failure.",
            "created:first:start",
            "created:first:end",
            "created:second:start",
            "created:second:end");

        await VerifyFailedContextAsync(
            probe,
            cancellationToken);

        // RunAsync verifies both physical tables through a fresh
        // context after this failed persistence scope is disposed.
    }

    private static DomainEventProbe GetEnabledProbe(
        IServiceProvider provider,
        CancellationToken cancellationToken)
    {
        var probe = provider
            .GetRequiredService<DomainEventProbe>();

        probe.Enable(cancellationToken);

        return probe;
    }

    private static async Task<Order> StageOrderAsync(
        DomainEventProbe probe,
        CancellationToken cancellationToken)
    {
        var order = Order.Create(
            new OrderId(probe.GuidGenerator.NewGuid()),
            TestCustomerId,
            Currency,
            probe.Clock.UtcNow);

        await probe.Repository.AddAsync(
            order,
            cancellationToken);

        return order;
    }

    private static OrderItem AddItem(
        DomainEventProbe probe,
        Order order)
    {
        var itemId = new OrderItemId(
            probe.GuidGenerator.NewGuid());

        order.AddItem(
            itemId,
            TestProductId,
            2,
            new Money(UnitPrice, Currency),
            probe.Clock.UtcNow);

        return order.Items.Single(
            item => item.Id == itemId);
    }

    private static async Task VerifyFailedContextAsync(
        DomainEventProbe probe,
        CancellationToken cancellationToken)
    {
        var invocationCount = probe.ReceivedEvents.Count;

        var exception =
            await SmokeTestAssert.ThrowsAsync<InvalidOperationException>(
                () => probe.UnitOfWork.SaveChangesAsync(
                    cancellationToken),
                "Failed persistence context cannot be reused.");

        SmokeTestAssert.Require(
            exception.Message.Contains(
                "previous persistence commitment failed",
                StringComparison.Ordinal),
            "Failure originates from the context invalidation guard.");

        SmokeTestAssert.Equal(
            invocationCount,
            probe.ReceivedEvents.Count,
            "Rejected commitment does not redispatch events.");
    }

    private async Task VerifyEmptyDatabaseAsync(
        CancellationToken cancellationToken)
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var context = scope.ServiceProvider
            .GetRequiredService<OrderManagementDbContext>();

        SmokeTestAssert.Require(
            !await context.Orders.AnyAsync(
                cancellationToken),
            "No unexpected Orders rows persisted.");

        SmokeTestAssert.Require(
            !await context.Set<OrderItem>().AnyAsync(
                cancellationToken),
            "No unexpected OrderItems rows persisted.");
    }

    private static void AssertTrace(
        DomainEventProbe probe,
        string description,
        params string[] expected)
    {
        SmokeTestAssert.Require(
            probe.Trace.SequenceEqual(expected),
            $"{description} Actual: {string.Join(", ", probe.Trace)}");
    }

    private sealed record UnobservedDomainEvent(
        DateTimeOffset OccurredAtUtc) : IDomainEvent;
}
