using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public class PendingRegistrationTests
{
    protected virtual WebApplicationFactory<Program> CreateFactory() => TestApiFactory.Create();

    protected static RegisterMemberRequest Request(string email = "pending@example.test", string phone = "0902223333") => new()
    {
        FullName = "Synthetic pending member", Email = email, PhoneNumber = phone,
        Password = TestApiFactory.Password, Gender = "Other", DateOfBirth = new DateOnly(2000, 1, 1),
    };

    protected WebApplicationFactory<Program> WithSender(RecordingEmailSender sender)
        => CreateFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<IEmailSender>(sender)));

    [Fact]
    public async Task RegisterStoresOnlyHashesAndVerifyCreatesUsableAccountAndProfileTogether()
    {
        var sender = new RecordingEmailSender();
        using var factory = WithSender(sender);
        using var client = factory.CreateClient();
        var before = DateTime.UtcNow;
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", Request());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<RegisterMemberResponse>())!;
        Assert.True(body.RequiresEmailVerification);
        Assert.InRange(body.CodeExpiresAt!.Value, before.AddMinutes(10), DateTime.UtcNow.AddMinutes(10));
        var code = RecordingEmailSender.ExtractCode(Assert.Single(sender.Messages).Body);
        string hash;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            Assert.Empty(await db.Users.ToListAsync());
            Assert.Empty(await db.Members.ToListAsync());
            Assert.Empty(await db.UserRoles.ToListAsync());
            Assert.Empty(await db.Messages.ToListAsync());
            var pending = await db.Settings.SingleAsync(x => x.Name.StartsWith("pending_registration:"));
            Assert.True(pending.Name.Length <= 100);
            Assert.DoesNotContain(TestApiFactory.Password, pending.ValueJson, StringComparison.Ordinal);
            var json = JsonNode.Parse(pending.ValueJson)!;
            Assert.NotEqual(code, json["CodeHash"]!.GetValue<string>());
            hash = json["PasswordHash"]!.GetValue<string>();
            Assert.False(string.IsNullOrWhiteSpace(hash));
        }
        var noLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = body.Email, password = TestApiFactory.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, noLogin.StatusCode);
        var verified = await client.PostAsJsonAsync("/api/v1/auth/register/verify", new { email = body.Email, code });
        Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var user = await db.Users.SingleAsync();
            var member = await db.Members.SingleAsync();
            Assert.Equal(hash, user.PasswordHash);
            Assert.Equal(body.UserId, user.Id);
            Assert.Equal(body.MemberId, member.MemberId);
            Assert.Equal(body.MemberNumber, member.MemberNumber);
            Assert.Equal(user.Id, member.UserId);
            Assert.True(user.EmailConfirmed);
            Assert.Equal("Active", user.AccountStatus);
            Assert.Equal("Active", member.Status);
            Assert.Single(await db.UserRoles.ToListAsync());
            Assert.Empty(await db.Settings.Where(x => x.Name.StartsWith("pending_registration:")).ToListAsync());
            Assert.Single(await db.Messages.ToListAsync());
        }
        using var loggedIn = await TestApiFactory.ClientForAsync(factory, body.Email, TestApiFactory.Password);
        var replay = await client.PostAsJsonAsync("/api/v1/auth/register/verify", new { email = body.Email, code });
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        Assert.Contains(RegisterErrorCodes.AlreadyVerified, await replay.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task IncorrectCodeIsCountedAndCannotCreateAnAccountAfterFiveFailures()
    {
        var sender = new RecordingEmailSender();
        using var factory = WithSender(sender);
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        Assert.True((await service.RegisterMemberAsync(Request())).Succeeded);
        var code = RecordingEmailSender.ExtractCode(Assert.Single(sender.Messages).Body);
        var wrong = code == "000000" ? "111111" : "000000";
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var rejected = await service.VerifyRegistrationAsync(new VerifyRegistrationRequest { Email = Request().Email, Code = wrong });
            Assert.Equal(RegisterErrorCodes.CodeInvalid, rejected.ErrorCode);
        }
        var locked = await service.VerifyRegistrationAsync(new VerifyRegistrationRequest { Email = Request().Email, Code = code });
        Assert.Equal(RegisterErrorCodes.TooManyAttempts, locked.ErrorCode);
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Empty(await db.Users.ToListAsync());
        Assert.Empty(await db.Members.ToListAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExpiredPendingRegistrationCannotBeVerifiedOrResent(bool resend)
    {
        var sender = new RecordingEmailSender();
        using var factory = WithSender(sender);
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        Assert.True((await service.RegisterMemberAsync(Request())).Succeeded);
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var setting = await db.Settings.SingleAsync(x => x.Name.StartsWith("pending_registration:"));
        var json = JsonNode.Parse(setting.ValueJson)!;
        json["ExpiresAt"] = DateTime.UtcNow.AddSeconds(-1);
        setting.ValueJson = json.ToJsonString();
        await db.SaveChangesAsync();
        var result = resend ? await service.ResendRegistrationCodeAsync(Request().Email)
            : await service.VerifyRegistrationAsync(new VerifyRegistrationRequest { Email = Request().Email, Code = RecordingEmailSender.ExtractCode(sender.Messages[0].Body) });
        Assert.Equal(RegisterErrorCodes.CodeExpired, result.ErrorCode);
        Assert.Empty(await db.Users.ToListAsync());
        Assert.Empty(await db.Members.ToListAsync());
        Assert.Empty(await db.Settings.Where(x => x.Name.StartsWith("pending_registration:")).ToListAsync());
    }

    [Fact]
    public async Task ResendInvalidatesOldCodeAndPreservesPasswordHash()
    {
        var sender = new RecordingEmailSender();
        using var factory = WithSender(sender);
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        Assert.True((await service.RegisterMemberAsync(Request())).Succeeded);
        var oldCode = RecordingEmailSender.ExtractCode(sender.Messages[0].Body);
        Assert.True((await service.ResendRegistrationCodeAsync(Request().Email)).Succeeded);
        var code = RecordingEmailSender.ExtractCode(sender.Messages[1].Body);
        Assert.NotEqual(oldCode, code);
        var oldResult = await service.VerifyRegistrationAsync(new VerifyRegistrationRequest { Email = Request().Email, Code = oldCode });
        Assert.Equal(RegisterErrorCodes.CodeInvalid, oldResult.ErrorCode);
        var valid = await service.VerifyRegistrationAsync(new VerifyRegistrationRequest { Email = Request().Email, Code = code });
        Assert.True(valid.Succeeded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerificationRechecksConflictingEmailOrPhoneCreatedAfterRegistration(bool phoneConflict)
    {
        var sender = new RecordingEmailSender();
        using var factory = WithSender(sender);
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        Assert.True((await service.RegisterMemberAsync(Request())).Succeeded);
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        db.Members.Add(new Member { MemberId = Guid.NewGuid(), MemberNumber = "CONFLICT", FullName = "Existing member", Email = phoneConflict ? "other@example.test" : Request().Email, PhoneNumber = phoneConflict ? Request().PhoneNumber : "0903334444", Status = "Active" });
        await db.SaveChangesAsync();
        var result = await service.VerifyRegistrationAsync(new VerifyRegistrationRequest { Email = Request().Email, Code = RecordingEmailSender.ExtractCode(sender.Messages[0].Body) });
        Assert.Equal(phoneConflict ? RegisterErrorCodes.PhoneTaken : RegisterErrorCodes.EmailTaken, result.ErrorCode);
        Assert.Empty(await db.Users.ToListAsync());
        Assert.Single(await db.Members.ToListAsync());
        Assert.Single(await db.Settings.Where(x => x.Name.StartsWith("pending_registration:")).ToListAsync());
    }

    [Fact]
    public async Task FailedEmailDeliveryLeavesNoUserMemberOrPendingPassword()
    {
        using var factory = CreateFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<IEmailSender>(new FailedEmailSender())));
        using var scope = factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IAuthService>().RegisterMemberAsync(Request());
        Assert.Equal(RegisterErrorCodes.EmailDeliveryFailed, result.ErrorCode);
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Empty(await db.Users.ToListAsync());
        Assert.Empty(await db.Members.ToListAsync());
        Assert.Empty(await db.Settings.Where(x => x.Name.StartsWith("pending_registration:")).ToListAsync());
    }

    private sealed class FailedEmailSender : IEmailSender
    {
        public Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Synthetic delivery failure.");
    }
}
