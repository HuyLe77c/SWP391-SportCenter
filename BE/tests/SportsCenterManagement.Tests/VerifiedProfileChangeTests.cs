using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class VerifiedProfileChangeTests
{
    [Theory]
    [InlineData("correct")]
    [InlineData("expired")]
    [InlineData("attempts")]
    public async Task VerifiedEmailCodeControlsSingleUseProfileChange(string mode)
    {
        var mailbox=new Mailbox();
        using var factory=TestApiFactory.Create().WithWebHostBuilder(b=>b.UseSetting("RateLimiting:RecoveryPermitLimit","100").ConfigureServices(s=>{s.RemoveAll<IEmailSender>();s.AddSingleton<IEmailSender>(mailbox);}));
        var user=await TestApiFactory.CreateUserAsync(factory,"profile.owner@example.test",BusinessRoles.Member);
        var id=await TestApiFactory.CreateMemberAsync(factory,user.Id,"Original synthetic name");
        using var client=await TestApiFactory.ClientForAsync(factory,user.Email!,TestApiFactory.Password);
        var request=await client.PostAsJsonAsync("/api/v1/members/me/profile-change/request",new {email="contact.changed@example.test",phoneNumber="0901234568",fullName="Verified synthetic name",dateOfBirth="2000-01-02"});
        Assert.Equal(HttpStatusCode.Accepted,request.StatusCode);
        Assert.Equal(user.Email,mailbox.Recipient);
        var code=Regex.Match(mailbox.Body!,@"Code: (\d{6})").Groups[1].Value;Assert.Equal(6,code.Length);
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var member=await db.Members.SingleAsync(x=>x.MemberId==id);Assert.Equal("Original synthetic name",member.FullName);
            var pending=await db.Settings.SingleAsync(x=>x.Name.StartsWith("profile-change:"));
            Assert.DoesNotContain(code,pending.ValueJson,StringComparison.Ordinal);
            if(mode=="expired")
            {
                var json=JsonNode.Parse(pending.ValueJson)!;json["expiresAt"]=DateTime.UtcNow.AddMinutes(-1);pending.ValueJson=json.ToJsonString();await db.SaveChangesAsync();
            }
        }
        if(mode=="attempts")for(var i=0;i<5;i++){var attempt=await client.PostAsJsonAsync("/api/v1/members/me/profile-change/confirm",new {code="invalid"});Assert.Contains(attempt.StatusCode,new[]{HttpStatusCode.UnprocessableEntity,HttpStatusCode.TooManyRequests});}
        var confirmed=await client.PostAsJsonAsync("/api/v1/members/me/profile-change/confirm",new {code});
        Assert.Equal(mode=="correct"?HttpStatusCode.NoContent:HttpStatusCode.UnprocessableEntity,confirmed.StatusCode);
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();var member=await db.Members.SingleAsync(x=>x.MemberId==id);
            Assert.Equal(mode=="correct"?"Verified synthetic name":"Original synthetic name",member.FullName);
            if(mode=="correct")
            {
                Assert.Equal("contact.changed@example.test",member.Email);Assert.Equal("0901234568",member.PhoneNumber);
                Assert.Equal(new DateOnly(2000,1,2),member.DateOfBirth);
                Assert.Single(await db.ChangeHistory.Where(x=>x.RecordId==id&&x.Action=="VerifyMemberProfileChange").ToListAsync());
                Assert.Empty(await db.Settings.Where(x=>x.Name.StartsWith("profile-change:")).ToListAsync());
                var updatedUser=await db.Users.SingleAsync(x=>x.Id==user.Id);
                Assert.Equal("contact.changed@example.test",updatedUser.Email);
                Assert.Equal("contact.changed@example.test",updatedUser.UserName);
                Assert.Equal("0901234568",updatedUser.PhoneNumber);
                Assert.True(updatedUser.EmailConfirmed);
            }
        }
        Assert.Equal(HttpStatusCode.UnprocessableEntity,(await client.PostAsJsonAsync("/api/v1/members/me/profile-change/confirm",new{code})).StatusCode);
    }

    private sealed class Mailbox : IEmailSender
    {
        public string? Recipient{get;private set;}
        public string? Body{get;private set;}
        public Task SendAsync(string recipient,string subject,string body,CancellationToken cancellationToken=default)
        {Recipient=recipient;Body=body;return Task.CompletedTask;}
    }
}
