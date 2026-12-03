using System.Diagnostics;
using System.Net;
using Microsoft.Data.SqlClient;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Tests;

public sealed partial class SqlServerSpecificationTests
{
    // Explicit local acceptance budget; this is not a production capacity claim.
    [Fact]
    [Trait("Category","Performance")]
    public async Task MemberListApiP95RemainsBelowTwoSecondsOnTenThousandSyntheticRows()
    {
        await using(var sql=new SqlConnection(connectionString))
        {
            await sql.OpenAsync();
            await new SqlCommand("WITH n AS (SELECT TOP(10000) ROW_NUMBER() OVER(ORDER BY (SELECT NULL)) n FROM sys.all_objects a CROSS JOIN sys.all_objects b) INSERT dbo.Members(MemberId,MemberNumber,FullName,PhoneNumber) SELECT NEWID(),CONCAT('APIPERF',n),CONCAT('API Performance ',n),CONCAT('07',RIGHT(CONCAT('00000000',n),8)) FROM n",sql).ExecuteNonQueryAsync();
        }
        await TestApiFactory.CreateUserAsync(factory,"performance.manager@example.test",BusinessRoles.CenterManager);
        using var client=await TestApiFactory.ClientForAsync(factory,"performance.manager@example.test",TestApiFactory.Password);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/v1/members?pageSize=20")).StatusCode);
        var timings=new List<double>();
        for(var i=0;i<20;i++)
        {
            var watch=Stopwatch.StartNew();
            var response=await client.GetAsync($"/api/v1/members?pageSize=20&page={i+1}");
            await response.Content.LoadIntoBufferAsync();watch.Stop();
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);timings.Add(watch.Elapsed.TotalMilliseconds);
        }
        timings.Sort();var p95=timings[18];output.WriteLine($"Members API SQL10000 rows,20 requests, p95={p95:F2}ms, local budget2000ms.");
        Assert.True(p95<2000,$"p95={p95}ms exceeds the declared local budget2000ms.");
    }
}
