using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class PeopleReadinessTests
{
    // §6.4 S00703/S00704: date-created and current membership filters.
    [Theory]
    [InlineData("createdFrom=2026-01-02T00:00:00Z&createdTo=2026-01-03T00:00:00Z", 1)]
    [InlineData("hasCurrentMembership=true", 1)]
    [InlineData("hasCurrentMembership=false", 2)]
    [InlineData("", 3)]
    public async Task MemberSearchAppliesDateAndCurrentMembershipFilters(string query, int expectedCount)
    {
        await using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "spec_filter_manager@example.test", BusinessRoles.CenterManager);
        Guid expectedId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var members = Enumerable.Range(1, 3).Select(i => new Member
            {
                MemberId = Guid.NewGuid(), MemberNumber = $"SPEC-FILTER-{i}", FullName = $"Synthetic Filter {i}",
                PhoneNumber = $"090000000{i}", Status = "Active", CreatedAt = new DateTime(2026, 1, i, 0, 0, 0, DateTimeKind.Utc),
            }).ToArray();
            expectedId = members[1].MemberId;
            db.Members.AddRange(members);
            db.Memberships.Add(new Membership
            {
                MembershipId = Guid.NewGuid(), MembershipNumber = "SPEC-FILTER-CURRENT", MemberId = expectedId,
                PlanId = Guid.NewGuid(), PlanNameAtPurchase = "Synthetic", BenefitsAtPurchaseJson = "[]",
                Status = "Active", StartAt = DateTime.UtcNow.AddDays(-1), EndAt = DateTime.UtcNow.AddDays(1), CreatedAt = DateTime.UtcNow,
            });
            db.Memberships.Add(new Membership
            {
                MembershipId = Guid.NewGuid(), MembershipNumber = "SPEC-FILTER-EXPIRED", MemberId = members[0].MemberId,
                PlanId = Guid.NewGuid(), PlanNameAtPurchase = "Synthetic", BenefitsAtPurchaseJson = "[]",
                Status = "Active", StartAt = DateTime.UtcNow.AddDays(-2), EndAt = DateTime.UtcNow.AddDays(-1), CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }
        using var client = await TestApiFactory.ClientForAsync(factory, "spec_filter_manager@example.test", TestApiFactory.Password);
        var response = await client.GetAsync($"/api/v1/members?{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expectedCount, body.RootElement.GetProperty("totalCount").GetInt32());
        var ids = body.RootElement.GetProperty("items").EnumerateArray().Select(m => m.GetProperty("memberId").GetGuid()).ToArray();
        Assert.Equal(expectedCount, ids.Length);
        if (expectedCount == 1) Assert.Equal(expectedId, Assert.Single(ids));
        else if (expectedCount == 2) Assert.DoesNotContain(expectedId, ids);
        else Assert.Contains(expectedId, ids);
    }

    // §8.9 S00997/S00998: configured duration/count must govern approved pauses.
    [Fact]
    public async Task PauseHonorsConfiguredDurationWithoutChangingMembership()
    {
        await using var factory = TestApiFactory.Create();
        var id = await SeedPauseAsync(factory, "{\"maxPauseDays\":1,\"maxPausesPerMembership\":2}");
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IMembershipService>();
        var result = await service.PauseAsync(id, Request(2), "spec-manager", null);
        Assert.False(result.Succeeded);
        Assert.Equal(MembershipErrorCodes.ValidationError, result.ErrorCode);
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal("Active", (await db.Memberships.AsNoTracking().SingleAsync()).Status);
        Assert.False(await db.ChangeHistory.AnyAsync(a => a.Action == "PauseMembership"));
    }

    [Fact]
    public async Task PauseCountSurvivesResumeAndRejectsSecondPauseAtConfiguredLimit()
    {
        await using var factory = TestApiFactory.Create();
        var id = await SeedPauseAsync(factory, "{\"maxPauseDays\":5,\"maxPausesPerMembership\":1}");
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IMembershipService>();
        Assert.True((await service.PauseAsync(id, Request(1), "spec-manager", null)).Succeeded);
        Assert.True((await service.ResumeAsync(id, "spec-manager", null)).Succeeded);
        var second = await service.PauseAsync(id, Request(1), "spec-manager", null);
        Assert.False(second.Succeeded);
        Assert.Equal(MembershipErrorCodes.ValidationError, second.ErrorCode);
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal("Active", (await db.Memberships.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(1, await db.ChangeHistory.CountAsync(a => a.Action == "PauseMembership"));
        Assert.Equal(1, await db.ChangeHistory.CountAsync(a => a.Action == "ResumeMembership"));
        var audit = await db.ChangeHistory.AsNoTracking().SingleAsync(a => a.Action == "PauseMembership");
        Assert.Equal("Synthetic travel", audit.Reason);
        Assert.Equal("spec-manager", audit.UserId);
        using var pause = JsonDocument.Parse(audit.AfterJson!);
        Assert.Equal("Suspended", pause.RootElement.GetProperty("status").GetString());
        Assert.True(pause.RootElement.GetProperty("pauseStartAt").GetDateTime() < pause.RootElement.GetProperty("pauseEndAt").GetDateTime());
        Assert.NotEqual(default, audit.CreatedAt);
    }

    [Theory]
    [InlineData("createdFrom=2026-01-03T00:00:00Z&createdTo=2026-01-02T00:00:00Z")]
    [InlineData("createdFrom=2026-01-02T00:00:00Z&createdTo=2026-01-02T00:00:00Z")]
    public async Task MemberSearchRejectsReversedOrEmptyCreatedInterval(string query)
    {
        await using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "spec_invalid_filter@example.test", BusinessRoles.CenterManager);
        using var client = await TestApiFactory.ClientForAsync(factory, "spec_invalid_filter@example.test", TestApiFactory.Password);
        var response = await client.GetAsync($"/api/v1/members?{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{\"maxPauseDays\":\"bad\",\"maxPausesPerMembership\":-1}")]
    public async Task MalformedPolicyShapeUsesDocumentedDefaultWithoutServerError(string json)
    {
        await using var factory = TestApiFactory.Create();
        var id = await SeedPauseAsync(factory, json);
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IMembershipService>();
        Assert.True((await service.PauseAsync(id, Request(1), "spec-manager", null)).Succeeded);
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal("Suspended", (await db.Memberships.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(1, await db.ChangeHistory.CountAsync(a => a.Action == "PauseMembership"));
    }

    private static PauseMembershipRequest Request(int days)
    {
        var start = DateTime.UtcNow.AddMinutes(1);
        return new PauseMembershipRequest { PauseStartAt = start, PauseEndAt = start.AddDays(days), Reason = "Synthetic travel" };
    }

    private static async Task<Guid> SeedPauseAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, string policy)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var id = Guid.NewGuid();
        db.Settings.Add(new Setting { Name = "membershipPolicy", ValueJson = policy, UpdatedAt = DateTime.UtcNow });
        db.Memberships.Add(new Membership
        {
            MembershipId = id, MembershipNumber = "SPEC-PAUSE-TERM", MemberId = Guid.NewGuid(), PlanId = Guid.NewGuid(),
            PlanNameAtPurchase = "Synthetic", BenefitsAtPurchaseJson = "[]", Status = "Active",
            StartAt = DateTime.UtcNow.AddDays(-1), EndAt = DateTime.UtcNow.AddMonths(1), CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        return id;
    }
}
