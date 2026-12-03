using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Employees;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Contracts.Workout;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;
using System.Text.Json;
using Xunit;

#nullable disable

namespace SportsCenterManagement.Tests;

public sealed class WorkoutResultEndpointsTests
{
    private const string ManagerEmail = "wr-manager@example.test";
    private const string CoachEmail = "wr-coach@example.test";
    private const string MemberEmail = "wr-member@example.test";

    [Fact]
    public async Task CoachCanRecordWorkoutResult()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var member = await CreateMemberAsync(manager, memberUser.Id);
        var coachEmployee = await CreateCoachEmployeeAsync(factory, manager, coachUser.Id);

        var planResponse = await coach.PostAsJsonAsync("/api/v1/workout-plans", new CreateWorkoutPlanRequest
        {
            Name = "Upper Body",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            MemberId = member.MemberId,
            ItemsJson = "[{\"exerciseId\":\"30000000-0000-0000-0000-000000000001\",\"name\":\"Bench Press\",\"sets\":3,\"reps\":8}]",
        });
        Assert.Equal(HttpStatusCode.Created, planResponse.StatusCode);
        var plan = await planResponse.Content.ReadFromJsonAsync<WorkoutPlanResponse>();
        Assert.NotNull(plan);

        var response = await coach.PostAsJsonAsync("/api/v1/workout-results", new CreateWorkoutResultRequest
        {
            WorkoutPlanId = plan.WorkoutPlanId,
            ExerciseId = "30000000-0000-0000-0000-000000000001",
            Status = "Complete",
            ActualSets = 3,
            ActualRepetitions = 8,
            ActualWeight = 60m,
            Rating = 4,
            Notes = "Good session.",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<WorkoutResultResponse>();
        Assert.NotNull(result);
        Assert.Equal(plan.WorkoutPlanId, result.WorkoutPlanId);
        Assert.Equal(member.MemberId, result.MemberId);
        Assert.Equal("Complete", result.Status);
        Assert.Equal(3, result.ActualSets);
        Assert.Equal("30000000-0000-0000-0000-000000000001", result.ExerciseId);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var row = await db.WorkoutResults.FirstAsync(r => r.WorkoutResultId == result.WorkoutResultId);
        Assert.Equal(plan.WorkoutPlanId, row.WorkoutPlanId);
        Assert.Equal(member.MemberId, row.MemberId);
    }

    [Fact]
    public async Task NonCoachCannotRecordWorkoutResult()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var response = await memberClient.PostAsJsonAsync("/api/v1/workout-results", new CreateWorkoutResultRequest
        {
            WorkoutPlanId = Guid.NewGuid(),
            Status = "Complete",
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task MissingPlanReturnsNotFound()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        await CreateCoachEmployeeAsync(factory, manager, coachUser.Id);

        var response = await coach.PostAsJsonAsync("/api/v1/workout-results", new CreateWorkoutResultRequest
        {
            WorkoutPlanId = Guid.NewGuid(),
            Status = "Complete",
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(WorkoutPlanErrorCodes.NotFound, await CodeOfAsync(response));
    }

    [Fact]
    public async Task InvalidStatusIsRejected()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var member = await CreateMemberAsync(manager, memberUser.Id);
        await CreateCoachEmployeeAsync(factory, manager, coachUser.Id);

        var planResponse = await coach.PostAsJsonAsync("/api/v1/workout-plans", new CreateWorkoutPlanRequest
        {
            Name = "Plan",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            MemberId = member.MemberId,
        });
        var plan = await planResponse.Content.ReadFromJsonAsync<WorkoutPlanResponse>();

        var response = await coach.PostAsJsonAsync("/api/v1/workout-results", new CreateWorkoutResultRequest
        {
            WorkoutPlanId = plan!.WorkoutPlanId,
            Status = "Unknown",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(WorkoutPlanErrorCodes.ValidationError, await CodeOfAsync(response));
    }

    private static async Task<MemberResponse> CreateMemberAsync(HttpClient manager, string userId)
    {
        var response = await manager.PostAsJsonAsync("/api/v1/members", new CreateMemberRequest
        {
            FullName = "Test Member",
            PhoneNumber = "0900000000",
            UserId = userId,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<MemberResponse>()!;
    }

    private static async Task<EmployeeResponse> CreateCoachEmployeeAsync(WebApplicationFactory<Program> factory, HttpClient manager, string userId)
    {
        var response = await manager.PostAsJsonAsync("/api/v1/employees", new CreateEmployeeRequest
        {
            FullName = "Test Coach",
            PhoneNumber = "0911111111",
            Email = "coach@example.test",
            Position = "Coach",
            Role = "Coach",
            UserId = userId,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var coach = await response.Content.ReadFromJsonAsync<EmployeeResponse>();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var member = await db.Members.FirstOrDefaultAsync();
        if (member is not null)
        {
            db.PTSessions.Add(new PTSession
            {
                PTSessionId = Guid.NewGuid(), PTNumber = "SPEC-ASSIGNMENT", MemberId = member.MemberId,
                CoachId = coach.EmployeeId, Status = "Confirmed", StartAt = DateTime.UtcNow.AddDays(1), EndAt = DateTime.UtcNow.AddDays(1).AddHours(1),
            });
        }
        db.Activities.Add(new Activity
        {
            ActivityId = Guid.Parse("30000000-0000-0000-0000-000000000001"),
            ActivityType = "Exercise", Code = "SPEC-BENCH", Name = "Bench Press", IsActive = true,
        });
        await db.SaveChangesAsync();
        return coach;
    }

    private static async Task<string> CodeOfAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.TryGetProperty("code", out var code) && code.ValueKind is not JsonValueKind.Null)
        {
            var value = code.GetString();
            if (value is not null) return value;
        }
        throw new InvalidOperationException("No problem details returned.");
    }
}