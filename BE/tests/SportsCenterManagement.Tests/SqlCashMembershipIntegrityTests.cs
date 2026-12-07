using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

/// <summary>Runs the cash membership integrity contracts against a disposable SQL Server database.</summary>
[Trait("Category", "SqlServer")]
public sealed partial class SqlCashMembershipIntegrityTests : CashMembershipIntegrityTests, IAsyncLifetime
{
    private readonly string databaseName = "SportsCenterCashIntegrity_" + Guid.NewGuid().ToString("N");
    private string connectionString = "";
    private string masterConnectionString = "";

    public async Task InitializeAsync()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("SPORTS_AUDIT_SQL")
            ?? "Server=localhost;Integrated Security=true;TrustServerCertificate=true;Connect Timeout=5");
        connection.InitialCatalog = "master";
        masterConnectionString = connection.ConnectionString;
        connection.InitialCatalog = databaseName;
        connectionString = connection.ConnectionString;
        await using var db = new SportsCenterDbContext(
            new DbContextOptionsBuilder<SportsCenterDbContext>().UseSqlServer(connectionString).Options);
        await db.Database.MigrateAsync();
    }

    protected override WebApplicationFactory<Program> CreateFactory()
        => TestApiFactory.Create().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<SportsCenterDbContext>>();
            services.RemoveAll<DbContextOptions<SportsCenterDbContext>>();
            services.AddDbContext<SportsCenterDbContext>(options => options.UseSqlServer(connectionString));
        }));

    public async Task DisposeAsync()
    {
        // The name is generated locally, never taken from a configured database name.
        await using var sql = new SqlConnection(masterConnectionString);
        await sql.OpenAsync();
        await using var command = new SqlCommand($"""
            IF DB_ID(N'{databaseName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{databaseName}];
            END
            """, sql);
        await command.ExecuteNonQueryAsync();
    }
}
