
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderManagement.Application.Common.Exceptions;
using OrderManagement.Domain.Orders;
using OrderManagement.Domain.Orders.Entities;
using OrderManagement.Domain.Orders.Enums;
using OrderManagement.Domain.Orders.Events;
using OrderManagement.Domain.Orders.ValueObjects;
using OrderManagement.PersistenceSmokeTests.Common;
using OrderManagement.PersistenceSmokeTests.Fixtures;
using OrderManagement.PersistenceSmokeTests.Messaging;

namespace OrderManagement.PersistenceSmokeTests.Scenarios;

internal sealed class OptimisticConcurrencySmokeTests(
    IServiceScopeFactory scopeFactory,
    DeterministicTimeProvider clock)
{
    private static readonly CustomerId TestCustomerId = new(
        Guid.Parse("50000000-0000-4000-8000-000000000001"));

    private static readonly ProductId ProductA = new(
        Guid.Parse("60000000-0000-4000-8000-000000000001"));

    private static readonly ProductId ProductB = new(
        Guid.Parse("60000000-0000-4000-8000-000000000002"));

    private static readonly ProductId ProductC = new(
        Guid.Parse("60000000-0000-4000-8000-000000000003"));

    private static readonly ProductId ProductD = new(
        Guid.Parse("60000000-0000-4000-8000-000000000004"));

    private const string Currency = "BRL";

    private const decimal UnitPrice = 10.1234m;

    public async Task RunAsync(
        CancellationToken cancellationToken = default)
    {
        Console.WriteLine();
        Console.WriteLine("Optimistic concurrency smoke tests");

        await VerifyEmptyDatabaseAsync(cancellationToken);

        await VerifyConflictAsync(
            "Concurrent aggregate root modifications",
            static (_, order, seed) =>
                order.Submit(seed.Timestamp),
            static (_, order, seed) =>
                order.Cancel(seed.Timestamp),
            new ExpectedState(OrderStatus.Submitted, 1, 2),
            cancellationToken,
            childOnlyWinner: false);

        await VerifyConflictAsync(
            "Concurrent dependent insertions",
            static (_, order, seed) =>
                order.AddItem(
                    seed.WinnerItemId,
                    ProductC,
                    3,
                    new Money(UnitPrice, Currency),
                    seed.Timestamp),
            static (_, order, seed) =>
                order.AddItem(
                    seed.LoserItemId,
                    ProductD,
                    4,
                    new Money(UnitPrice, Currency),
                    seed.Timestamp),
            new ExpectedState(
                OrderStatus.Pending,
                1,
                2,
                WinnerItemInserted: true),
            cancellationToken);

        await VerifyConflictAsync(
            "Concurrent dependent quantity modifications",
            static (_, order, seed) =>
                order.ChangeItemQuantity(
                    seed.FirstItemId,
                    3,
                    seed.Timestamp),
            static (_, order, seed) =>
                order.ChangeItemQuantity(
                    seed.SecondItemId,
                    5,
                    seed.Timestamp),
            new ExpectedState(OrderStatus.Pending, 3, 2),
            cancellationToken);

        await VerifyConflictAsync(
            "Concurrent dependent removals",
            static (_, order, seed) =>
                order.RemoveItem(
                    seed.FirstItemId,
                    seed.Timestamp),
            static (_, order, seed) =>
                order.RemoveItem(
                    seed.SecondItemId,
                    seed.Timestamp),
            new ExpectedState(OrderStatus.Pending, null, 2),
            cancellationToken);

        await VerifyConflictAsync(
            "Stale aggregate deletion",
            static (_, order, seed) =>
                order.ChangeItemQuantity(
                    seed.FirstItemId,
                    4,
                    seed.Timestamp),
            static (probe, order, _) =>
                probe.Repository.Remove(order),
            new ExpectedState(OrderStatus.Pending, 4, 2),
            cancellationToken);

        await VerifyConflictAsync(
            "Mixed-operation atomic rollback and recovery",
            static (_, order, seed) =>
                order.ChangeItemQuantity(
                    seed.FirstItemId,
                    3,
                    seed.Timestamp),
            static (_, order, seed) =>
            {
                order.ChangeItemQuantity(
                    seed.SecondItemId,
                    5,
                    seed.Timestamp);

                order.AddItem(
                    seed.LoserItemId,
                    ProductD,
                    4,
                    new Money(UnitPrice, Currency),
                    seed.Timestamp);
            },
            new ExpectedState(OrderStatus.Pending, 3, 2),
            cancellationToken,
            stageAdditionalAggregate: true,
            verifyRecovery: true);

        await VerifyUpdateAfterDeletionAsync(
            cancellationToken);

        await VerifyPreCancelledCommitAsync(
            cancellationToken);

        await VerifyEmptyDatabaseAsync(
            cancellationToken);

        Console.WriteLine();
        Console.WriteLine(
            "Optimistic concurrency smoke tests completed.");
    }

    private async Task VerifyConflictAsync(
        string description,
        Action<DomainEventProbe, Order, SeedState> winningMutation,
        Action<DomainEventProbe, Order, SeedState> staleMutation,
        ExpectedState expected,
        CancellationToken cancellationToken,
        bool childOnlyWinner = true,
        bool stageAdditionalAggregate = false,
        bool verifyRecovery = false)
    {
        Console.WriteLine();
        Console.WriteLine($"Scenario: {description}");

        await VerifyEmptyDatabaseAsync(cancellationToken);

        var seed = await SeedOrderAsync(
            cancellationToken);

        byte[] winningVersion;

        await using (var winningScope =
            scopeFactory.CreateAsyncScope())
        await using (var staleScope =
            scopeFactory.CreateAsyncScope())
        {
            var winningProbe = GetProbe(
                winningScope.ServiceProvider);

            var staleProbe = GetProbe(
                staleScope.ServiceProvider);

            SmokeTestAssert.Require(
                !ReferenceEquals(
                    winningProbe.Context,
                    staleProbe.Context),
                "Competing operations use independent contexts.");

            var winningOrder = await LoadOrderAsync(
                winningProbe,
                seed.OrderId,
                cancellationToken);

            var staleOrder = await LoadOrderAsync(
                staleProbe,
                seed.OrderId,
                cancellationToken);

            SmokeTestAssert.Require(
                !ReferenceEquals(winningOrder, staleOrder),
                "Competing operations use independent aggregates.");

            AssertVersion(
                seed.Version,
                ReadVersion(winningProbe, winningOrder),
                "Winning context loaded the original rowversion.");

            AssertVersion(
                seed.Version,
                ReadVersion(staleProbe, staleOrder),
                "Stale context loaded the same original rowversion.");

            winningMutation(
                winningProbe,
                winningOrder,
                seed);

            if (childOnlyWinner)
            {
                // Intentionally omit repository.Update().
                winningProbe.Context.ChangeTracker.DetectChanges();

                SmokeTestAssert.Require(
                    winningOrder.UpdatedAtUtc.EqualsExact(
                        seed.Timestamp),
                    "Child mutation preserves the original timestamp.");

                SmokeTestAssert.Require(
                    !winningProbe.Context.Entry(winningOrder)
                        .Property(order => order.UpdatedAtUtc)
                        .IsModified,
                    "Timestamp is not modified before Unit of Work enforcement.");
            }
            else
            {
                winningProbe.Repository.Update(winningOrder);
            }

            SmokeTestAssert.Require(
                await winningProbe.UnitOfWork.SaveChangesAsync(
                    cancellationToken) > 0,
                "Winning operation committed.");

            winningVersion = ReadVersion(
                winningProbe,
                winningOrder);

            SmokeTestAssert.Require(
                !seed.Version.SequenceEqual(winningVersion),
                "SQL Server generated a new root rowversion.");

            AssertVersion(
                winningVersion,
                ReadVersion(
                    winningProbe,
                    winningOrder,
                    original: false),
                "Current and accepted original rowversions agree.");

            AssertVersion(
                seed.Version,
                ReadVersion(staleProbe, staleOrder),
                "Winning commitment does not replace the stale original token.");

            staleMutation(
                staleProbe,
                staleOrder,
                seed);

            if (!childOnlyWinner)
            {
                staleProbe.Repository.Update(staleOrder);
            }

            if (stageAdditionalAggregate)
            {
                var additionalOrder = CreateOrder(staleProbe);

                additionalOrder.AddItem(
                    new OrderItemId(
                        staleProbe.GuidGenerator.NewGuid()),
                    ProductD,
                    2,
                    new Money(UnitPrice, Currency),
                    staleProbe.Clock.UtcNow);

                await staleProbe.Repository.AddAsync(
                    additionalOrder,
                    cancellationToken);

                SmokeTestAssert.Equal(
                    EntityState.Added,
                    staleProbe.Context.Entry(additionalOrder).State,
                    "Independent aggregate staged in the conflicting Unit of Work.");
            }

            AssertVersion(
                seed.Version,
                ReadVersion(staleProbe, staleOrder),
                "Original stale concurrency token preserved before commitment.");

            await AssertConcurrencyConflictAsync(
                staleProbe,
                staleOrder,
                cancellationToken);

            await AssertFailedContextAsync(
                staleProbe,
                cancellationToken);
        }

        // Both competing scopes have been disposed.
        await VerifyPersistedStateAsync(
            seed,
            expected,
            winningVersion,
            seed.Timestamp,
            cancellationToken);

        if (verifyRecovery)
        {
            await VerifyRecoveryAsync(
                seed,
                expected,
                winningVersion,
                cancellationToken);
        }

        await RemoveOrderAsync(
            seed.OrderId,
            cancellationToken);

        await VerifyEmptyDatabaseAsync(
            cancellationToken);
    }

    private async Task<SeedState> SeedOrderAsync(
        CancellationToken cancellationToken)
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var probe = GetProbe(scope.ServiceProvider);

        clock.Advance(TimeSpan.FromSeconds(1));

        var timestamp = clock.GetUtcNow();

        var order = CreateOrder(probe);

        var firstItemId = new OrderItemId(
            probe.GuidGenerator.NewGuid());

        var secondItemId = new OrderItemId(
            probe.GuidGenerator.NewGuid());

        var winnerItemId = new OrderItemId(
            probe.GuidGenerator.NewGuid());

        var loserItemId = new OrderItemId(
            probe.GuidGenerator.NewGuid());

        order.AddItem(
            firstItemId,
            ProductA,
            1,
            new Money(UnitPrice, Currency),
            timestamp);

        order.AddItem(
            secondItemId,
            ProductB,
            2,
            new Money(UnitPrice, Currency),
            timestamp);

        await probe.Repository.AddAsync(
            order,
            cancellationToken);

        SmokeTestAssert.Require(
            await probe.UnitOfWork.SaveChangesAsync(
                cancellationToken) > 0,
            "Initial aggregate and dependents committed.");

        var rowVersion = ReadVersion(probe, order);

        SmokeTestAssert.Require(
            rowVersion.Any(value => value != 0),
            "Initial database-generated rowversion is non-zero.");

        AssertVersion(
            rowVersion,
            ReadVersion(probe, order, original: false),
            "Initial rowversion accepted by the context.");

        return new SeedState(
            order.Id,
            firstItemId,
            secondItemId,
            winnerItemId,
            loserItemId,
            timestamp,
            rowVersion);
    }

    private async Task VerifyPersistedStateAsync(
        SeedState seed,
        ExpectedState expected,
        byte[] expectedVersion,
        DateTimeOffset expectedUpdatedAt,
        CancellationToken cancellationToken)
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var probe = GetProbe(scope.ServiceProvider);

        var order = await LoadOrderAsync(
            probe,
            seed.OrderId,
            cancellationToken);

        AssertVersion(
            expectedVersion,
            ReadVersion(probe, order),
            "Fresh context observes only the committed winning rowversion.");

        SmokeTestAssert.Equal(
            expected.Status,
            order.Status,
            "Winning lifecycle status preserved.");

        SmokeTestAssert.Equal(
            TestCustomerId,
            order.CustomerId,
            "Customer identifier preserved.");

        SmokeTestAssert.Equal(
            Currency,
            order.Currency,
            "Aggregate currency preserved.");

        SmokeTestAssert.Require(
            order.CreatedAtUtc.EqualsExact(seed.Timestamp),
            "Original creation timestamp preserved.");

        SmokeTestAssert.Require(
            order.UpdatedAtUtc.EqualsExact(expectedUpdatedAt),
            "Expected update timestamp preserved.");

        var expectedItems = new List<ExpectedItem>();

        if (expected.FirstQuantity is int firstQuantity)
        {
            expectedItems.Add(new ExpectedItem(
                seed.FirstItemId,
                ProductA,
                firstQuantity));
        }

        if (expected.SecondQuantity is int secondQuantity)
        {
            expectedItems.Add(new ExpectedItem(
                seed.SecondItemId,
                ProductB,
                secondQuantity));
        }

        if (expected.WinnerItemInserted)
        {
            expectedItems.Add(new ExpectedItem(
                seed.WinnerItemId,
                ProductC,
                3));
        }

        SmokeTestAssert.Equal(
            expectedItems.Count,
            order.Items.Count,
            "Only the expected dependent entities remain.");

        foreach (var expectedItem in expectedItems)
        {
            var actualItem = order.Items.Single(
                item => item.Id == expectedItem.Id);

            SmokeTestAssert.Equal(
                expectedItem.ProductId,
                actualItem.ProductId,
                "Persisted product identifier.");

            SmokeTestAssert.Equal(
                expectedItem.Quantity,
                actualItem.Quantity,
                "Winning item quantity preserved.");

            SmokeTestAssert.Require(
                actualItem.UnitPrice.Equals(
                    new Money(UnitPrice, Currency)),
                "Persisted monetary value preserved.");

            SmokeTestAssert.Equal(
                seed.OrderId,
                probe.Context.Entry(actualItem)
                    .Property<OrderId>("OrderId")
                    .CurrentValue,
                "Dependent remains associated with the correct aggregate.");
        }

        var expectedTotal = expectedItems.Sum(
            item => item.Quantity * UnitPrice);

        SmokeTestAssert.Require(
            order.TotalAmount.Equals(
                new Money(expectedTotal, Currency)),
            "Exact aggregate total reflects only committed changes.");

        var rejectedItemId = seed.LoserItemId;

        SmokeTestAssert.Require(
            !await probe.Context.Set<OrderItem>().AnyAsync(
                item => item.Id == rejectedItemId,
                cancellationToken),
            "Rejected dependent insertion was not persisted.");

        SmokeTestAssert.Equal(
            1,
            await probe.Context.Orders.CountAsync(
                cancellationToken),
            "No additional aggregate escaped the failed commitment.");

        SmokeTestAssert.Equal(
            expectedItems.Count,
            await probe.Context.Set<OrderItem>().CountAsync(
                cancellationToken),
            "Physical dependent row count matches the winning state.");

        SmokeTestAssert.Equal(
            0,
            order.DomainEvents.Count,
            "Materialized aggregate has no pending Domain events.");
    }

    private async Task VerifyRecoveryAsync(
        SeedState seed,
        ExpectedState expected,
        byte[] previousVersion,
        CancellationToken cancellationToken)
    {
        Console.WriteLine();
        Console.WriteLine("Recovery using a fresh persistence context");

        byte[] recoveredVersion;
        DateTimeOffset recoveredAt;

        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var probe = GetProbe(scope.ServiceProvider);

            var order = await LoadOrderAsync(
                probe,
                seed.OrderId,
                cancellationToken);

            AssertVersion(
                previousVersion,
                ReadVersion(probe, order),
                "Fresh context uses the latest committed concurrency token.");

            clock.Advance(TimeSpan.FromSeconds(1));

            recoveredAt = clock.GetUtcNow();

            // Deliberate new business operation, not an automatic retry.
            order.ChangeItemQuantity(
                seed.SecondItemId,
                7,
                recoveredAt);

            // Update() is intentionally omitted.
            SmokeTestAssert.Require(
                await probe.UnitOfWork.SaveChangesAsync(
                    cancellationToken) > 0,
                "New operation commits using the fresh context.");

            recoveredVersion = ReadVersion(probe, order);

            SmokeTestAssert.Require(
                !previousVersion.SequenceEqual(recoveredVersion),
                "Successful recovery advances the root rowversion.");
        }

        await VerifyPersistedStateAsync(
            seed,
            expected with { SecondQuantity = 7 },
            recoveredVersion,
            recoveredAt,
            cancellationToken);
    }

    private async Task VerifyUpdateAfterDeletionAsync(
        CancellationToken cancellationToken)
    {
        Console.WriteLine();
        Console.WriteLine(
            "Scenario: Stale update after aggregate deletion");

        var seed = await SeedOrderAsync(
            cancellationToken);

        await using (var deletingScope =
            scopeFactory.CreateAsyncScope())
        await using (var staleScope =
            scopeFactory.CreateAsyncScope())
        {
            var deletingProbe = GetProbe(
                deletingScope.ServiceProvider);

            var staleProbe = GetProbe(
                staleScope.ServiceProvider);

            var deletingOrder = await LoadOrderAsync(
                deletingProbe,
                seed.OrderId,
                cancellationToken);

            var staleOrder = await LoadOrderAsync(
                staleProbe,
                seed.OrderId,
                cancellationToken);

            AssertVersion(
                seed.Version,
                ReadVersion(staleProbe, staleOrder),
                "Original token captured before aggregate deletion.");

            deletingProbe.Repository.Remove(deletingOrder);

            SmokeTestAssert.Require(
                await deletingProbe.UnitOfWork.SaveChangesAsync(
                    cancellationToken) > 0,
                "Winning aggregate deletion committed.");

            staleOrder.Cancel(seed.Timestamp);

            staleProbe.Repository.Update(staleOrder);

            await AssertConcurrencyConflictAsync(
                staleProbe,
                staleOrder,
                cancellationToken);

            await AssertFailedContextAsync(
                staleProbe,
                cancellationToken);
        }

        await VerifyEmptyDatabaseAsync(
            cancellationToken);
    }

    private async Task VerifyPreCancelledCommitAsync(
        CancellationToken cancellationToken)
    {
        Console.WriteLine();
        Console.WriteLine(
            "Scenario: Cancellation before commitment begins");

        await VerifyEmptyDatabaseAsync(
            cancellationToken);

        OrderId orderId;

        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var probe = GetProbe(scope.ServiceProvider);

            probe.Enable(cancellationToken);

            clock.Advance(TimeSpan.FromSeconds(1));

            var order = CreateOrder(probe);

            orderId = order.Id;

            await probe.Repository.AddAsync(
                order,
                cancellationToken);

            var pendingEvent = order.DomainEvents.Single();

            SmokeTestAssert.Require(
                pendingEvent is OrderCreatedDomainEvent,
                "Creation event registered before commitment.");

            using var cancelledSource =
                new CancellationTokenSource();

            cancelledSource.Cancel();

            var exception =
                await SmokeTestAssert.ThrowsAsync<
                    OperationCanceledException>(
                    () => probe.UnitOfWork.SaveChangesAsync(
                        cancelledSource.Token),
                    "Pre-cancelled commitment rejected.");

            SmokeTestAssert.Equal(
                cancelledSource.Token,
                exception.CancellationToken,
                "Original cancellation token preserved.");

            SmokeTestAssert.Equal(
                0,
                probe.ReceivedEvents.Count,
                "No handlers invoked before cancellation.");

            SmokeTestAssert.Require(
                ReferenceEquals(
                    pendingEvent,
                    order.DomainEvents.Single()),
                "Pending event remains intact.");

            SmokeTestAssert.Equal(
                EntityState.Added,
                probe.Context.Entry(order).State,
                "Aggregate remains staged but uncommitted.");

            // Independent context proves that no write occurred.
            await VerifyEmptyDatabaseAsync(
                cancellationToken);

            // Cancellation occurred before the active commitment
            // lifecycle began, so this context is not invalidated.
            SmokeTestAssert.Require(
                await probe.UnitOfWork.SaveChangesAsync(
                    cancellationToken) > 0,
                "Explicit subsequent commitment succeeds.");

            SmokeTestAssert.Equal(
                2,
                probe.ReceivedEvents.Count,
                "Both creation handlers invoked exactly once.");

            SmokeTestAssert.Equal(
                0,
                order.DomainEvents.Count,
                "Events consumed after successful commitment.");

            _ = ReadVersion(probe, order);
        }

        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var probe = GetProbe(scope.ServiceProvider);

            var order = await LoadOrderAsync(
                probe,
                orderId,
                cancellationToken);

            SmokeTestAssert.Equal(
                OrderStatus.Pending,
                order.Status,
                "Explicitly committed aggregate persisted.");
        }

        await RemoveOrderAsync(
            orderId,
            cancellationToken);
    }

    private static async Task AssertConcurrencyConflictAsync(
        DomainEventProbe probe,
        Order staleOrder,
        CancellationToken cancellationToken)
    {
        var exception =
            await SmokeTestAssert.ThrowsAsync<
                ConcurrencyConflictException>(
                () => probe.UnitOfWork.SaveChangesAsync(
                    cancellationToken),
                "Stale aggregate commitment rejected.");

        var underlyingException =
            exception.InnerException as DbUpdateConcurrencyException;

        SmokeTestAssert.Require(
            underlyingException is not null,
            "Original EF Core concurrency exception preserved.");

        SmokeTestAssert.Require(
            underlyingException!.Entries.Any(entry =>
                ReferenceEquals(entry.Entity, staleOrder)),
            "Concurrency conflict identifies the stale aggregate root.");
    }

    private static async Task AssertFailedContextAsync(
        DomainEventProbe probe,
        CancellationToken cancellationToken)
    {
        var exception =
            await SmokeTestAssert.ThrowsAsync<
                InvalidOperationException>(
                () => probe.UnitOfWork.SaveChangesAsync(
                    cancellationToken),
                "Failed persistence context cannot be reused.");

        SmokeTestAssert.Require(
            exception.Message.Contains(
                "previous persistence commitment failed",
                StringComparison.Ordinal),
            "Failure originates from the context invalidation guard.");
    }

    private async Task RemoveOrderAsync(
        OrderId orderId,
        CancellationToken cancellationToken)
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var probe = GetProbe(scope.ServiceProvider);

        var order = await LoadOrderAsync(
            probe,
            orderId,
            cancellationToken);

        probe.Repository.Remove(order);

        SmokeTestAssert.Require(
            await probe.UnitOfWork.SaveChangesAsync(
                cancellationToken) > 0,
            "Scenario aggregate removed through the repository.");
    }

    private async Task VerifyEmptyDatabaseAsync(
        CancellationToken cancellationToken)
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var probe = GetProbe(scope.ServiceProvider);

        SmokeTestAssert.Require(
            !await probe.Context.Orders.AnyAsync(
                cancellationToken),
            "Orders table contains no unexpected rows.");

        SmokeTestAssert.Require(
            !await probe.Context.Set<OrderItem>().AnyAsync(
                cancellationToken),
            "OrderItems table contains no unexpected rows.");
    }

    private static DomainEventProbe GetProbe(
        IServiceProvider provider)
        => provider.GetRequiredService<DomainEventProbe>();

    private static Order CreateOrder(DomainEventProbe probe)
        => Order.Create(
            new OrderId(probe.GuidGenerator.NewGuid()),
            TestCustomerId,
            Currency,
            probe.Clock.UtcNow);

    private static async Task<Order> LoadOrderAsync(
        DomainEventProbe probe,
        OrderId orderId,
        CancellationToken cancellationToken)
    {
        var order = await probe.Repository.GetByIdAsync(
            orderId,
            cancellationToken)
            ?? throw new InvalidOperationException(
                $"Expected order '{orderId}' was not found.");

        SmokeTestAssert.Require(
            probe.Context.Entry(order)
                .Collection(entity => entity.Items)
                .IsLoaded,
            "Complete tracked aggregate loaded.");

        return order;
    }

    private static byte[] ReadVersion(
        DomainEventProbe probe,
        Order order,
        bool original = true)
    {
        var property = probe.Context.Entry(order)
            .Property<byte[]>("RowVersion");

        var version = original
            ? property.OriginalValue
            : property.CurrentValue;

        if (version is not { Length: 8 })
        {
            throw new InvalidOperationException(
                "Expected an eight-byte SQL Server rowversion.");
        }

        // Keep an independent snapshot of the concurrency token.
        return version.ToArray();
    }

    private static void AssertVersion(
        byte[] expected,
        byte[] actual,
        string description)
    {
        SmokeTestAssert.Require(
            expected.SequenceEqual(actual),
            $"{description} " +
            $"Expected: {Convert.ToHexString(expected)}. " +
            $"Actual: {Convert.ToHexString(actual)}.");
    }

    private sealed record SeedState(
        OrderId OrderId,
        OrderItemId FirstItemId,
        OrderItemId SecondItemId,
        OrderItemId WinnerItemId,
        OrderItemId LoserItemId,
        DateTimeOffset Timestamp,
        byte[] Version);

    private sealed record ExpectedState(
        OrderStatus Status,
        int? FirstQuantity,
        int? SecondQuantity,
        bool WinnerItemInserted = false);

    private sealed record ExpectedItem(
        OrderItemId Id,
        ProductId ProductId,
        int Quantity);
}
