using RabbitMQ.Client;

namespace ErpSync.Infrastructure;

public static class RabbitMqTopology
{
    public const string ExchangeName = "shop.events";
    public const string QueueName = "erp-sync";
    public const string DeadLetterExchangeName = "erp-sync.dlx";
    public const string DeadLetterQueueName = "erp-sync.dlq";

    private static readonly string[] MessageTypes = ["order.placed.v1", "product.upserted.v1", "stock.changed.v1"];

    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken)
    {
        var quorum = new Dictionary<string, object?> { ["x-queue-type"] = "quorum" };

        await channel.ExchangeDeclareAsync(DeadLetterExchangeName, ExchangeType.Fanout, durable: true, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(DeadLetterQueueName, durable: true, exclusive: false, autoDelete: false, quorum, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(DeadLetterQueueName, DeadLetterExchangeName, routingKey: "", cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(ExchangeName, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(QueueName, durable: true, exclusive: false, autoDelete: false, quorum, cancellationToken: cancellationToken);
        foreach (var messageType in MessageTypes)
        {
            await channel.QueueBindAsync(QueueName, ExchangeName, routingKey: messageType, cancellationToken: cancellationToken);
        }
    }
}