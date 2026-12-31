namespace ErpSync.Contracts;

public sealed record ProductUpsertedV1(
    string ProductCode,
    string Name,
    decimal NetPrice,
    string VatRate);