using RabbitMQ.Client;

namespace ErpSync.Infrastructure;

public static class RabbitMqTopology
{
    public const string ExchangeName = "shop.events";
    public const string QueueName = "erp-sync";
    public const string DeadLetterExchangeName = "erp-sync.dlx";
    public const string DeadLetterQueueName = "erp-sync.dlq";

    public static Task DeclareAsync(IChannel channel, CancellationToken cancellationToken) => Task.CompletedTask;
}