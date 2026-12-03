using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class PeopleSpecificationTests
{
    // Requirement S00614, §5.9: JWT must include sub, jti, exp, iat.
    [Fact]
    public async Task LoginTokenContainsRequiredIssuedAtClaim()
    {
        await using var factory = TestApiFactory.Create();
        const string email = "spec_iat@example.test";
        var user = await TestApiFactory.CreateUserAsync(factory, email, BusinessRoles.Member);
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = email, password = TestApiFactory.Password });
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var token = new JwtSecurityTokenHandler().ReadJwtToken(body.RootElement.GetProperty("accessToken").GetString());
        Assert.Equal(user.Id, token.Subject);
        Assert.False(string.IsNullOrWhiteSpace(token.Id));
        Assert.True(token.Payload.ContainsKey(JwtRegisteredClaimNames.Exp));
        Assert.True(token.Payload.TryGetValue(JwtRegisteredClaimNames.Iat, out var issuedAt), "§5.9 requires an iat claim on the issued access token.");
        var issuedAtSeconds = Convert.ToInt64(issuedAt, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(issuedAtSeconds, DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeSeconds(), DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        Assert.True(issuedAtSeconds < new DateTimeOffset(token.ValidTo).ToUnixTimeSeconds());
    }

    // Requirements S00668, S00678, §6.3: one account may link to one Member profile.
    [Fact]
    public async Task ProvisionAccountRejectsUserLinkedToAnotherMemberWithoutChangingProfiles()
    {
        await using var factory = TestApiFactory.Create();
        var user = await TestApiFactory.CreateUserAsync(factory, "spec_existing_link@example.test", BusinessRoles.Member);
        var linkedId = await TestApiFactory.CreateMemberAsync(factory, user.Id, "Synthetic Linked Member");
        var secondId = Guid.Parse("00000006-0000-0000-0000-000000000002");
        using (var seed = factory.Services.CreateScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            db.Members.Add(new Member
            {
                MemberId = secondId, MemberNumber = "SPEC-UNLINKED-02", FullName = "Synthetic Unlinked Member",
                PhoneNumber = "0900000002", Email = user.Email, Status = "Active", CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        using (var operation = factory.Services.CreateScope())
        {
            var service = operation.ServiceProvider.GetRequiredService<IMemberService>();
            var result = await service.ProvisionAccountAsync(secondId, new MemberActor("spec-manager", true, true), null);
            Assert.False(result.Succeeded, "An email lookup must not bind the same Identity account to a second Member.");
            Assert.Equal(MemberErrorCodes.AlreadyExists, result.ErrorCode);
        }

        using var check = factory.Services.CreateScope();
        var actual = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Null((await actual.Members.SingleAsync(m => m.MemberId == secondId)).UserId);
        Assert.Equal(user.Id, (await actual.Members.SingleAsync(m => m.MemberId == linkedId)).UserId);
        Assert.Equal(1, await actual.Members.CountAsync(m => m.UserId == user.Id));
        Assert.False(await actual.ChangeHistory.AnyAsync(a => a.RecordId == secondId && a.Action == "ProvisionMemberAccount"));
    }
}
