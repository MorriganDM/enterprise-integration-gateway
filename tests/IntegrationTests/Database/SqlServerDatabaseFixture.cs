using Microsoft.Data.SqlClient;
using Xunit;

namespace Gateway.Database.IntegrationTests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(SqlServerDatabaseFixture.ProvisionerConnectionStringVariable)) ||
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(SqlServerDatabaseFixture.RuntimeConnectionStringVariable)))
        {
            Skip = "Requires approved local provisioner and runtime connection strings for an isolated EIG_Test database.";
        }
    }
}

[CollectionDefinition("SQL Server database integration", DisableParallelization = true)]
public sealed class SqlServerDatabaseCollection : ICollectionFixture<SqlServerDatabaseFixture>
{
    public const string Name = "SQL Server database integration";
}

public sealed class SqlServerDatabaseFixture : IAsyncLifetime
{
    public const string ProvisionerConnectionStringVariable = "EIG_DATABASE_TEST_PROVISIONER_CONNECTION_STRING";
    public const string RuntimeConnectionStringVariable = "EIG_DATABASE_TEST_RUNTIME_CONNECTION_STRING";

    public string? ProvisionerConnectionString { get; private set; }

    public string? RuntimeConnectionString { get; private set; }

    public string? DatabaseName { get; private set; }

    public async Task InitializeAsync()
    {
        ProvisionerConnectionString = Environment.GetEnvironmentVariable(ProvisionerConnectionStringVariable);
        RuntimeConnectionString = Environment.GetEnvironmentVariable(RuntimeConnectionStringVariable);

        if (string.IsNullOrWhiteSpace(ProvisionerConnectionString) ||
            string.IsNullOrWhiteSpace(RuntimeConnectionString))
        {
            return;
        }

        var provisioner = ValidateConnectionString(ProvisionerConnectionString);
        var runtime = ValidateConnectionString(RuntimeConnectionString);
        DatabaseName = provisioner.InitialCatalog;

        if (!string.Equals(provisioner.InitialCatalog, runtime.InitialCatalog, StringComparison.Ordinal) ||
            !string.Equals(provisioner.DataSource, runtime.DataSource, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Provisioner and runtime test connections must target the same local test database.");
        }

        await using var connection = new SqlConnection(ProvisionerConnectionString);
        await connection.OpenAsync();

        await using (var identityCommand = new SqlCommand("SELECT DB_NAME();", connection)
        {
            CommandTimeout = 5
        })
        {
            var actualDatabase = (string?)await identityCommand.ExecuteScalarAsync();
            if (!string.Equals(actualDatabase, DatabaseName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The provisioner connection did not open the configured test database.");
            }
        }

        var schemaPath = Path.Combine(AppContext.BaseDirectory, "001_create_schema.sql");
        var schemaSql = await File.ReadAllTextAsync(schemaPath);
        await using var schemaCommand = new SqlCommand(schemaSql, connection)
        {
            CommandTimeout = 15
        };
        await schemaCommand.ExecuteNonQueryAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public string RequiredRuntimeConnectionString =>
        RuntimeConnectionString ?? throw new InvalidOperationException("SQL test connection is not configured.");

    public string RequiredProvisionerConnectionString =>
        ProvisionerConnectionString ?? throw new InvalidOperationException("SQL test connection is not configured.");

    private static SqlConnectionStringBuilder ValidateConnectionString(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var databaseName = builder.InitialCatalog;
        if (!databaseName.StartsWith("EIG_Test_", StringComparison.Ordinal) ||
            string.Equals(databaseName, "EIG_Dev", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("SQL integration tests require a database named EIG_Test_<run-id>.");
        }

        if (!builder.DataSource.Contains("127.0.0.1,14333", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("SQL integration tests require the approved loopback SQL endpoint.");
        }

        if (builder.Encrypt != SqlConnectionEncryptOption.Mandatory || builder.TrustServerCertificate)
        {
            throw new InvalidOperationException("SQL integration tests require Encrypt=True and TrustServerCertificate=False.");
        }

        return builder;
    }
}
