namespace ErpSync.Contracts;

public sealed record MessageEnvelope<TPayload>(
    Guid MessageId,
    string Type,
    DateTimeOffset OccurredAt,
    string CorrelationId,
    TPayload Payload);