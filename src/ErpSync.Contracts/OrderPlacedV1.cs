namespace ErpSync.Contracts;

public sealed record OrderPlacedV1(
    string OrderNumber,
    IReadOnlyList<OrderLineV1> Lines);

public sealed record OrderLineV1(
    string ProductCode,
    decimal Quantity,
    decimal NetPrice,
    string VatRate);