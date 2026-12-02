using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Reports;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class ReportsEndpointsTests
{
    [Fact]
    public async Task ReportsAreManagerOnlyExceptTheCoachsOwnReport()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "report-manager@example.test", "CenterManager");
        await TestApiFactory.CreateUserAsync(factory, "report-member@example.test", "Member");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, "report-coach@example.test", "Coach");
        await AddEmployeeAsync(factory, coachUser.Id, "Coach One");

        using var manager = await TestApiFactory.ClientForAsync(
            factory,
            "report-manager@example.test",
            TestApiFactory.Password);
        using var member = await TestApiFactory.ClientForAsync(
            factory,
            "report-member@example.test",
            TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(
            factory,
            "report-coach@example.test",
            TestApiFactory.Password);

        var dashboard = await manager.GetFromJsonAsync<DashboardResponse>("/api/v1/reports/dashboard");
        var revenue = await manager.GetFromJsonAsync<RevenueReportResponse>(
            "/api/v1/reports/revenue?from=2026-11-01&to=2026-11-30");
        var memberDashboard = await member.GetAsync("/api/v1/reports/dashboard");
        var memberRevenue = await member.GetAsync("/api/v1/reports/revenue");
        var coachReport = await coach.GetFromJsonAsync<CoachReportResponse>("/api/v1/reports/coaches");
        var coachRevenue = await coach.GetAsync("/api/v1/reports/revenue");

        Assert.NotNull(dashboard);
        Assert.NotNull(revenue);
        Assert.Equal(new DateOnly(2026, 11, 1), revenue.From);
        Assert.Equal(new DateOnly(2026, 11, 30), revenue.To);
        Assert.Equal(0m, revenue.CollectedAmount);
        Assert.Equal(HttpStatusCode.Forbidden, memberDashboard.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, memberRevenue.StatusCode);
        Assert.NotNull(coachReport);
        Assert.Equal(1, coachReport.ActiveCoachCount);
        Assert.Equal(HttpStatusCode.Forbidden, coachRevenue.StatusCode);
    }

    private static async Task AddEmployeeAsync(
        WebApplicationFactory<Program> factory,
        string userId,
        string fullName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        db.Employees.Add(new Employee
        {
            EmployeeId = Guid.NewGuid(),
            EmployeeNumber = $"EMP-{Guid.NewGuid():N}"[..15].ToUpperInvariant(),
            UserId = userId,
            FullName = fullName,
            PhoneNumber = "0909999999",
            Email = "coach@example.test",
            Position = "Coach",
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }
}
