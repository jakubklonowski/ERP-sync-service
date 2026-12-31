namespace ErpSync.Contracts;

public sealed record StockChangedV1(
    string ProductCode,
    string WarehouseCode,
    decimal Quantity);