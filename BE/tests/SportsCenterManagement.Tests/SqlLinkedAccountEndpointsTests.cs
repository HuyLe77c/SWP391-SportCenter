using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

/// <summary>Runs the account regression contracts against a disposable SQL Server database.</summary>
[Trait("Category", "SqlServer")]
public sealed partial class SqlLinkedAccountEndpointsTests : LinkedAccountEndpointsTests, IAsyncLifetime
{
    private readonly string databaseName = "SportsCenterLinkedAccounts_" + Guid.NewGuid().ToString("N");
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

    [Fact]
    public async Task ContactConcurrencyFailureRollsBackBothProfileAndAccount()
    {
        using var factory = CreateFactory();
        var user = await TestApiFactory.CreateUserAsync(factory, "original@example.test", "Member");
        var memberId = await TestApiFactory.CreateMemberAsync(factory, user.Id, "Original profile");
        using var operation = factory.Services.CreateScope();
        var db = operation.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        await db.Members.SingleAsync(x => x.MemberId == memberId);
        await db.Users.SingleAsync(x => x.Id == user.Id);
        using (var concurrent = factory.Services.CreateScope())
        {
            var manager = concurrent.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var changedUser = (await manager.FindByIdAsync(user.Id))!;
            changedUser.PhoneNumber = "0903334444";
            Assert.True((await manager.UpdateAsync(changedUser)).Succeeded);
        }

        var service = operation.ServiceProvider.GetRequiredService<IMemberService>();
        var result = await service.UpdateAsync(memberId,
            new UpdateMemberRequest { FullName = "Should roll back", Email = "new@example.test", PhoneNumber = "0902223333" },
            new MemberActor("synthetic-manager", true, true), null);
        Assert.Equal(MemberErrorCodes.ConcurrencyConflict, result.ErrorCode);
        using var check = factory.Services.CreateScope();
        var actual = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal("Original profile", (await actual.Members.SingleAsync()).FullName);
        Assert.Equal("0901234567", (await actual.Members.SingleAsync()).PhoneNumber);
        var persistedUser = await actual.Users.SingleAsync();
        Assert.Equal("original@example.test", persistedUser.Email);
        Assert.Equal("original@example.test", persistedUser.UserName);
        Assert.Equal("0903334444", persistedUser.PhoneNumber);
    }

    [Fact]
    public async Task RoomsMigrationEnforcesUniqueCodeAndPositiveCapacity()
    {
        await using var db = new SportsCenterDbContext(
            new DbContextOptionsBuilder<SportsCenterDbContext>().UseSqlServer(connectionString).Options);
        var room = new Room { Code = "ROOM-SQL-01", Name = "SQL training room", Capacity = 20 };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        Assert.NotEqual(Guid.Empty, room.RoomId);
        Assert.NotEqual(default, room.CreatedAt);
        Assert.True(room.IsActive);
        await using var sql = new SqlConnection(connectionString);
        await sql.OpenAsync();
        await using var duplicate = new SqlCommand("INSERT dbo.Rooms(Code,Name,Capacity) VALUES(N'ROOM-SQL-01',N'Duplicate',10)", sql);
        var duplicateError = await Assert.ThrowsAsync<SqlException>(() => duplicate.ExecuteNonQueryAsync());
        Assert.True(duplicateError.Number is 2601 or 2627);
        await using var invalid = new SqlCommand("INSERT dbo.Rooms(Code,Name,Capacity) VALUES(N'ROOM-INVALID',N'Invalid',0)", sql);
        var capacityError = await Assert.ThrowsAsync<SqlException>(() => invalid.ExecuteNonQueryAsync());
        Assert.Equal(547, capacityError.Number);
        Assert.Equal(1, await db.Rooms.CountAsync());
    }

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
