using System.Data;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;
using Xunit.Abstractions;
using Activity = SportsCenterManagement.Domain.Entities.Activity;

namespace SportsCenterManagement.Tests;

/// <summary>Real SQL Server evidence for §19.5, §22.7 and §23.14, on a disposable database.</summary>
[Trait("Category", "SqlServer")]
public sealed partial class SqlServerSpecificationTests : IAsyncLifetime
{
    private readonly string databaseName = "SportsCenterSpecAudit_" + Guid.NewGuid().ToString("N");
    private readonly ITestOutputHelper output;
    private WebApplicationFactory<Program> factory = null!;
    private string connectionString = "";
    private string masterConnectionString = "";
    private string root = "";

    public SqlServerSpecificationTests(ITestOutputHelper output) => this.output = output;

    public async Task InitializeAsync()
    {
        root = FindRoot();
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("SPORTS_AUDIT_SQL")
            ?? "Server=localhost;Integrated Security=true;TrustServerCertificate=true;Connect Timeout=5");
        builder.InitialCatalog = "master";
        masterConnectionString = builder.ConnectionString;
        builder.InitialCatalog = databaseName;
        connectionString = builder.ConnectionString;
        // The fixed baseline has SQLCMD directives and GO batches; only the owned DB name changes.
        var schema = await File.ReadAllTextAsync(Path.Combine(root, "database/ApprovedSchema.sql"));
        schema = schema.Replace("SportsCenterManagement", databaseName, StringComparison.Ordinal);
        schema = Regex.Replace(schema, @"^:.*$", "", RegexOptions.Multiline);
        await ExecuteBatchesAsync(masterConnectionString, schema);
        var patch = await File.ReadAllTextAsync(Path.Combine(root, "database/WorkoutResults.sql"));
        await ExecuteBatchesAsync(connectionString, patch);
        await ExecuteBatchesAsync(connectionString, patch);
        await ExecuteBatchesAsync(connectionString, await File.ReadAllTextAsync(Path.Combine(root, "database/SePayPayments.sql")));
        await ExecuteBatchesAsync(connectionString, @"
IF OBJECT_ID('dbo.Rooms', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Rooms
    (
        RoomId uniqueidentifier NOT NULL CONSTRAINT DF_Rooms_RoomId DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Rooms PRIMARY KEY,
        Code nvarchar(30) NOT NULL,
        Name nvarchar(150) NOT NULL,
        Capacity int NOT NULL CONSTRAINT CK_Rooms_Capacity CHECK (Capacity > 0),
        Description nvarchar(2000) NULL,
        IsActive bit NOT NULL CONSTRAINT DF_Rooms_IsActive DEFAULT (1),
        CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Rooms_CreatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UX_Rooms_Code UNIQUE (Code)
    );
END;
IF COL_LENGTH('dbo.ClassSessions', 'RoomId') IS NULL
BEGIN
    ALTER TABLE dbo.ClassSessions ADD RoomId uniqueidentifier NULL;
    ALTER TABLE dbo.ClassSessions ADD CONSTRAINT FK_Sessions_Room FOREIGN KEY (RoomId) REFERENCES dbo.Rooms(RoomId);
    CREATE INDEX IX_Sessions_Room ON dbo.ClassSessions(RoomId, StartAt, EndAt);
END;
");
        var catalogPatch = await File.ReadAllTextAsync(Path.Combine(root, "database/20261215_ClassRegistrationAndPriority.sql"));
        await ExecuteBatchesAsync(connectionString, catalogPatch);
        await ExecuteBatchesAsync(connectionString, catalogPatch);
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .ConfigureLogging(logging => logging.AddProvider(new AuditLogProvider(output)))
            .UseEnvironment("Development")
                .UseSetting("Api:LegacyResponses", "true")
            .UseSetting("Seed:Enabled", "false")
            .UseSetting("ConnectionStrings:SportsCenterManagement", connectionString)
            .UseSetting("Jwt:Issuer", "sports-center-api")
            .UseSetting("Jwt:Audience", "sports-center-client")
            .UseSetting("Jwt:SigningKey", Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48)))
            .UseSetting("HttpsRedirection:Enabled", "false"));
        output.WriteLine($"Isolated database: {databaseName}");
    }

    [Fact]
    public async Task SqlSchemaRejectsInvalidValuesAndDuplicateCodes()
    {
        await using var sql = new SqlConnection(connectionString);
        await sql.OpenAsync();
        var probes = new (string Query, int[] Codes)[]
        {
            ("INSERT dbo.Plans(PlanId,Code,Name,Price,DurationValue,DurationUnit,BenefitsJson) VALUES(NEWID(),'NEG','Negative',-1,1,'Month','[]')", [547]),
            ("INSERT dbo.Members(MemberId,MemberNumber,FullName,PhoneNumber) VALUES(NEWID(),'NULL',NULL,'0900000001')", [515]),
            ("INSERT dbo.ClassSessions(SessionId,ClassId,StartAt,EndAt,Capacity) VALUES(NEWID(),NEWID(),SYSUTCDATETIME(),DATEADD(hour,1,SYSUTCDATETIME()),1)", [547]),
        };
        foreach (var (query, codes) in probes)
        {
            await using var command = new SqlCommand(query, sql);
            var error = await Assert.ThrowsAsync<SqlException>(() => command.ExecuteNonQueryAsync());
            Assert.Contains(error.Number, codes);
        }
        const string insert = "INSERT dbo.Plans(PlanId,Code,Name,Price,DurationValue,DurationUnit,BenefitsJson) VALUES(NEWID(),'DUP','Duplicate',0,1,'Month','[]')";
        await new SqlCommand(insert, sql).ExecuteNonQueryAsync();
        var duplicate = await Assert.ThrowsAsync<SqlException>(() => new SqlCommand(insert, sql).ExecuteNonQueryAsync());
        Assert.True(duplicate.Number is 2601 or 2627);
        var tables = (int)(await new SqlCommand("SELECT COUNT(*) FROM sys.tables WHERE schema_id=SCHEMA_ID('dbo')", sql).ExecuteScalarAsync())!;
        Assert.True(tables >= 26, $"Expected baseline and WorkoutResults, found {tables} tables.");
    }

    [Fact]
    public async Task RowVersionRejectsLostMemberUpdate()
    {
        var id = Guid.NewGuid();
        await using (var seed = Context())
        {
            seed.Members.Add(Member(id, null, "Original", "0900000011"));
            await seed.SaveChangesAsync();
        }
        await using var first = Context();
        await using var second = Context();
        var a = await first.Members.SingleAsync(x => x.MemberId == id);
        var b = await second.Members.SingleAsync(x => x.MemberId == id);
        a.FullName = "First writer";
        await first.SaveChangesAsync();
        b.FullName = "Lost writer";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        await using var verify = Context();
        Assert.Equal("First writer", (await verify.Members.SingleAsync(x => x.MemberId == id)).FullName);
    }

    [Fact]
    public async Task MemberApiPersistsToRealSqlAndRejectsUnauthorizedRole()
    {
        await TestApiFactory.CreateUserAsync(factory, "sql.manager@example.test", BusinessRoles.CenterManager);
        await TestApiFactory.CreateUserAsync(factory, "sql.member@example.test", BusinessRoles.Member);
        using var manager = await TestApiFactory.ClientForAsync(factory, "sql.manager@example.test", TestApiFactory.Password);
        using var member = await TestApiFactory.ClientForAsync(factory, "sql.member@example.test", TestApiFactory.Password);
        var payload = new { fullName = "SQL Synthetic Member", phoneNumber = "0900000021", email = "sql.created@example.test" };
        var denied = await member.PostAsJsonAsync("/api/v1/members", payload);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var response = await manager.PostAsJsonAsync("/api/v1/members", payload);
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected201, actual{response.StatusCode}: {content}");
        using var json = JsonDocument.Parse(content);
        var id = json.RootElement.GetProperty("memberId").GetGuid();
        await using var db = Context();
        var persisted = await db.Members.SingleAsync(x => x.MemberId == id);
        Assert.Equal(payload.fullName, persisted.FullName);
        Assert.Equal(payload.phoneNumber, persisted.PhoneNumber);
        Assert.False(string.IsNullOrWhiteSpace(persisted.MemberNumber));
        Assert.Single(await db.Members.Where(x => x.PhoneNumber == payload.phoneNumber).ToListAsync());
    }

    [Fact]
    public async Task ConcurrentLastSeatNeverCreatesTwoConfirmedBookings()
    {
        var users = new[] { "sql.book1@example.test", "sql.book2@example.test" };
        var memberIds = new List<Guid>();
        foreach (var email in users)
        {
            var user = await TestApiFactory.CreateUserAsync(factory, email, BusinessRoles.Member);
            var id = await TestApiFactory.CreateMemberAsync(factory, user.Id, "SQL Book " + memberIds.Count);
            memberIds.Add(id);
        }
        var sportId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var planId = Guid.NewGuid();
        await using (var db = Context())
        {
            db.Activities.Add(new Activity { ActivityId=sportId,ActivityType="Sport",Code="SQLSP",Name="SQL Sport" });
            db.Plans.Add(new Plan { PlanId=planId,Code="SQLPL",Name="SQL Plan",Price=100,DurationValue=1,DurationUnit="Month",BenefitsJson="[]" });
            db.Classes.Add(new SportClass { ClassId=classId,SportId=sportId,ClassNumber="SQLCL",ClassName="SQL Class",MaxMembers=1,DurationMinutes=60,Status="Published" });
            db.ClassSessions.Add(new ClassSession { SessionId=sessionId,ClassId=classId,StartAt=DateTime.UtcNow.AddDays(2),EndAt=DateTime.UtcNow.AddDays(2).AddHours(1),Capacity=1,Status="Open" });
            foreach (var id in memberIds)
            {
                var orderId=Guid.NewGuid(); var paymentId=Guid.NewGuid();
                db.Orders.Add(new Order { OrderId=orderId,OrderNumber="SO"+id.ToString("N")[..12],MemberId=id,PlanId=planId,OrderType="Membership",Subtotal=100,Status="PendingPayment" });
                db.Payments.Add(new Payment { PaymentId=paymentId,OrderId=orderId,MemberId=id,PaymentNumber="SP"+id.ToString("N")[..12],Amount=100 });
                db.Memberships.Add(new Membership { MembershipId=Guid.NewGuid(),MembershipNumber="SM"+id.ToString("N")[..12],MemberId=id,PlanId=planId,PaymentId=paymentId,PlanNameAtPurchase="SQL Plan",PriceAtPurchase=100,BenefitsAtPurchaseJson="[{\"type\":\"GroupClass\",\"isUnlimited\":true}]",StartAt=DateTime.UtcNow.AddDays(-1),EndAt=DateTime.UtcNow.AddMonths(1),Status="Active" });
            }
            await db.SaveChangesAsync();
        }
        using var c1=await TestApiFactory.ClientForAsync(factory,users[0],TestApiFactory.Password);
        using var c2=await TestApiFactory.ClientForAsync(factory,users[1],TestApiFactory.Password);
        var gate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<HttpResponseMessage> Send(HttpClient client) { await gate.Task; return await client.PostAsJsonAsync("/api/v1/bookings",new {sessionId}); }
        var tasks=new[]{Send(c1),Send(c2)}; gate.SetResult();
        var results=await Task.WhenAll(tasks);
        foreach(var response in results) output.WriteLine($"Booking {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        Assert.Single(results,x=>x.StatusCode==HttpStatusCode.Created);
        Assert.Single(results,x=>x.StatusCode==HttpStatusCode.Conflict);
        await using var verify=Context();
        Assert.Equal(1,await verify.Bookings.CountAsync(x=>x.SessionId==sessionId && x.Status=="Confirmed"));
    }

    [Fact]
    public async Task MemberPaginationOnTenThousandRowsReturnsBoundedPage()
    {
        await using var sql=new SqlConnection(connectionString); await sql.OpenAsync();
        const string seed="WITH n AS (SELECT TOP(10000) ROW_NUMBER() OVER(ORDER BY (SELECT NULL)) n FROM sys.all_objects a CROSS JOIN sys.all_objects b) INSERT dbo.Members(MemberId,MemberNumber,FullName,PhoneNumber) SELECT NEWID(),CONCAT('PERF',n),CONCAT('Performance Member ',n),CONCAT('08',RIGHT(CONCAT('00000000',n),8)) FROM n";
        await new SqlCommand(seed,sql).ExecuteNonQueryAsync();
        var watch=Stopwatch.StartNew();
        await using var db=Context();
        var rows=await db.Members.AsNoTracking().Where(x=>x.MemberNumber.StartsWith("PERF")).OrderBy(x=>x.FullName).Skip(200).Take(20).ToListAsync();
        var total=await db.Members.CountAsync(x=>x.MemberNumber.StartsWith("PERF")); watch.Stop();
        Assert.Equal(10000,total); Assert.Equal(20,rows.Count);
        output.WriteLine($"SQL pagination 10000 rows: {watch.ElapsedMilliseconds}ms; observational measurement, no specified SLA.");
    }

    private SportsCenterDbContext Context() => new(new DbContextOptionsBuilder<SportsCenterDbContext>().UseSqlServer(connectionString).Options);
    private sealed class AuditLogProvider(ITestOutputHelper output) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new AuditLogger(output);
        public void Dispose() { }
        private sealed class AuditLogger(ITestOutputHelper output) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel level) => level >= LogLevel.Error;
            public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception, Func<TState,Exception?,string> formatter)
            {
                if(level >= LogLevel.Error && exception is not null) output.WriteLine(exception.ToString());
            }
        }
    }
    private static Member Member(Guid id,string? userId,string name,string phone) => new() { MemberId=id,MemberNumber="SQL"+id.ToString("N")[..15],UserId=userId,FullName=name,PhoneNumber=phone,CreatedAt=DateTime.UtcNow };
    private static async Task ExecuteBatchesAsync(string connection,string script)
    {
        await using var sql=new SqlConnection(connection); await sql.OpenAsync();
        foreach(var batch in Regex.Split(script,@"^\s*GO\s*$",RegexOptions.Multiline|RegexOptions.IgnoreCase))
        {
            if(!string.IsNullOrWhiteSpace(batch)) await new SqlCommand(batch,sql){CommandTimeout=60}.ExecuteNonQueryAsync();
        }
    }
    private static string FindRoot()
    {
        for(var p=new DirectoryInfo(AppContext.BaseDirectory);p is not null;p=p.Parent)
            if(File.Exists(Path.Combine(p.FullName,"SportsCenterManagement.sln"))) return p.FullName;
        throw new DirectoryNotFoundException("Repository root not found.");
    }
    public async Task DisposeAsync()
    {
        factory?.Dispose();
        if(!Regex.IsMatch(databaseName,@"^SportsCenterSpecAudit_[a-f0-9]{32}$")) throw new InvalidOperationException("Unsafe cleanup target.");
        await using var sql=new SqlConnection(masterConnectionString); await sql.OpenAsync();
        await new SqlCommand($"IF DB_ID('{databaseName}') IS NOT NULL BEGIN ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]; END",sql){CommandTimeout=30}.ExecuteNonQueryAsync();
    }
}
