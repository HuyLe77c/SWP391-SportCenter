using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class MembershipPurchaseContractTests
{
    [Fact]
    public async Task SpecPurchaseRouteCreatesPendingPaymentAtServerPriceAndReplaysWithoutActivation()
    {
        using var factory=TestApiFactory.Create();
        var user=await TestApiFactory.CreateUserAsync(factory,"purchase.contract@example.test",BusinessRoles.Member);
        var memberId=await TestApiFactory.CreateMemberAsync(factory,user.Id,"Purchase contract synthetic");var planId=Guid.NewGuid();
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            db.Plans.Add(new Plan{PlanId=planId,Code="PURCHASE-CONTRACT",Name="Purchase contract plan",Price=250000,DurationValue=1,DurationUnit="Month",BenefitsJson="[]"});
            await db.SaveChangesAsync();
        }
        using var client=await TestApiFactory.ClientForAsync(factory,user.Email!,TestApiFactory.Password);
        client.DefaultRequestHeaders.Add("Idempotency-Key","spec-purchase-contract");
        string? first=null;
        for(var i=0;i<2;i++)
        {
            var response=await client.PostAsJsonAsync("/api/v1/memberships/purchase",new{planId,paymentMethod="Cash",price=1,status="Active"});
            Assert.Equal(HttpStatusCode.Created,response.StatusCode);
            var body=await response.Content.ReadAsStringAsync();using var json=JsonDocument.Parse(body);
            Assert.Equal("Pending",json.RootElement.GetProperty("status").GetString());
            Assert.Equal(250000m,json.RootElement.GetProperty("amount").GetDecimal());
            if(first is null)first=body;else Assert.Equal(first,body);
        }
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            Assert.Single(await db.Orders.Where(x=>x.MemberId==memberId).ToListAsync());
            Assert.Single(await db.Payments.Where(x=>x.MemberId==memberId&&x.Status=="Pending").ToListAsync());
            Assert.Empty(await db.Memberships.Where(x=>x.MemberId==memberId).ToListAsync());
        }
    }
}
