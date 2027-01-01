using Dapper;

using Microsoft.Data.SqlClient;

namespace ErpSync.Infrastructure;

public static class LastChange
{
    /// <summary>
    /// Saves the time of this change as the most recent one for the record.
    /// Returns <c>false</c> and saves nothing if a newer change was already applied.
    /// </summary>
    public static async Task<bool> TryAdvanceAsync(
        SqlTransaction transaction, string productCode, string? warehouseCode, DateTimeOffset occurredAt, CancellationToken cancellationToken)
    {
        const string sql =
            """
            UPDATE dbo.last_change WITH (UPDLOCK, SERIALIZABLE)
            SET occurred_at = @OccurredAt
            WHERE product_code = @ProductCode AND warehouse_code = @WarehouseCode AND occurred_at <= @OccurredAt;

            IF @@ROWCOUNT = 0
                INSERT INTO dbo.last_change (product_code, warehouse_code, occurred_at)
                SELECT @ProductCode, @WarehouseCode, @OccurredAt
                WHERE NOT EXISTS (
                    SELECT 1 FROM dbo.last_change WHERE product_code = @ProductCode AND warehouse_code = @WarehouseCode);
            """;
        // keys are varchar, as in the old ERP schema and IsAnsi sends varchar instead of nvarchar
        // otherwise SQL Server would scan and lock the whole table during WHERE
        var parameters = new
        {
            ProductCode = new DbString { Value = productCode, IsAnsi = true },
            WarehouseCode = new DbString { Value = warehouseCode ?? "", IsAnsi = true },
            OccurredAt = occurredAt,
        };

        var rows = await transaction.Connection.ExecuteAsync(new CommandDefinition(sql, parameters, transaction, cancellationToken: cancellationToken));
        return rows > 0;
    }
}