using Dapper;

using ErpSync.Contracts;
using ErpSync.Core;

using Microsoft.Data.SqlClient;

namespace ErpSync.Infrastructure;

public static class ErpWriter
{
    private const int UniqueConstraintViolation = 2627;

    private static readonly TimeZoneInfo ErpTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public static async Task UpsertProductAsync(SqlTransaction transaction, ProductUpsertedV1 product, CancellationToken cancellationToken)
    {
        const string sql =
            """
            UPDATE dbo.TW_KART WITH (UPDLOCK, SERIALIZABLE)
            SET tw_Nazwa = @Name, tw_CenaN = @NetPrice, tw_StawkaVat = @VatCode
            WHERE tw_Symbol = @ProductCode;

            IF @@ROWCOUNT = 0
                INSERT INTO dbo.TW_KART (tw_Symbol, tw_Nazwa, tw_CenaN, tw_StawkaVat)
                VALUES (@ProductCode, @Name, @NetPrice, @VatCode);
            """;
        var parameters = new { product.ProductCode, product.Name, product.NetPrice, VatCode = GetVatCode(product.VatRate) };

        await transaction.Connection.ExecuteAsync(new CommandDefinition(sql, parameters, transaction, cancellationToken: cancellationToken));
    }

    public static async Task SetStockAsync(SqlTransaction transaction, StockChangedV1 stock, CancellationToken cancellationToken)
    {
        const string sql =
            """
            IF EXISTS (SELECT 1 FROM dbo.TW_KART WHERE tw_Symbol = @ProductCode)
                AND EXISTS (SELECT 1 FROM dbo.MAG WHERE mag_Symbol = @WarehouseCode)
            BEGIN
                UPDATE dbo.MAG_STAN WITH (UPDLOCK, SERIALIZABLE)
                SET st_Ilosc = @Quantity
                WHERE st_TwSymbol = @ProductCode AND st_MagSymbol = @WarehouseCode;

                IF @@ROWCOUNT = 0
                    INSERT INTO dbo.MAG_STAN (st_TwSymbol, st_MagSymbol, st_Ilosc)
                    VALUES (@ProductCode, @WarehouseCode, @Quantity);
            END
            """;

        var rows = await transaction.Connection.ExecuteAsync(new CommandDefinition(sql, stock, transaction, cancellationToken: cancellationToken));
        if (rows < 1)
        {
            throw new PermanentErrorException($"Product '{stock.ProductCode}' or warehouse '{stock.WarehouseCode}' does not exist in the ERP.");
        }
    }

    public static async Task CreateOrderAsync(SqlTransaction transaction, OrderPlacedV1 order, DateTimeOffset occurredAt, CancellationToken cancellationToken)
    {
        const string headerSql =
            """
            INSERT INTO dbo.ZAM_NAG (zn_Numer, zn_Data, zn_Status)
            OUTPUT INSERTED.zn_Id
            VALUES (@OrderNumber, @OrderDate, 'N');
            """;
        const string lineSql =
            """
            INSERT INTO dbo.ZAM_POZ (zp_ZnId, zp_Lp, zp_TwSymbol, zp_Ilosc, zp_Cena, zp_StawkaVat)
            SELECT @OrderId, @LineNumber, tw_Symbol, @Quantity, @NetPrice, @VatCode
            FROM dbo.TW_KART
            WHERE tw_Symbol = @ProductCode;
            """;

        int orderId;
        try
        {
            orderId = await transaction.Connection.QuerySingleAsync<int>(new CommandDefinition(
                headerSql, new { order.OrderNumber, OrderDate = TimeZoneInfo.ConvertTime(occurredAt, ErpTimeZone).DateTime }, transaction, cancellationToken: cancellationToken));
        }
        catch (SqlException exception) when (exception.Number == UniqueConstraintViolation)
        {
            throw new PermanentErrorException($"Order '{order.OrderNumber}' already exists in the ERP.");
        }

        foreach (var (index, line) in order.Lines.Index())
        {
            var parameters = new
            {
                OrderId = orderId,
                LineNumber = index + 1,
                line.ProductCode,
                line.Quantity,
                line.NetPrice,
                VatCode = GetVatCode(line.VatRate),
            };
            var rows = await transaction.Connection.ExecuteAsync(new CommandDefinition(lineSql, parameters, transaction, cancellationToken: cancellationToken));
            if (rows == 0)
            {
                throw new PermanentErrorException($"Product '{line.ProductCode}' does not exist in the ERP.");
            }
        }
    }

    private static char GetVatCode(string vatRate) =>
        VatRateMapping.ToLegacyCode(vatRate)
        ?? throw new PermanentErrorException($"VAT rate '{vatRate}' has no legacy code.");
}