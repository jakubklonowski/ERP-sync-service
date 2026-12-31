using DbUp;
using DbUp.Engine.Output;

using Microsoft.Extensions.Logging;

namespace ErpSync.Infrastructure;

public static class DatabaseMigrator
{
    public static void Migrate(string connectionString, ILoggerFactory loggerFactory)
    {
        EnsureDatabase.For.SqlDatabase(connectionString, new MicrosoftUpgradeLog(loggerFactory));

        var result = DeployChanges.To
            .SqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(typeof(DatabaseMigrator).Assembly)
            .WithTransactionPerScript()
            .LogTo(loggerFactory)
            .Build()
            .PerformUpgrade();

        if (!result.Successful)
        {
            throw new InvalidOperationException("Database migration failed.", result.Error);
        }
    }
}