using Microsoft.Data.SqlClient;

namespace OrderManagement.PersistenceSmokeTests.Fixtures;

internal sealed class LocalDbTestDatabase
{
    private const string AllowedServer =
        @"(localdb)\MSSQLLocalDB";

    private const string DatabasePrefix =
        "OrderManagement_SmokeTests";

    private const string ConfigurationKey =
        "ConnectionStrings__OrderManagementSmokeTests";

    private readonly string _masterConnectionString;

    private bool _created;

    public string DatabaseName { get; }

    public string ConnectionString { get; }

    private LocalDbTestDatabase()
    {
        DatabaseName =
            $"{DatabasePrefix}_{Guid.NewGuid():N}";

        var builder = new SqlConnectionStringBuilder(
            "Integrated Security=True;" +
            "Encrypt=True;" +
            "TrustServerCertificate=True;" +
            "Pooling=False;" +
            "ConnectRetryCount=0;" +
            "Enlist=False;")
        {
            DataSource = AllowedServer,
            InitialCatalog = DatabaseName
        };

        ConnectionString = builder.ConnectionString;

        builder.InitialCatalog = "master";

        _masterConnectionString = builder.ConnectionString;
    }

    public static LocalDbTestDatabase FromEnvironment()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                ConfigurationKey);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"The test configuration '{ConfigurationKey}' " +
                "must be provided explicitly.");
        }

        SqlConnectionStringBuilder builder;

        try
        {
            builder = new SqlConnectionStringBuilder(
                connectionString);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException(
                "The test connection string is invalid.");
        }

        if (!string.Equals(
                builder.DataSource,
                AllowedServer,
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(
                builder.InitialCatalog,
                DatabasePrefix,
                StringComparison.Ordinal) ||
            !builder.IntegratedSecurity ||
            !string.IsNullOrWhiteSpace(
                builder.AttachDBFilename))
        {
            throw new InvalidOperationException(
                "The smoke tests require the approved LocalDB " +
                "instance, test database prefix, and Windows " +
                "Integrated Authentication.");
        }

        return new LocalDbTestDatabase();
    }

    public async Task CreateAsync(
        CancellationToken cancellationToken = default)
    {
        EnsureSafeDatabaseName();

        if (_created)
        {
            throw new InvalidOperationException(
                "The test database has already been created.");
        }

        await using var connection =
            new SqlConnection(_masterConnectionString);

        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();

        command.CommandTimeout = 120;

        command.CommandText =
            $"CREATE DATABASE [{DatabaseName}];";

        await command.ExecuteNonQueryAsync(
            cancellationToken);

        _created = true;

        Console.WriteLine(
            $"[PASS] Isolated database created: {DatabaseName}");
    }

    public async Task DropAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_created)
        {
            return;
        }

        EnsureSafeDatabaseName();

        await using var connection =
            new SqlConnection(_masterConnectionString);

        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();

        command.CommandTimeout = 120;

        command.CommandText =
            $"DROP DATABASE [{DatabaseName}];";

        await command.ExecuteNonQueryAsync(
            cancellationToken);

        _created = false;

        Console.WriteLine(
            $"[PASS] Isolated database removed: {DatabaseName}");
    }

    private void EnsureSafeDatabaseName()
    {
        var expectedPrefix = $"{DatabasePrefix}_";

        if (!DatabaseName.StartsWith(
                expectedPrefix,
                StringComparison.Ordinal) ||
            !Guid.TryParseExact(
                DatabaseName[expectedPrefix.Length..],
                "N",
                out _))
        {
            throw new InvalidOperationException(
                "The generated test database name is unsafe.");
        }
    }
}
