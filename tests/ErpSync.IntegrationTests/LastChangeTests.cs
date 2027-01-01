using Dapper;

using ErpSync.Contracts;
using ErpSync.Infrastructure;

using Microsoft.Data.SqlClient;

namespace ErpSync.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class LastChangeTests(ErpDatabaseFixture database) : IClassFixture<ErpDatabaseFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Noon = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    // the smallest possible difference, so the tests also fail if the time is rounded on its way to the database
    private static readonly DateTimeOffset JustBeforeNoon = Noon.AddTicks(-1);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.ExecuteAsync(
            """
            DELETE FROM dbo.MAG;
            INSERT INTO dbo.MAG (mag_Symbol, mag_Nazwa) VALUES ('MAG', N'Main'), ('SKL', N'Shop');
            """);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AC_1_15_Older_product_event_changes_nothing()
    {
        Assert.True(await ApplyProductAsync("OLDER", "Current", Noon));

        Assert.False(await ApplyProductAsync("OLDER", "Outdated", JustBeforeNoon));

        Assert.Equal("Current", await ReadProductNameAsync("OLDER"));
    }

    [Fact]
    public async Task AC_1_15_Older_stock_event_changes_nothing()
    {
        await ApplyProductAsync("OLDER-STOCK", "Name", Noon);
        Assert.True(await ApplyStockAsync("OLDER-STOCK", "MAG", 5, Noon));

        Assert.False(await ApplyStockAsync("OLDER-STOCK", "MAG", 100, JustBeforeNoon));

        Assert.Equal(5, await ReadStockAsync("OLDER-STOCK", "MAG"));
    }

    [Fact]
    public async Task Older_event_with_an_unknown_VAT_rate_is_skipped_without_an_error()
    {
        await ApplyProductAsync("OLDER-VAT", "Current", Noon);

        Assert.False(await ApplyProductAsync("OLDER-VAT", "Outdated", JustBeforeNoon, vatRate: "7"));

        Assert.Equal("Current", await ReadProductNameAsync("OLDER-VAT"));
    }

    [Fact]
    public async Task AC_1_15_Events_are_compared_with_offset_normalised()
    {
        await ApplyProductAsync("OFFSET", "12:00 UTC", Noon);

        // 13:30 +02:00 = 11:30 UTC
        var earlierWithLaterClockTime = new DateTimeOffset(2027, 1, 1, 13, 30, 0, TimeSpan.FromHours(2));
        Assert.False(await ApplyProductAsync("OFFSET", "11:30 UTC", earlierWithLaterClockTime));
        Assert.Equal("12:00 UTC", await ReadProductNameAsync("OFFSET"));

        // 10:30 -02:00 = 12:30 UTC
        var laterWithEarlierClockTime = new DateTimeOffset(2027, 1, 1, 10, 30, 0, TimeSpan.FromHours(-2));
        Assert.True(await ApplyProductAsync("OFFSET", "12:30 UTC", laterWithEarlierClockTime));
        Assert.Equal("12:30 UTC", await ReadProductNameAsync("OFFSET"));
    }

    // the event with older "occurredAt" starts while the transaction of the newer one is still open
    [Fact]
    public async Task AC_1_15_Older_event_processed_at_the_same_time_as_a_newer_one_changes_nothing()
    {
        var newerIsWritten = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var newer = ApplyAsync("PARALLEL", null, Noon, async transaction =>
        {
            await UpsertProductAsync(transaction, "PARALLEL", "Newer", "23");
            newerIsWritten.SetResult();
            // keeps the transaction open long enough for the older event to overlap with it
            await Task.Delay(TimeSpan.FromMilliseconds(500), CancellationToken);
        });
        await Task.WhenAny(newerIsWritten.Task, newer);
        var older = ApplyProductAsync("PARALLEL", "Older", JustBeforeNoon);

        Assert.True(await newer);
        Assert.False(await older);
        Assert.Equal("Newer", await ReadProductNameAsync("PARALLEL"));
    }

    [Fact]
    public async Task AC_1_15_Newer_event_is_applied()
    {
        await ApplyProductAsync("NEWER", "First", JustBeforeNoon);

        Assert.True(await ApplyProductAsync("NEWER", "Second", Noon));

        Assert.Equal("Second", await ReadProductNameAsync("NEWER"));
    }

    [Fact]
    public async Task AC_1_15_Event_with_the_same_time_is_applied()
    {
        await ApplyProductAsync("SAME-TIME", "First", Noon);

        Assert.True(await ApplyProductAsync("SAME-TIME", "Second", Noon));

        Assert.Equal("Second", await ReadProductNameAsync("SAME-TIME"));
    }

    [Fact]
    public async Task AC_1_15_Product_and_its_stock_in_each_warehouse_are_separate_records()
    {
        await ApplyProductAsync("SEPARATE", "First", Noon.AddHours(-3));
        Assert.True(await ApplyStockAsync("SEPARATE", "MAG", 5, Noon));

        Assert.True(await ApplyStockAsync("SEPARATE", "SKL", 7, Noon.AddHours(-1)));
        Assert.True(await ApplyProductAsync("SEPARATE", "Second", Noon.AddHours(-2)));

        Assert.Equal(5, await ReadStockAsync("SEPARATE", "MAG"));
        Assert.Equal(7, await ReadStockAsync("SEPARATE", "SKL"));
        Assert.Equal("Second", await ReadProductNameAsync("SEPARATE"));
    }

    [Fact]
    public async Task AC_1_15_Event_that_failed_does_not_count_as_the_last_applied_change()
    {
        await Assert.ThrowsAsync<PermanentErrorException>(
            () => ApplyProductAsync("FAILED", "Rejected", Noon, vatRate: "7"));

        Assert.True(await ApplyProductAsync("FAILED", "Applied", JustBeforeNoon));

        Assert.Equal("Applied", await ReadProductNameAsync("FAILED"));
    }

    /// <summary>
    /// Returns <c>true</c> if product change was successfully saved as most recent.
    /// </summary>
    /// <seealso cref="ApplyAsync"/>
    private Task<bool> ApplyProductAsync(string productCode, string name, DateTimeOffset occurredAt, string vatRate = "23")
    {
        return ApplyAsync(productCode, null, occurredAt, transaction => UpsertProductAsync(transaction, productCode, name, vatRate));
    }

    /// <summary>
    /// Returns <c>true</c> if stock change was successfully saved as most recent.
    /// </summary>
    /// <seealso cref="ApplyAsync"/>
    private Task<bool> ApplyStockAsync(string productCode, string warehouseCode, decimal quantity, DateTimeOffset occurredAt)
    {
        return ApplyAsync(productCode, warehouseCode, occurredAt, transaction => ErpWriter.SetStockAsync(
            transaction, new StockChangedV1(productCode, warehouseCode, quantity), CancellationToken));
    }

    /// <summary>
    /// Inbox, last change and ERP write in a single transaction.
    /// Returns <c>false</c> if the event was skipped as outdated, <c>true</c> otherwise.
    /// </summary>
    private async Task<bool> ApplyAsync(
        string productCode, string? warehouseCode, DateTimeOffset occurredAt, Func<SqlTransaction, Task> write)
    {
        var applied = false;
        await Inbox.ProcessOnceAsync(database.ConnectionString, Guid.NewGuid(), async transaction =>
        {
            applied = await LastChange.TryAdvanceAsync(transaction, productCode, warehouseCode, occurredAt, CancellationToken);
            if (applied)
            {
                await write(transaction);
            }
        }, CancellationToken);
        return applied;
    }

    private static Task UpsertProductAsync(SqlTransaction transaction, string productCode, string name, string vatRate) =>
        ErpWriter.UpsertProductAsync(transaction, new ProductUpsertedV1(productCode, name, 10.00m, vatRate), CancellationToken);

    private async Task<string?> ReadProductNameAsync(string productCode)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        return await connection.QuerySingleOrDefaultAsync<string>(
            "SELECT tw_Nazwa FROM dbo.TW_KART WHERE tw_Symbol = @productCode", new { productCode });
    }

    private async Task<decimal?> ReadStockAsync(string productCode, string warehouseCode)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        return await connection.QuerySingleOrDefaultAsync<decimal?>(
            "SELECT st_Ilosc FROM dbo.MAG_STAN WHERE st_TwSymbol = @productCode AND st_MagSymbol = @warehouseCode",
            new { productCode, warehouseCode });
    }
}