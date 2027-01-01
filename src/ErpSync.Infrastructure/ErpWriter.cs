using ErpSync.Contracts;

using Microsoft.Data.SqlClient;

namespace ErpSync.Infrastructure;

public static class ErpWriter
{
    public static Task UpsertProductAsync(SqlTransaction transaction, ProductUpsertedV1 product, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public static Task SetStockAsync(SqlTransaction transaction, StockChangedV1 stock, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public static Task CreateOrderAsync(SqlTransaction transaction, OrderPlacedV1 order, DateTimeOffset occurredAt, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}