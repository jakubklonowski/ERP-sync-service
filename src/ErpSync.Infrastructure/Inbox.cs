using Dapper;

using Microsoft.Data.SqlClient;

namespace ErpSync.Infrastructure;

public static class Inbox
{
    private const int UniqueConstraintViolation = 2627;

    public static async Task<bool> ProcessOnceAsync(
        string connectionString, Guid messageId, Func<SqlTransaction, Task> write, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO dbo.inbox (message_id) VALUES (@messageId);", new { messageId }, transaction, cancellationToken: cancellationToken));
        }
        catch (SqlException exception) when (exception.Number == UniqueConstraintViolation)
        {
            return false;
        }

        await write(transaction);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}