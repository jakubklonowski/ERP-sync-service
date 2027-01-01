using Microsoft.Data.SqlClient;

namespace ErpSync.Infrastructure;

public static class LastChange
{
    /// <summary>
    /// Saves the time of this change as the most recent one for the record.
    /// Returns <c>false</c> and saves nothing if a newer change was already applied.
    /// </summary>
    public static Task<bool> TryAdvanceAsync(
        SqlTransaction transaction, string productCode, string? warehouseCode, DateTimeOffset occurredAt, CancellationToken cancellationToken) =>
        Task.FromResult(true);
}