namespace ErpSync.Worker;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public required Uri Uri { get; init; }
}