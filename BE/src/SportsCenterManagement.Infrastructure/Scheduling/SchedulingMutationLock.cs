using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Scheduling;

/// <summary>
/// The single centre has one shared calendar. Serialize calendar mutations across API
/// processes before reading member, coach, capacity or allowance state. The connection
/// stays open until the session-owned SQL lock is released, including early return paths.
/// </summary>
internal sealed class SchedulingMutationLock(SportsCenterDbContext db, bool acquired) : IAsyncDisposable
{
    private const string Resource = "SportsCenter:SchedulingMutations:v1";

    public static async Task<SchedulingMutationLock> AcquireAsync(SportsCenterDbContext db, CancellationToken cancellationToken)
    {
        if (!db.Database.IsSqlServer()) return new SchedulingMutationLock(db, false);
        await db.Database.OpenConnectionAsync(cancellationToken);
        var handle = new SchedulingMutationLock(db, true);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = "DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=@resource,@LockMode='Exclusive',@LockOwner='Session',@LockTimeout=30000; SELECT @r;";
            var parameter = command.CreateParameter(); parameter.ParameterName = "@resource"; parameter.Value = Resource;
            command.Parameters.Add(parameter);
            command.CommandTimeout = 35;
            var result = (int)(await command.ExecuteScalarAsync(cancellationToken))!;
            if (result < 0) throw new TimeoutException("The scheduling calendar is busy. Retry the request.");
            return handle;
        }
        catch
        {
            await handle.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!acquired) return;
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = "EXEC sys.sp_releaseapplock @Resource=@resource,@LockOwner='Session';";
            command.CommandTimeout = 10;
            var parameter = command.CreateParameter(); parameter.ParameterName = "@resource"; parameter.Value = Resource;
            command.Parameters.Add(parameter);
            // Cleanup must run even when the caller's request token was cancelled.
            await command.ExecuteNonQueryAsync(CancellationToken.None);
        }
        catch
        {
            if (db.Database.GetDbConnection() is SqlConnection sql) SqlConnection.ClearPool(sql);
            throw;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
