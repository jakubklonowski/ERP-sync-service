using ErpSync.Infrastructure;
using ErpSync.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<RabbitMqOptions>()
    .BindConfiguration(RabbitMqOptions.SectionName)
    .Validate(
        options => options.Uri is { IsAbsoluteUri: true, Scheme: "amqp" or "amqps" },
        "RabbitMq:Uri must be set to an amqp:// or amqps:// address, see README.")
    .ValidateOnStart();

var host = builder.Build();

var connectionString = builder.Configuration.GetConnectionString("Erp")
    ?? throw new InvalidOperationException("Connection string 'Erp' is not configured, see README.");
DatabaseMigrator.Migrate(connectionString, host.Services.GetRequiredService<ILoggerFactory>());

await host.RunAsync();