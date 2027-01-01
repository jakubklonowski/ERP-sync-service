using ErpSync.Infrastructure;

using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

using Testcontainers.MsSql;

namespace ErpSync.IntegrationTests;

public sealed class ErpDatabaseFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-CU11-GDR1-ubuntu-24.04").Build();

    public string ConnectionString { get; private set; } = "";

    public async ValueTask InitializeAsync()
    {
        await _sqlServer.StartAsync(TestContext.Current.CancellationToken);
        ConnectionString = new SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "ErpSync",
        }.ConnectionString;
        DatabaseMigrator.Migrate(ConnectionString, NullLoggerFactory.Instance);
    }

    public ValueTask DisposeAsync() => _sqlServer.DisposeAsync();
}