using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Application.Common.Abstractions.Services;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Infrastructure.Messaging;
using OrderManagement.Infrastructure.Persistence;
using OrderManagement.Infrastructure.Persistence.Repositories;
using OrderManagement.Infrastructure.Services;

namespace OrderManagement.Infrastructure;

public static class DependencyInjection
{
    private const string ConnectionStringName = "OrderManagement";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = GetRequiredConnectionString(
            configuration);

        AddPersistence(services, connectionString);
        AddMessaging(services);
        AddServices(services);

        return services;
    }

    private static void AddPersistence(
        IServiceCollection services,
        string connectionString)
    {
        services.AddDbContext<OrderManagementDbContext>(
            options => options.UseSqlServer(connectionString),
            contextLifetime: ServiceLifetime.Scoped,
            optionsLifetime: ServiceLifetime.Scoped);

        services.AddScoped<IUnitOfWork>(serviceProvider =>
            serviceProvider.GetRequiredService<
                OrderManagementDbContext>());

        services.AddScoped<IOrderRepository, OrderRepository>();
    }

    private static void AddMessaging(
        IServiceCollection services)
    {
        services.AddScoped<
            IDomainEventDispatcher,
            DomainEventDispatcher>();
    }

    private static void AddServices(
        IServiceCollection services)
    {
        services.TryAddSingleton<TimeProvider>(
            TimeProvider.System);

        services.AddSingleton<
            IDateTimeProvider,
            DateTimeProvider>();

        services.AddSingleton<
            IGuidGenerator,
            GuidGenerator>();
    }

    private static string GetRequiredConnectionString(
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(
            ConnectionStringName);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"The connection string '{ConnectionStringName}' " +
                "must be configured.");
        }

        SqlConnectionStringBuilder builder;

        try
        {
            builder = new SqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException(
                $"The connection string '{ConnectionStringName}' " +
                "is not a valid SQL Server connection string.");
        }

        if (string.IsNullOrWhiteSpace(builder.DataSource) ||
            string.IsNullOrWhiteSpace(builder.InitialCatalog))
        {
            throw new InvalidOperationException(
                $"The connection string '{ConnectionStringName}' " +
                "must specify a server and database.");
        }

        return builder.ConnectionString;
    }
}
