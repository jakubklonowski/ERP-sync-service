using Dapper;

using ErpSync.Contracts;
using ErpSync.Infrastructure;

using Microsoft.Data.SqlClient;

namespace ErpSync.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class ErpWriterTests(ErpDatabaseFixture database) : IClassFixture<ErpDatabaseFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset OccurredAt = new(2026, 12, 31, 23, 30, 0, TimeSpan.Zero);

    public static TheoryData<DateTimeOffset, DateTime> OrderDates => new()
    {
        // Polish winter time case
        { new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero), new DateTime(2027, 1, 1, 0, 30, 0) },
        // Polish summer time case
        { new DateTimeOffset(2026, 6, 30, 22, 30, 0, TimeSpan.Zero), new DateTime(2026, 7, 1, 0, 30, 0) },
        // any offset other than UTC
        { new DateTimeOffset(2026, 12, 31, 18, 30, 0, TimeSpan.FromHours(-5)), new DateTime(2027, 1, 1, 0, 30, 0) },
    };

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.ExecuteAsync(
            """
            DELETE FROM dbo.ZAM_POZ;
            DELETE FROM dbo.ZAM_NAG;
            DELETE FROM dbo.MAG_STAN;
            DELETE FROM dbo.TW_KART;
            DELETE FROM dbo.MAG;
            INSERT INTO dbo.MAG (mag_Symbol, mag_Nazwa) VALUES ('MAG', N'Main'), ('SKL', N'Shop');
            INSERT INTO dbo.TW_KART (tw_Symbol, tw_Nazwa, tw_CenaN, tw_StawkaVat)
            VALUES ('CUP', N'Cup', 10.00, 'A'), ('BOOK', N'Book', 30.00, 'C');
            """);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AC_1_1_New_product_is_inserted()
    {
        await CommitAsync(transaction => ErpWriter.UpsertProductAsync(
            transaction, new ProductUpsertedV1("TEA", "Herbata żółta", 24.90m, "23"), CancellationToken));

        // expecting old products unchanged and new product
        Assert.Equal(
            [("BOOK", "Book", 30.00m, "C"), ("CUP", "Cup", 10.00m, "A"), ("TEA", "Herbata żółta", 24.90m, "A")],
            await ReadProductsAsync());
    }

    [Fact]
    public async Task AC_1_2_Existing_product_is_updated_and_others_are_not()
    {
        await CommitAsync(transaction => ErpWriter.UpsertProductAsync(
            transaction, new ProductUpsertedV1("CUP", "Big cup", 12.50m, "8"), CancellationToken));

        // expecting vat rate 8 to be stored as ERP code B (according to spec for first milestone)
        Assert.Equal(
            [("BOOK", "Book", 30.00m, "C"), ("CUP", "Big cup", 12.50m, "B")],
            await ReadProductsAsync());
    }

    [Fact]
    public async Task AC_1_3_Existing_stock_is_set_to_the_quantity_in_the_event_and_others_are_not()
    {
        await SeedStockAsync("CUP", "MAG", 5);
        await SeedStockAsync("CUP", "SKL", 7);
        await SeedStockAsync("BOOK", "MAG", 9);

        await CommitAsync(transaction => ErpWriter.SetStockAsync(
            transaction, new StockChangedV1("CUP", "MAG", 120.5m), CancellationToken));

        Assert.Equal(
            [("BOOK", "MAG", 9m), ("CUP", "MAG", 120.5m), ("CUP", "SKL", 7m)],
            await ReadStockAsync());
    }

    [Fact]
    public async Task AC_1_4_Missing_stock_row_is_created()
    {
        await CommitAsync(transaction => ErpWriter.SetStockAsync(
            transaction, new StockChangedV1("CUP", "MAG", 120), CancellationToken));

        Assert.Equal([("CUP", "MAG", 120m)], await ReadStockAsync());
    }

    [Fact]
    public async Task AC_1_6_Order_with_a_line_that_fails_to_save_is_not_created()
    {
        const decimal tooBigForTheColumn = 1_000_000_000_000_000m;
        var order = new OrderPlacedV1(
            "ZAM/1",
            [new OrderLineV1("CUP", 1, 10.00m, "23"), new OrderLineV1("BOOK", tooBigForTheColumn, 30.00m, "5")]);

        await Assert.ThrowsAsync<SqlException>(() => CommitAsync(transaction =>
            ErpWriter.CreateOrderAsync(transaction, order, OccurredAt, CancellationToken)));

        await AssertNoOrdersAsync();
    }

    [Fact]
    public async Task AC_1_7_Order_is_created_as_new_with_all_its_lines()
    {
        var order = new OrderPlacedV1(
            "ZAM/1",
            [new OrderLineV1("CUP", 2, 9.99m, "23"), new OrderLineV1("BOOK", 1.5m, 30.00m, "5")]);

        await CommitAsync(transaction => ErpWriter.CreateOrderAsync(transaction, order, OccurredAt, CancellationToken));

        Assert.Equal([("ZAM/1", new DateTime(2027, 1, 1, 0, 30, 0), "N")], await ReadOrdersAsync());
        Assert.Equal(
            [("ZAM/1", 1, "CUP", 2m, 9.99m, "A"), ("ZAM/1", 2, "BOOK", 1.5m, 30.00m, "C")],
            await ReadOrderLinesAsync());
    }

    [Fact]
    public async Task AC_1_8_Product_with_an_unknown_VAT_rate_is_rejected()
    {
        await AssertRejectedAsync(transaction => ErpWriter.UpsertProductAsync(
            transaction, new ProductUpsertedV1("CUP", "Big cup", 12.50m, "7"), CancellationToken));

        Assert.Equal(
            [("BOOK", "Book", 30.00m, "C"), ("CUP", "Cup", 10.00m, "A")],
            await ReadProductsAsync());
    }

    [Fact]
    public async Task AC_1_8_Order_with_an_unknown_VAT_rate_is_rejected()
    {
        var order = new OrderPlacedV1(
            "ZAM/1",
            [new OrderLineV1("CUP", 1, 10.00m, "23"), new OrderLineV1("BOOK", 1, 30.00m, "7")]);

        await AssertRejectedAsync(transaction =>
            ErpWriter.CreateOrderAsync(transaction, order, OccurredAt, CancellationToken));

        await AssertNoOrdersAsync();
    }

    [Fact]
    public async Task AC_1_9_VAT_rate_is_written_as_its_legacy_code()
    {
        await CommitAsync(transaction => ErpWriter.UpsertProductAsync(
            transaction, new ProductUpsertedV1("CUP", "Cup", 10.00m, "zw"), CancellationToken));

        Assert.Contains(("CUP", "Cup", 10.00m, "E"), await ReadProductsAsync());
    }

    [Fact]
    public async Task AC_1_16_Second_order_with_the_same_number_is_rejected()
    {
        var first = new OrderPlacedV1("ZAM/1", [new OrderLineV1("CUP", 1, 10.00m, "23")]);
        var second = new OrderPlacedV1("ZAM/1", [new OrderLineV1("BOOK", 3, 30.00m, "5")]);
        await CommitAsync(transaction => ErpWriter.CreateOrderAsync(transaction, first, OccurredAt, CancellationToken));

        await AssertRejectedAsync(transaction =>
            ErpWriter.CreateOrderAsync(transaction, second, OccurredAt, CancellationToken));

        Assert.Equal([("ZAM/1", 1, "CUP", 1m, 10.00m, "A")], await ReadOrderLinesAsync());
    }

    [Theory]
    [InlineData("NONE", "MAG")]
    [InlineData("CUP", "XXX")]
    public async Task AC_1_18_Stock_of_an_unknown_product_or_warehouse_is_rejected(string productCode, string warehouseCode)
    {
        await AssertRejectedAsync(transaction => ErpWriter.SetStockAsync(
            transaction, new StockChangedV1(productCode, warehouseCode, 120), CancellationToken));

        Assert.Empty(await ReadStockAsync());
    }

    [Fact]
    public async Task AC_1_18_Order_for_an_unknown_product_is_rejected()
    {
        var order = new OrderPlacedV1(
            "ZAM/1",
            [new OrderLineV1("CUP", 1, 10.00m, "23"), new OrderLineV1("NONE", 1, 30.00m, "5")]);

        await AssertRejectedAsync(transaction =>
            ErpWriter.CreateOrderAsync(transaction, order, OccurredAt, CancellationToken));

        await AssertNoOrdersAsync();
    }

    [Theory]
    [MemberData(nameof(OrderDates))]
    public async Task AC_1_20_Order_date_is_written_in_Polish_local_time(DateTimeOffset occurredAt, DateTime expectedDate)
    {
        var order = new OrderPlacedV1("ZAM/1", [new OrderLineV1("CUP", 1, 10.00m, "23")]);

        await CommitAsync(transaction => ErpWriter.CreateOrderAsync(transaction, order, occurredAt, CancellationToken));

        Assert.Equal([("ZAM/1", expectedDate, "N")], await ReadOrdersAsync());
    }

    private async Task CommitAsync(Func<SqlTransaction, Task> write)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(CancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(CancellationToken);
        await write(transaction);
        await transaction.CommitAsync(CancellationToken);
    }

    private async Task AssertRejectedAsync(Func<SqlTransaction, Task> write) =>
        await Assert.ThrowsAsync<PermanentErrorException>(() => CommitAsync(write));

    private async Task AssertNoOrdersAsync()
    {
        Assert.Empty(await ReadOrdersAsync());
        Assert.Empty(await QueryAsync<int>("SELECT zp_ZnId FROM dbo.ZAM_POZ"));
    }

    private async Task SeedStockAsync(string productCode, string warehouseCode, decimal quantity)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.ExecuteAsync(
            "INSERT INTO dbo.MAG_STAN (st_TwSymbol, st_MagSymbol, st_Ilosc) VALUES (@productCode, @warehouseCode, @quantity)",
            new { productCode, warehouseCode, quantity });
    }

    private Task<IEnumerable<(string Code, string Name, decimal Price, string Vat)>> ReadProductsAsync() =>
        QueryAsync<(string, string, decimal, string)>(
            "SELECT tw_Symbol, tw_Nazwa, tw_CenaN, tw_StawkaVat FROM dbo.TW_KART ORDER BY tw_Symbol");

    private Task<IEnumerable<(string Product, string Warehouse, decimal Quantity)>> ReadStockAsync() =>
        QueryAsync<(string, string, decimal)>(
            "SELECT st_TwSymbol, st_MagSymbol, st_Ilosc FROM dbo.MAG_STAN ORDER BY st_TwSymbol, st_MagSymbol");

    private Task<IEnumerable<(string Number, DateTime Date, string Status)>> ReadOrdersAsync() =>
        QueryAsync<(string, DateTime, string)>("SELECT zn_Numer, zn_Data, zn_Status FROM dbo.ZAM_NAG");

    private Task<IEnumerable<(string Number, int Line, string Product, decimal Quantity, decimal Price, string Vat)>> ReadOrderLinesAsync() =>
        QueryAsync<(string, int, string, decimal, decimal, string)>(
            """
            SELECT zn_Numer, zp_Lp, zp_TwSymbol, zp_Ilosc, zp_Cena, zp_StawkaVat
            FROM dbo.ZAM_POZ JOIN dbo.ZAM_NAG ON zn_Id = zp_ZnId
            ORDER BY zn_Numer, zp_Lp
            """);

    private async Task<IEnumerable<T>> QueryAsync<T>(string sql)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        return await connection.QueryAsync<T>(sql);
    }
}