using Dapper;

using ErpSync.Contracts;
using ErpSync.Infrastructure;

using Microsoft.Data.SqlClient;

namespace ErpSync.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class InboxTests(ErpDatabaseFixture database) : IClassFixture<ErpDatabaseFixture>
{
    private const int PrimaryKeyViolation = 2627;

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AC_1_5_Message_processed_twice_takes_effect_once()
    {
        var messageId = Guid.NewGuid();

        var first = await ProcessOnceAsync(messageId, transaction => UpsertProductAsync(transaction, "TWICE", "First"));
        var second = await ProcessOnceAsync(messageId, transaction => UpsertProductAsync(transaction, "TWICE", "Second"));

        Assert.True(first);
        Assert.False(second);
        Assert.Equal("First", await ReadProductNameAsync("TWICE"));
    }

    [Fact]
    public async Task AC_1_5_Same_message_processed_concurrently_takes_effect_once()
    {
        var messageId = Guid.NewGuid();
        var writes = 0;

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => ProcessOnceAsync(messageId, async transaction =>
        {
            Interlocked.Increment(ref writes);
            await UpsertProductAsync(transaction, "PARALLEL", "Name");
            // keeps the transaction open long enough for the other calls to overlap with it
            await Task.Delay(TimeSpan.FromMilliseconds(500), CancellationToken);
        })));

        Assert.Single(results, processed => processed);
        Assert.Equal(1, writes);
        Assert.Equal("Name", await ReadProductNameAsync("PARALLEL"));
    }

    [Fact]
    public async Task Failed_message_changes_nothing_and_can_be_processed_again()
    {
        var messageId = Guid.NewGuid();

        await Assert.ThrowsAsync<PermanentErrorException>(() => ProcessOnceAsync(messageId, async transaction =>
        {
            await UpsertProductAsync(transaction, "RETRY", "First");
            throw new PermanentErrorException("Failed after the write.");
        }));
        Assert.Null(await ReadProductNameAsync("RETRY"));

        Assert.True(await ProcessOnceAsync(messageId, transaction => UpsertProductAsync(transaction, "RETRY", "Second")));
        Assert.Equal("Second", await ReadProductNameAsync("RETRY"));
    }

    [Fact]
    public async Task Duplicate_key_error_from_the_write_is_not_treated_as_a_duplicate_message()
    {
        var exception = await Assert.ThrowsAsync<SqlException>(() => ProcessOnceAsync(Guid.NewGuid(), async transaction =>
            await transaction.Connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO dbo.TW_KART (tw_Symbol, tw_Nazwa, tw_CenaN, tw_StawkaVat)
                VALUES ('SAME', N'First', 1.00, 'A'), ('SAME', N'Second', 1.00, 'A');
                """,
                transaction: transaction,
                cancellationToken: CancellationToken))));

        Assert.Equal(PrimaryKeyViolation, exception.Number);
    }

    private Task<bool> ProcessOnceAsync(Guid messageId, Func<SqlTransaction, Task> write) =>
        Inbox.ProcessOnceAsync(database.ConnectionString, messageId, write, CancellationToken);

    private static Task UpsertProductAsync(SqlTransaction transaction, string productCode, string name) =>
        ErpWriter.UpsertProductAsync(transaction, new ProductUpsertedV1(productCode, name, 10.00m, "23"), CancellationToken);

    private async Task<string?> ReadProductNameAsync(string productCode)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        return await connection.QuerySingleOrDefaultAsync<string>(
            "SELECT tw_Nazwa FROM dbo.TW_KART WHERE tw_Symbol = @productCode", new { productCode });
    }
}