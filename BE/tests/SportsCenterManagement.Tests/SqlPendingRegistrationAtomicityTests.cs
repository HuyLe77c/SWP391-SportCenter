using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed partial class SqlPendingRegistrationTests
{
    [Fact]
    public async Task ConcurrentVerificationConsumesOneCodeAndCreatesOneAccount()
    {
        var sender = new RecordingEmailSender();
        using var factory = WithSender(sender);
        using (var registration = factory.Services.CreateScope())
        {
            Assert.True((await registration.ServiceProvider.GetRequiredService<IAuthService>().RegisterMemberAsync(Request())).Succeeded);
        }
        var request = new VerifyRegistrationRequest { Email = Request().Email, Code = RecordingEmailSender.ExtractCode(sender.Messages[0].Body) };
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();
        var results = await Task.WhenAll(
            first.ServiceProvider.GetRequiredService<IAuthService>().VerifyRegistrationAsync(request),
            second.ServiceProvider.GetRequiredService<IAuthService>().VerifyRegistrationAsync(request));
        Assert.Single(results, result => result.Succeeded);
        Assert.Equal(RegisterErrorCodes.AlreadyVerified, Assert.Single(results, result => !result.Succeeded).ErrorCode);
        using var check = factory.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Single(await db.Users.ToListAsync());
        Assert.Single(await db.Members.ToListAsync());
        Assert.Single(await db.UserRoles.ToListAsync());
        Assert.Single(await db.Messages.ToListAsync());
        Assert.Empty(await db.Settings.Where(x => x.Name.StartsWith("pending_registration:")).ToListAsync());
    }

    [Fact]
    public async Task MemberInsertFailureRollsBackUserRoleAndCodeConsumptionAndAllowsRetry()
    {
        var sender = new RecordingEmailSender();
        using var factory = WithSender(sender);
        using (var registration = factory.Services.CreateScope())
        {
            Assert.True((await registration.ServiceProvider.GetRequiredService<IAuthService>().RegisterMemberAsync(Request())).Succeeded);
        }
        using (var setup = factory.Services.CreateScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            // Trigger exists only inside this test's generated disposable database.
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER dbo.FailSyntheticRegistration ON dbo.Members AFTER INSERT AS BEGIN THROW 51000, 'Synthetic member insert failure', 1; END");
        }
        var request = new VerifyRegistrationRequest { Email = Request().Email, Code = RecordingEmailSender.ExtractCode(sender.Messages[0].Body) };
        using (var operation = factory.Services.CreateScope())
        {
            var result = await operation.ServiceProvider.GetRequiredService<IAuthService>().VerifyRegistrationAsync(request);
            Assert.Equal(RegisterErrorCodes.ValidationError, result.ErrorCode);
        }
        using (var verification = factory.Services.CreateScope())
        {
            var db = verification.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            Assert.Empty(await db.Users.ToListAsync());
            Assert.Empty(await db.Members.ToListAsync());
            Assert.Empty(await db.UserRoles.ToListAsync());
            Assert.Empty(await db.Messages.ToListAsync());
            Assert.Single(await db.Settings.Where(x => x.Name.StartsWith("pending_registration:")).ToListAsync());
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER dbo.FailSyntheticRegistration");
        }
        using var retry = factory.Services.CreateScope();
        Assert.True((await retry.ServiceProvider.GetRequiredService<IAuthService>().VerifyRegistrationAsync(request)).Succeeded);
    }
}
