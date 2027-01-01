using Microsoft.Data.SqlClient;

namespace ErpSync.Infrastructure;

public static class Inbox
{
    public static Task<bool> ProcessOnceAsync(
        string connectionString, Guid messageId, Func<SqlTransaction, Task> write, CancellationToken cancellationToken) =>
        Task.FromResult(false);
}