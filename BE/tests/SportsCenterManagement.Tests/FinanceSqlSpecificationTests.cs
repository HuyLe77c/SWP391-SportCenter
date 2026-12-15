using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

[Trait("Category", "SqlServer")]
public sealed class FinanceSqlSpecificationTests : IAsyncLifetime
{
    private readonly string databaseName = "SportsCenterFinanceAudit_" + Guid.NewGuid().ToString("N");
    private string connectionString = "";
    private string master = "";

    public async Task InitializeAsync()
    {
        var cs = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("SPORTS_AUDIT_SQL")
            ?? "Server=localhost;Integrated Security=true;TrustServerCertificate=true;Connect Timeout=5");
        cs.InitialCatalog = "master";
        master = cs.ConnectionString;
        cs.InitialCatalog = databaseName;
        connectionString = cs.ConnectionString;
        var root = FindRoot();
        var schema = await File.ReadAllTextAsync(Path.Combine(root, "database/ApprovedSchema.sql"));
        schema = schema.Replace("SportsCenterManagement", databaseName, StringComparison.Ordinal);
        await ExecuteBatchesAsync(master, Regex.Replace(schema, @"^:.*$", "", RegexOptions.Multiline));
        var catalogPatch = await File.ReadAllTextAsync(Path.Combine(root, "database/20261215_ClassRegistrationAndPriority.sql"));
        await ExecuteBatchesAsync(connectionString, catalogPatch);
        await ExecuteBatchesAsync(connectionString, catalogPatch);
        // The additive patch is deliberately absent during the RED reproduction.
        var patch = Path.Combine(root, "database/NotificationIdempotency.sql");
        if (File.Exists(patch))
        {
            var text = await File.ReadAllTextAsync(patch);
            await ExecuteBatchesAsync(connectionString, text);
            await ExecuteBatchesAsync(connectionString, text);
        }
    }

    [Fact]
    public async Task ConcurrentNotificationProducersPersistOneEventAndDoNotHideForeignKeyErrors()
    {
        await using (var seed = Context())
        {
            seed.Users.Add(new ApplicationUser { Id = "sql-notify-a", UserName = "sql-notify@example.test", Email = "sql-notify@example.test", AccountStatus = "Active" });
            await seed.SaveChangesAsync();
        }
        var barrier = new BothReadsBeforeWrites();
        await using var a = Context(barrier);
        await using var b = Context(barrier);
        var first = new NotificationPublisher(a, NullLogger<NotificationPublisher>.Instance);
        var second = new NotificationPublisher(b, NullLogger<NotificationPublisher>.Instance);
        var eventId = Guid.NewGuid();
        var results = await Task.WhenAll(
            first.PublishAsync("sql-notify-a", "NOTI-005", "Booking", "Booking confirmed", "Booking", eventId),
            second.PublishAsync("sql-notify-a", "NOTI-005", "Booking", "Booking confirmed", "Booking", eventId));
        Assert.Single(results, value => value);
        Assert.Single(results, value => !value);
        await using (var verify = Context())
        {
            Assert.Equal(1, await verify.Messages.CountAsync(x => x.RecipientUserId == "sql-notify-a" && x.RelatedId == eventId));
        }
        // A losing context must remain usable; a different event is not a duplicate.
        Assert.True(await second.PublishAsync("sql-notify-a", "NOTI-005", "Another booking", "Different event", "Booking", Guid.NewGuid()));
        await using var invalid = Context();
        var invalidPublisher = new NotificationPublisher(invalid, NullLogger<NotificationPublisher>.Instance);
        var foreignKey = await Assert.ThrowsAsync<DbUpdateException>(() => invalidPublisher.PublishAsync(
            "missing-user", "NOTI-005", "Invalid recipient", "Must fail FK", "Booking", Guid.NewGuid()));
        Assert.Equal(547, Assert.IsType<SqlException>(foreignKey.InnerException).Number);
    }

    private SportsCenterDbContext Context(DbCommandInterceptor? interceptor = null)
    {
        var options = new DbContextOptionsBuilder<SportsCenterDbContext>().UseSqlServer(connectionString);
        if (interceptor is not null) options.AddInterceptors(interceptor);
        return new SportsCenterDbContext(options.Options);
    }

    private sealed class BothReadsBeforeWrites : DbCommandInterceptor
    {
        private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int reads;
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("EXISTS", StringComparison.Ordinal)
                && command.CommandText.Contains("[Messages]", StringComparison.Ordinal))
            {
                var current = Interlocked.Increment(ref reads);
                if (current == 2) ready.TrySetResult();
                if (current <= 2) await ready.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }

    private static async Task ExecuteBatchesAsync(string connectionString, string script)
    {
        await using var sql = new SqlConnection(connectionString);
        await sql.OpenAsync();
        foreach (var batch in Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
            if (!string.IsNullOrWhiteSpace(batch)) await new SqlCommand(batch, sql) { CommandTimeout = 60 }.ExecuteNonQueryAsync();
    }

    private static string FindRoot()
    {
        for (var p = new DirectoryInfo(AppContext.BaseDirectory); p is not null; p = p.Parent)
            if (File.Exists(Path.Combine(p.FullName, "SportsCenterManagement.sln"))) return p.FullName;
        throw new DirectoryNotFoundException("Repository root not found.");
    }

    public async Task DisposeAsync()
    {
        if (!Regex.IsMatch(databaseName, @"^SportsCenterFinanceAudit_[a-f0-9]{32}$"))
            throw new InvalidOperationException("Unsafe cleanup target.");
        await using var sql = new SqlConnection(master);
        await sql.OpenAsync();
        await new SqlCommand($"IF DB_ID('{databaseName}') IS NOT NULL BEGIN ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]; END", sql) { CommandTimeout = 30 }.ExecuteNonQueryAsync();
    }
}
