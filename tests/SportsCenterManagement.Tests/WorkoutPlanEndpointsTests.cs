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

public sealed class WorkoutPlanEndpointsTests
{
    private const string ManagerEmail = "wp-manager@example.test";
    private const string CoachEmail = "wp-coach@example.test";
    private const string MemberEmail = "wp-member@example.test";
    private const string OtherEmail = "wp-other@example.test";

    [Fact]
    public async Task CoachCanCreateAWorkoutPlan()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var member = await CreateMemberAsync(manager, memberUser.Id);
        var coachEmployee = await CreateCoachEmployeeAsync(factory, manager, coachUser.Id);

        var request = new CreateWorkoutPlanRequest
        {
            Name = "Upper Body",
            Goal = "Build pressing strength.",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)),
            Active = false,
            VisibleToMember = false,
            Notes = "Focus on bench and pull-up.",
            MemberId = member.MemberId,
            ItemsJson = "[{\"exerciseId\":\"30000000-0000-0000-0000-000000000001\",\"name\":\"Bench Press\",\"sets\":3,\"reps\":8}]",
        };

        var response = await coach.PostAsJsonAsync("/api/v1/workout-plans", request);
        if (response.StatusCode != HttpStatusCode.Created)
        {
            var content = await response.Content.ReadAsStringAsync();
            Console.Error.WriteLine($"CreateWorkoutPlan failed: {response.StatusCode} {content}");
        }
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var plan = await response.Content.ReadFromJsonAsync<WorkoutPlanResponse>();
        Assert.NotNull(plan);
        Assert.Equal("Upper Body", plan.Name);
        Assert.Equal("Build pressing strength.", plan.Goal);
        Assert.False(plan.VisibleToMember);
        Assert.Equal("Draft", plan.Status);
        Assert.Equal(member.MemberId, plan.MemberId);
        Assert.Equal(coachEmployee.EmployeeId, plan.CoachId);
        Assert.NotEqual(Guid.Empty, plan.WorkoutPlanId);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var row = await db.WorkoutPlans.FirstAsync(p => p.WorkoutPlanId == plan.WorkoutPlanId);
        Assert.Equal("[{\"exerciseId\":\"30000000-0000-0000-0000-000000000001\",\"name\":\"Bench Press\",\"sets\":3,\"reps\":8}]", row.ExercisesAndResultsJson);
    }

    [Fact]
    public async Task ItemsJsonIsAcceptedWhenOmitted()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var member = await CreateMemberAsync(manager, memberUser.Id);
        var coachEmployee = await CreateCoachEmployeeAsync(factory, manager, coachUser.Id);

        var response = await coach.PostAsJsonAsync("/api/v1/workout-plans", new CreateWorkoutPlanRequest
        {
            Name = "Lower Body",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            MemberId = member.MemberId,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var plan = await response.Content.ReadFromJsonAsync<WorkoutPlanResponse>();
        Assert.NotNull(plan);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var row = await db.WorkoutPlans.FirstAsync(p => p.WorkoutPlanId == plan!.WorkoutPlanId);
        Assert.Equal("[]", row.ExercisesAndResultsJson);
    }

    [Fact]
    public async Task ActivePlansStartAsActive()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var member = await CreateMemberAsync(manager, memberUser.Id);
        var coachEmployee = await CreateCoachEmployeeAsync(factory, manager, coachUser.Id);

        var response = await coach.PostAsJsonAsync("/api/v1/workout-plans", new CreateWorkoutPlanRequest
        {
            Name = "Full Body",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            Active = true,
            MemberId = member.MemberId,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var plan = await response.Content.ReadFromJsonAsync<WorkoutPlanResponse>();
        Assert.NotNull(plan);
        Assert.Equal("Active", plan.Status);
    }

    [Fact]
    public async Task CoachCannotCreateWithoutAnEmployeeRecord()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var member = await CreateMemberAsync(manager, memberUser.Id);

        var response = await coach.PostAsJsonAsync("/api/v1/workout-plans", new CreateWorkoutPlanRequest
        {
            Name = "No Employee",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            MemberId = member.MemberId,
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(WorkoutPlanErrorCodes.CoachNotFound, await CodeOfAsync(response));
    }

    [Fact]
    public async Task NonCoachCannotCreateAWorkoutPlan()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var memberProfile = await CreateMemberAsync(manager, memberUser.Id);

        var response = await memberClient.PostAsJsonAsync("/api/v1/workout-plans", new CreateWorkoutPlanRequest
        {
            Name = "Not allowed",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            MemberId = memberProfile.MemberId,
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task MissingMemberReturnsNotFound()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var coachEmployee = await CreateCoachEmployeeAsync(factory, manager, coachUser.Id);

        var response = await coach.PostAsJsonAsync("/api/v1/workout-plans", new CreateWorkoutPlanRequest
        {
            Name = "Missing Member",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            MemberId = Guid.NewGuid(),
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(WorkoutPlanErrorCodes.MemberNotFound, await CodeOfAsync(response));
    }

    [Fact]
    public async Task TooLongNameIsRejected()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var member = await CreateMemberAsync(manager, memberUser.Id);
        var coachEmployee = await CreateCoachEmployeeAsync(factory, manager, coachUser.Id);

        var response = await coach.PostAsJsonAsync("/api/v1/workout-plans", new CreateWorkoutPlanRequest
        {
            Name = new string('x', 151),
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            MemberId = member.MemberId,
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(WorkoutPlanErrorCodes.ValidationError, await CodeOfAsync(response));
    }

    [Fact]
    public async Task EndDateBeforeStartDateIsRejected()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var member = await CreateMemberAsync(manager, memberUser.Id);
        var coachEmployee = await CreateCoachEmployeeAsync(factory, manager, coachUser.Id);

        var response = await coach.PostAsJsonAsync("/api/v1/workout-plans", new CreateWorkoutPlanRequest
        {
            Name = "Bad Dates",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),
            EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            MemberId = member.MemberId,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(WorkoutPlanErrorCodes.ValidationError, await CodeOfAsync(response));
    }

    [Fact]
    public async Task InvalidJsonIsRejected()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var member = await CreateMemberAsync(manager, memberUser.Id);
        var coachEmployee = await CreateCoachEmployeeAsync(factory, manager, coachUser.Id);

        var response = await coach.PostAsJsonAsync("/api/v1/workout-plans", new CreateWorkoutPlanRequest
        {
            Name = "Bad Json",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            MemberId = member.MemberId,
            ItemsJson = "{not json",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(WorkoutPlanErrorCodes.ValidationError, await CodeOfAsync(response));
    }

    [Fact]
    public async Task NotesOver2000CharactersIsRejected()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var member = await CreateMemberAsync(manager, memberUser.Id);
        var coachEmployee = await CreateCoachEmployeeAsync(factory, manager, coachUser.Id);

        var response = await coach.PostAsJsonAsync("/api/v1/workout-plans", new CreateWorkoutPlanRequest
        {
            Name = "Long Notes",
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            MemberId = member.MemberId,
            Notes = new string('x', 2001),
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
        var content = await response.Content.ReadAsStringAsync();
        if (response.StatusCode != HttpStatusCode.Created)
        {
            throw new InvalidOperationException($"CreateMemberAsync failed: {response.StatusCode} {content}");
        }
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
