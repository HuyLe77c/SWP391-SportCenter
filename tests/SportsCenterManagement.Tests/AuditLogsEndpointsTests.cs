using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Audit;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class AuditLogsEndpointsTests
{
    [Fact]
    public async Task AuditLogIsPagedNewestFirstFilteredAndManagerOnly()
    {
        using var factory = TestApiFactory.Create();
        var manager = await TestApiFactory.CreateUserAsync(
            factory,
            "audit-manager@example.test",
            "CenterManager");
        await TestApiFactory.CreateUserAsync(factory, "audit-member@example.test", "Member");
        var memberRecordId = Guid.NewGuid();
        await AddChangesAsync(factory, manager.Id, memberRecordId);

        using var managerClient = await TestApiFactory.ClientForAsync(
            factory,
            "audit-manager@example.test",
            TestApiFactory.Password);
        using var memberClient = await TestApiFactory.ClientForAsync(
            factory,
            "audit-member@example.test",
            TestApiFactory.Password);
        using var anonymous = factory.CreateClient();

        var page = await managerClient.GetFromJsonAsync<AuditLogPageResponse>(
            "/api/v1/audit-logs?page=1&pageSize=1");
        var filtered = await managerClient.GetFromJsonAsync<AuditLogPageResponse>(
            $"/api/v1/audit-logs?recordType=Member&recordId={memberRecordId}");
        var searched = await managerClient.GetFromJsonAsync<AuditLogPageResponse>(
            "/api/v1/audit-logs?search=Front%20desk");
        var memberAttempt = await memberClient.GetAsync("/api/v1/audit-logs");
        var anonymousAttempt = await anonymous.GetAsync("/api/v1/audit-logs");
        var reversedRange = await managerClient.GetAsync(
            "/api/v1/audit-logs?from=2026-12-02T00:00:00Z&to=2026-12-01T00:00:00Z");

        Assert.NotNull(page);
        Assert.Equal(2, page!.TotalCount);
        Assert.Equal(2, page.TotalPages);
        Assert.Single(page.Items);
        Assert.Equal("LockUser", page.Items[0].Action);
        Assert.Equal("audit-manager@example.test", page.Items[0].ActorEmail);

        Assert.NotNull(filtered);
        Assert.Equal(1, filtered!.TotalCount);
        Assert.All(filtered.Items, item => Assert.Equal(memberRecordId, item.RecordId));

        Assert.NotNull(searched);
        Assert.Single(searched!.Items);
        Assert.Equal("CreateMember", searched.Items[0].Action);

        Assert.Equal(HttpStatusCode.Forbidden, memberAttempt.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousAttempt.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reversedRange.StatusCode);
    }

    private static async Task AddChangesAsync(
        WebApplicationFactory<Program> factory,
        string actorUserId,
        Guid memberRecordId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var now = DateTime.UtcNow;
        db.ChangeHistory.AddRange(
            new ChangeRecord
            {
                ChangeId = Guid.NewGuid(),
                UserId = actorUserId,
                Action = "CreateMember",
                RecordType = "Member",
                RecordId = memberRecordId,
                Reason = "Front desk sign-up",
                CreatedAt = now.AddMinutes(-5),
            },
            new ChangeRecord
            {
                ChangeId = Guid.NewGuid(),
                UserId = actorUserId,
                Action = "LockUser",
                RecordType = "User",
                RecordId = Guid.NewGuid(),
                Reason = "Security review",
                CreatedAt = now,
            });
        await db.SaveChangesAsync();
    }
}
