using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

using ErpSync.Infrastructure;

using RabbitMQ.Client;

using Testcontainers.RabbitMq;

namespace ErpSync.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class RabbitMqTopologyTests : IAsyncLifetime
{
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4.4.2-management").Build();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _rabbitMq.StartAsync(CancellationToken);
        await ImportDefinitionsAsync(await ReadDefinitionsAsync());
    }

    public ValueTask DisposeAsync() => _rabbitMq.DisposeAsync();

    [Fact]
    public async Task Every_event_type_reaches_the_main_queue_and_topology_can_be_declared_twice()
    {
        string[] eventTypes = ["order.placed.v1", "product.upserted.v1", "stock.changed.v1"];
        await using var connection = await ConnectAsync();
        await using var channel = await CreateChannelAsync(connection);

        await RabbitMqTopology.DeclareAsync(channel, CancellationToken);
        await RabbitMqTopology.DeclareAsync(channel, CancellationToken);

        foreach (var eventType in eventTypes)
        {
            await PublishAsync(channel, eventType, "message-1", "{}"u8.ToArray());

            var message = await GetAsync(channel, RabbitMqTopology.QueueName);
            Assert.Equal(eventType, message.RoutingKey);
        }
    }

    [Fact]
    public async Task Rejected_message_reaches_the_dead_letter_queue_unchanged()
    {
        var body = """{"orderNumber":"1001"}"""u8.ToArray();
        await using var connection = await ConnectAsync();
        await using var channel = await CreateChannelAsync(connection);
        await RabbitMqTopology.DeclareAsync(channel, CancellationToken);
        await PublishAsync(channel, "order.placed.v1", "message-1", body);

        var message = await GetAsync(channel, RabbitMqTopology.QueueName);
        await channel.BasicRejectAsync(message.DeliveryTag, requeue: false, CancellationToken);

        var deadLetter = await GetAsync(channel, RabbitMqTopology.DeadLetterQueueName);
        Assert.Equal("message-1", deadLetter.BasicProperties.MessageId);
        Assert.Equal(body, deadLetter.Body.ToArray());
    }

    [Fact]
    public async Task Returned_message_comes_back_after_a_5_second_pause()
    {
        await using var connection = await ConnectAsync();
        await using var channel = await CreateChannelAsync(connection);
        await RabbitMqTopology.DeclareAsync(channel, CancellationToken);
        await PublishAsync(channel, "order.placed.v1", "message-1", "{}"u8.ToArray());
        var message = await GetAsync(channel, RabbitMqTopology.QueueName);

        var stopwatch = Stopwatch.StartNew();
        await channel.BasicNackAsync(message.DeliveryTag, multiple: false, requeue: true, CancellationToken);
        var returned = await GetAsync(channel, RabbitMqTopology.QueueName);

        Assert.Equal("message-1", returned.BasicProperties.MessageId);
        Assert.InRange(stopwatch.Elapsed, TimeSpan.FromSeconds(4.5), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Message_returned_more_than_20_times_stays_in_the_main_queue()
    {
        const int deliveryLimit = 20;
        await ImportDefinitionsAsync(GetChangedDelayPolicy(await ReadDefinitionsAsync(), milliseconds: 50));
        await using var connection = await ConnectAsync();
        await using var channel = await CreateChannelAsync(connection);
        await RabbitMqTopology.DeclareAsync(channel, CancellationToken);
        await PublishAsync(channel, "order.placed.v1", "message-1", "{}"u8.ToArray());

        for (var i = 0; i <= deliveryLimit; i++)
        {
            var message = await GetAsync(channel, RabbitMqTopology.QueueName);
            await channel.BasicNackAsync(message.DeliveryTag, multiple: false, requeue: true, CancellationToken);
        }

        var returned = await GetAsync(channel, RabbitMqTopology.QueueName);
        Assert.Equal("message-1", returned.BasicProperties.MessageId);
    }

    private static Task<string> ReadDefinitionsAsync() =>
        File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "definitions.json"), CancellationToken);

    private static string GetChangedDelayPolicy(string definitions, int milliseconds)
    {
        var policy = JsonNode.Parse(definitions)?["policies"]?[0]?["definition"];
        Assert.NotNull(policy);
        policy["delayed-retry-min"] = milliseconds;
        policy["delayed-retry-max"] = milliseconds;
        return policy.Root.ToJsonString();
    }

    private async Task ImportDefinitionsAsync(string definitions)
    {
        await _rabbitMq.CopyAsync(Encoding.UTF8.GetBytes(definitions), "/definitions.json", ct: CancellationToken);
        var result = await _rabbitMq.ExecAsync(
            ["rabbitmqctl", "import_definitions", "/definitions.json"], CancellationToken);
        Assert.True(result.ExitCode == 0, result.Stderr);
    }

    private async Task<IConnection> ConnectAsync()
    {
        var factory = new ConnectionFactory { Uri = new Uri(_rabbitMq.GetConnectionString()) };
        return await factory.CreateConnectionAsync(CancellationToken);
    }

    private static Task<IChannel> CreateChannelAsync(IConnection connection) =>
        connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            CancellationToken);

    private static ValueTask PublishAsync(IChannel channel, string routingKey, string messageId, byte[] body) =>
        channel.BasicPublishAsync(
            RabbitMqTopology.ExchangeName,
            routingKey,
            mandatory: true,
            new BasicProperties { MessageId = messageId },
            body,
            CancellationToken);

    // get single message from queue waiting at most 10s
    private static async Task<BasicGetResult> GetAsync(IChannel channel, string queue)
    {
        var timeout = TimeSpan.FromSeconds(10);
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < timeout)
        {
            if (await channel.BasicGetAsync(queue, autoAck: false, CancellationToken) is { } message)
            {
                return message;
            }

            await Task.Delay(50, CancellationToken);
        }

        throw new TimeoutException($"No message in queue '{queue}' after {timeout}.");
    }
}