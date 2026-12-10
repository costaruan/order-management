using Microsoft.EntityFrameworkCore;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Domain.Orders;

namespace OrderManagement.Infrastructure.Persistence;

public sealed class OrderManagementDbContext(
    DbContextOptions<OrderManagementDbContext> options)
        : DbContext(options), IUnitOfWork
{
    public DbSet<Order> Orders
        => Set<Order>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(OrderManagementDbContext).Assembly);
    }
}
