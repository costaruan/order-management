using Microsoft.EntityFrameworkCore;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Domain.Orders;
using OrderManagement.Domain.Orders.ValueObjects;
using OrderManagement.Infrastructure.Persistence.Converters;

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
}
