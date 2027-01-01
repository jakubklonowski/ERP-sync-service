using ErpSync.Infrastructure;

using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

using Testcontainers.MsSql;

namespace ErpSync.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class DatabaseMigratorTests : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-CU11-GDR1-ubuntu-24.04").Build();

    public async ValueTask InitializeAsync() => await _sqlServer.StartAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => _sqlServer.DisposeAsync();

    [Fact]
    public async Task Migrations_create_the_erp_tables_and_can_run_twice()
    {
        var connectionString = new SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "ErpSync",
        }.ConnectionString;

        DatabaseMigrator.Migrate(connectionString, NullLoggerFactory.Instance);
        DatabaseMigrator.Migrate(connectionString, NullLoggerFactory.Instance);

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(
            "SELECT name FROM sys.tables WHERE name <> 'SchemaVersions'", connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);

        var tables = new List<string>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            tables.Add(reader.GetString(0));
        }

        Assert.Equal(
            ["MAG", "MAG_STAN", "TW_KART", "ZAM_NAG", "ZAM_POZ", "inbox", "last_change"],
            tables.Order(StringComparer.Ordinal));
    }
}