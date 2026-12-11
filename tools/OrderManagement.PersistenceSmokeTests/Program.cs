using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderManagement.Application;
using OrderManagement.Application.Common.Abstractions.Messaging;
using OrderManagement.Application.Common.Abstractions.Persistence;
using OrderManagement.Application.Common.Abstractions.Services;
using OrderManagement.Domain.Orders.Entities;
using OrderManagement.Domain.Orders.Repositories;
using OrderManagement.Infrastructure;
using OrderManagement.Infrastructure.Persistence;
using OrderManagement.PersistenceSmokeTests.Common;
using OrderManagement.PersistenceSmokeTests.Fixtures;
using OrderManagement.PersistenceSmokeTests.Messaging;
using OrderManagement.PersistenceSmokeTests.Scenarios;

const string InitialMigration =
    "20261210193112_InitialCreate";

LocalDbTestDatabase? database = null;

var exitCode = 0;

using var cancellationTokenSource =
    new CancellationTokenSource();

Console.CancelKeyPress += (_, args) =>
{
    args.Cancel = true;

    cancellationTokenSource.Cancel();
};

var cancellationToken =
    cancellationTokenSource.Token;

try
{
    database = LocalDbTestDatabase.FromEnvironment();

    Console.WriteLine(
        $"Test database: {database.DatabaseName}");

    var configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:OrderManagement"] =
                    database.ConnectionString
            })
        .Build();

    var clock = new DeterministicTimeProvider(
        new DateTimeOffset(
            2026, 1, 1, 12, 0, 0,
            TimeSpan.Zero));

    var services = new ServiceCollection();

    services.AddSingleton<TimeProvider>(clock);

    services.AddApplication();

    services.AddInfrastructure(configuration);

    services.RemoveAll<IGuidGenerator>();

    services.AddSingleton<
        IGuidGenerator,
        DeterministicGuidGenerator>();

    DiagnosticDomainEventHandlers.Register(services);

    await using var serviceProvider =
        services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });

    // Validate the configured model before creating the database.
    await using (var scope =
        serviceProvider.CreateAsyncScope())
    {
        var context = scope.ServiceProvider
            .GetRequiredService<OrderManagementDbContext>();

        SmokeTestAssert.Require(
            context.Database.IsSqlServer(),
            "Actual SQL Server provider configured.");

        var connection =
            new SqlConnectionStringBuilder(
                context.Database.GetDbConnection()
                    .ConnectionString);

        SmokeTestAssert.Equal(
            database.DatabaseName,
            connection.InitialCatalog,
            "Context targets the isolated database.");

        SmokeTestAssert.Equal(
            @"(localdb)\MSSQLLocalDB",
            connection.DataSource,
            "Context targets the approved LocalDB instance.");

        SmokeTestAssert.Require(
            !connection.Pooling,
            "Test connection pooling disabled.");

        SmokeTestAssert.Require(
            !context.Database.CreateExecutionStrategy()
                .RetriesOnFailure,
            "Automatic EF Core retries disabled.");

        SmokeTestAssert.Require(
            !context.Database.HasPendingModelChanges(),
            "Persistence model matches migration snapshot.");

        var migrations = context.Database
            .GetMigrations()
            .ToArray();

        SmokeTestAssert.Require(
            migrations.Contains(InitialMigration),
            "Committed initial migration discovered.");
    }

    await database.CreateAsync(cancellationToken);

    // Apply committed migrations in a dedicated scope.
    await using (var scope =
        serviceProvider.CreateAsyncScope())
    {
        var context = scope.ServiceProvider
            .GetRequiredService<OrderManagementDbContext>();

        await context.Database.MigrateAsync(
            cancellationToken);

        SmokeTestAssert.Require(
            await context.Database.CanConnectAsync(
                cancellationToken),
            "SQL Server test database is accessible.");

        var expectedMigrations = context.Database
            .GetMigrations()
            .ToArray();

        var appliedMigrations =
            (await context.Database
                .GetAppliedMigrationsAsync(
                    cancellationToken))
            .ToArray();

        SmokeTestAssert.Require(
            expectedMigrations.SequenceEqual(
                appliedMigrations),
            "All committed migrations applied.");

        SmokeTestAssert.Require(
            !(await context.Database
                .GetPendingMigrationsAsync(
                    cancellationToken)).Any(),
            "No pending database migrations.");

        SmokeTestAssert.Require(
            !await context.Orders.AnyAsync(
                cancellationToken),
            "Initial Orders table is empty.");

        SmokeTestAssert.Require(
            !await context.Set<OrderItem>().AnyAsync(
                cancellationToken),
            "Initial OrderItems table is empty.");
    }

    // Verify independent service scopes.
    await using (var firstScope =
        serviceProvider.CreateAsyncScope())
    await using (var secondScope =
        serviceProvider.CreateAsyncScope())
    {
        var firstProvider =
            firstScope.ServiceProvider;

        var secondProvider =
            secondScope.ServiceProvider;

        var firstContext = firstProvider
            .GetRequiredService<OrderManagementDbContext>();

        var secondContext = secondProvider
            .GetRequiredService<OrderManagementDbContext>();

        var firstUnitOfWork = firstProvider
            .GetRequiredService<IUnitOfWork>();

        var secondUnitOfWork = secondProvider
            .GetRequiredService<IUnitOfWork>();

        SmokeTestAssert.Require(
            ReferenceEquals(
                firstContext,
                firstUnitOfWork),
            "First scope shares DbContext and Unit of Work.");

        SmokeTestAssert.Require(
            ReferenceEquals(
                secondContext,
                secondUnitOfWork),
            "Second scope shares DbContext and Unit of Work.");

        SmokeTestAssert.Require(
            !ReferenceEquals(
                firstContext,
                secondContext),
            "Independent scopes use different contexts.");

        var firstRepository = firstProvider
            .GetRequiredService<IOrderRepository>();

        var secondRepository = secondProvider
            .GetRequiredService<IOrderRepository>();

        SmokeTestAssert.Require(
            !ReferenceEquals(
                firstRepository,
                secondRepository),
            "Independent scopes use different repositories.");

        var firstDispatcher = firstProvider
            .GetRequiredService<IDomainEventDispatcher>();

        var secondDispatcher = secondProvider
            .GetRequiredService<IDomainEventDispatcher>();

        SmokeTestAssert.Require(
            !ReferenceEquals(
                firstDispatcher,
                secondDispatcher),
            "Independent scopes use different dispatchers.");

        var firstDateTimeProvider = firstProvider
            .GetRequiredService<IDateTimeProvider>();

        var secondDateTimeProvider = secondProvider
            .GetRequiredService<IDateTimeProvider>();

        SmokeTestAssert.Require(
            ReferenceEquals(
                firstDateTimeProvider,
                secondDateTimeProvider),
            "Date-time provider remains singleton.");

        SmokeTestAssert.Equal(
            clock.GetUtcNow(),
            firstDateTimeProvider.UtcNow,
            "Deterministic clock is used.");

        var expectedTimestamp =
            clock.GetUtcNow().AddSeconds(1);

        clock.Advance(TimeSpan.FromSeconds(1));

        SmokeTestAssert.Equal(
            expectedTimestamp,
            secondDateTimeProvider.UtcNow,
            "Clock advances deterministically across scopes.");

        var firstGuidGenerator = firstProvider
            .GetRequiredService<IGuidGenerator>();

        var secondGuidGenerator = secondProvider
            .GetRequiredService<IGuidGenerator>();

        SmokeTestAssert.Require(
            ReferenceEquals(
                firstGuidGenerator,
                secondGuidGenerator),
            "GUID generator remains singleton.");

        SmokeTestAssert.Equal(
            Guid.Parse(
                "00000000-0000-4000-8000-000000000001"),
            firstGuidGenerator.NewGuid(),
            "First deterministic identifier generated.");

        SmokeTestAssert.Equal(
            Guid.Parse(
                "00000000-0000-4000-8000-000000000002"),
            secondGuidGenerator.NewGuid(),
            "Second deterministic identifier generated.");

        SmokeTestAssert.Equal(
            0,
            await firstUnitOfWork.SaveChangesAsync(
                cancellationToken),
            "Empty Unit of Work commits no state entries.");
    }

    Console.WriteLine();
    Console.WriteLine(
        "Relational persistence testing foundation validated.");

    var aggregatePersistenceSmokeTests =
        new AggregatePersistenceSmokeTests(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            clock);

    await aggregatePersistenceSmokeTests.RunAsync(
        cancellationToken);

    var domainEventSmokeTests =
        new DomainEventSmokeTests(
            serviceProvider.GetRequiredService<IServiceScopeFactory>());

    await domainEventSmokeTests.RunAsync(
        cancellationToken);

    var optimisticConcurrencySmokeTests =
        new OptimisticConcurrencySmokeTests(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            clock);

    await optimisticConcurrencySmokeTests.RunAsync(
        cancellationToken);
}
catch (Exception exception)
{
    exitCode = 1;

    Console.Error.WriteLine(exception);
}
finally
{
    if (database is not null)
    {
        try
        {
            // Cleanup must still be attempted if the test
            // execution was cancelled.
            await database.DropAsync(
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            exitCode = 1;

            Console.Error.WriteLine(
                $"Cleanup failed for database " +
                $"'{database.DatabaseName}'.");

            Console.Error.WriteLine(exception);
        }
    }
}

return exitCode;
