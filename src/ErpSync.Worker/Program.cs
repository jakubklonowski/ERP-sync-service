using ErpSync.Infrastructure;

var builder = Host.CreateApplicationBuilder(args);

var host = builder.Build();

var connectionString = builder.Configuration.GetConnectionString("Erp")
    ?? throw new InvalidOperationException("Connection string 'Erp' is not configured, see README.");
DatabaseMigrator.Migrate(connectionString, host.Services.GetRequiredService<ILoggerFactory>());

await host.RunAsync();