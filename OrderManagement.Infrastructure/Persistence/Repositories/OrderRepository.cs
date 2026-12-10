using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using OrderManagement.Domain.Orders;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Domain.Orders.ValueObjects;

namespace OrderManagement.Infrastructure.Persistence.Repositories;

public sealed class OrderRepository(
    OrderManagementDbContext context) : IOrderRepository
{
    private readonly OrderManagementDbContext _context = context
        ?? throw new ArgumentNullException(nameof(context));

    public async Task<Order?> GetByIdAsync(
        OrderId id,
        CancellationToken cancellationToken = default)
    {
        if (id == default)
        {
            throw new ArgumentException(
                "Order identifier cannot be empty.",
                nameof(id));
        }

        return await GetAggregateQuery()
            .SingleOrDefaultAsync(
                order => order.Id == id,
                cancellationToken);
    }

    public async Task<IReadOnlyCollection<Order>> GetByCustomerIdAsync(
        CustomerId customerId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == default)
        {
            throw new ArgumentException(
                "Customer identifier cannot be empty.",
                nameof(customerId));
        }

        var orders = await GetAggregateQuery()
            .Where(order => order.CustomerId == customerId)
            .ToListAsync(cancellationToken);

        return orders.AsReadOnly();
    }

    public async Task<bool> ExistsAsync(
        OrderId id,
        CancellationToken cancellationToken = default)
    {
        if (id == default)
        {
            throw new ArgumentException(
                "Order identifier cannot be empty.",
                nameof(id));
        }

        return await _context.Orders
            .AnyAsync(
                order => order.Id == id,
                cancellationToken);
    }

    public async Task AddAsync(
        Order order,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(order);

        cancellationToken.ThrowIfCancellationRequested();

        await _context.Orders.AddAsync(
            order,
            cancellationToken);
    }

    public void Update(Order order)
    {
        var entry = GetTrackedAggregateEntry(order);

        // Force a version-checked root update, including
        // when only dependent entities have changed.
        entry.Property(entity => entity.UpdatedAtUtc)
            .IsModified = true;
    }

    public void Remove(Order order)
    {
        GetTrackedAggregateEntry(order);

        _context.Orders.Remove(order);
    }

    private IQueryable<Order> GetAggregateQuery()
        => _context.Orders
            .AsTracking()
            .Include(order => order.Items)
            .AsSingleQuery();

    private EntityEntry<Order> GetTrackedAggregateEntry(
        Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var entry = _context.Entry(order);

        if (entry.State is not (
            EntityState.Unchanged or EntityState.Modified))
        {
            throw new InvalidOperationException(
                "The order must be an existing aggregate tracked " +
                "by the current persistence context.");
        }

        if (!entry.Collection(entity => entity.Items).IsLoaded)
        {
            throw new InvalidOperationException(
                "The order item collection must be loaded " +
                "before modifying the aggregate.");
        }

        if (entry.Property<byte[]>("RowVersion").OriginalValue
            is not { Length: 8 })
        {
            throw new InvalidOperationException(
                "The order must have a valid original concurrency token.");
        }

        return entry;
    }
}
