using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Application.Common.Exceptions;
using OrderManagement.Domain.Orders;
using OrderManagement.Domain.Orders.Entities;
using OrderManagement.Domain.Orders.ValueObjects;
using OrderManagement.Infrastructure.Persistence.Converters;
using System.Data.Common;

namespace OrderManagement.Infrastructure.Persistence;

public sealed class OrderManagementDbContext(
    DbContextOptions<OrderManagementDbContext> options)
        : DbContext(options), IUnitOfWork
{
    public DbSet<Order> Orders
        => Set<Order>();

    protected override void ConfigureConventions(
        ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<OrderId>()
            .HaveConversion<OrderIdConverter>();

        configurationBuilder.Properties<OrderItemId>()
            .HaveConversion<OrderItemIdConverter>();

        configurationBuilder.Properties<CustomerId>()
            .HaveConversion<CustomerIdConverter>();

        configurationBuilder.Properties<ProductId>()
            .HaveConversion<ProductIdConverter>();
    }

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(OrderManagementDbContext).Assembly);
    }

    public override int SaveChanges(
        bool acceptAllChangesOnSuccess)
    {
        PreparePersistenceCommit();

        try
        {
            return base.SaveChanges(
                acceptAllChangesOnSuccess);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw CreateConcurrencyConflictException(exception);
        }
        catch (DbUpdateException exception)
        {
            throw CreatePersistenceException(exception);
        }
        catch (DbException exception)
        {
            throw CreatePersistenceException(exception);
        }
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        PreparePersistenceCommit();

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return await base.SaveChangesAsync(
                acceptAllChangesOnSuccess,
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw CreateConcurrencyConflictException(exception);
        }
        catch (DbUpdateException exception)
        {
            throw CreatePersistenceException(exception);
        }
        catch (DbException exception)
        {
            throw CreatePersistenceException(exception);
        }
    }

    private void PreparePersistenceCommit()
    {
        ChangeTracker.DetectChanges();

        ChangeTracker.CascadeChanges();

        EnsureAggregateConcurrency();
    }

    private void EnsureAggregateConcurrency()
    {
        var orderEntries = ChangeTracker
            .Entries<Order>()
            .ToDictionary(entry => entry.Entity.Id);

        var changedItemEntries = ChangeTracker
            .Entries<OrderItem>()
            .Where(entry => entry.State is
                EntityState.Added or
                EntityState.Modified or
                EntityState.Deleted)
            .ToArray();

        foreach (var itemEntry in changedItemEntries)
        {
            var orderId = GetParentOrderId(itemEntry);

            if (!orderEntries.TryGetValue(
                    orderId,
                    out var orderEntry))
            {
                throw new InvalidOperationException(
                    "Order item changes require the parent order " +
                    "to be tracked by the current persistence context.");
            }

            if (orderEntry.State == EntityState.Added)
            {
                if (itemEntry.State != EntityState.Added)
                {
                    throw new InvalidOperationException(
                        "A new order can contain only new order items.");
                }

                continue;
            }

            if (orderEntry.State == EntityState.Deleted)
            {
                if (itemEntry.State != EntityState.Deleted)
                {
                    throw new InvalidOperationException(
                        "An order scheduled for deletion cannot " +
                        "contain pending item insertions or updates.");
                }

                continue;
            }

            // Ensure every existing aggregate with modified
            // dependents performs a version-checked root update.
            orderEntry.Property(order => order.UpdatedAtUtc)
                .IsModified = true;
        }

        foreach (var orderEntry in orderEntries.Values)
        {
            if (orderEntry.State is
                EntityState.Modified or EntityState.Deleted)
            {
                EnsureValidTrackedAggregate(orderEntry);
            }
        }
    }

    private static OrderId GetParentOrderId(
        EntityEntry<OrderItem> itemEntry)
    {
        var foreignKey = itemEntry.Property<OrderId>("OrderId");

        if (itemEntry.State == EntityState.Modified &&
            foreignKey.CurrentValue != foreignKey.OriginalValue)
        {
            throw new InvalidOperationException(
                "An existing order item cannot be transferred " +
                "to another order.");
        }

        var orderId = itemEntry.State == EntityState.Deleted
            ? foreignKey.OriginalValue
            : foreignKey.CurrentValue;

        if (orderId == default)
        {
            throw new InvalidOperationException(
                "The order item must belong to a valid order.");
        }

        return orderId;
    }

    private static void EnsureValidTrackedAggregate(
        EntityEntry<Order> orderEntry)
    {
        if (!orderEntry.Collection(order => order.Items).IsLoaded)
        {
            throw new InvalidOperationException(
                "The complete order aggregate must be loaded " +
                "before committing modifications.");
        }

        if (orderEntry.Property<byte[]>("RowVersion").OriginalValue
            is not { Length: 8 })
        {
            throw new InvalidOperationException(
                "The order must have a valid original concurrency token.");
        }
    }

    private static ConcurrencyConflictException
        CreateConcurrencyConflictException(
            DbUpdateConcurrencyException exception)
    {
        return new ConcurrencyConflictException(
            "The persistence operation encountered a concurrency conflict.",
            exception);
    }

    private static PersistenceException CreatePersistenceException(
        Exception exception)
    {
        return new PersistenceException(
            "An error occurred while committing persistence changes.",
            exception);
    }
}
