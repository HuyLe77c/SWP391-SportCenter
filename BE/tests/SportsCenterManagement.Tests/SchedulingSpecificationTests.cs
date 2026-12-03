using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SportsCenterManagement.Application.Contracts.Workout;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Workout;

namespace SportsCenterManagement.Tests;

public sealed class SchedulingSpecificationTests
{
    private static readonly Guid MemberId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CoachId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid ExerciseId = Guid.Parse("30000000-0000-0000-0000-000000000001");

    // SW-SCOPE: §13.5, §13.9, S01444/S01484.
    [Fact]
    public async Task CoachCannotCreatePlanForUnassignedMember()
    {
        await using var db = await CreateDbAsync(false);
        var result = await Service(db).CreateAsync(Request(), CoachId, null, null);
        Assert.False(result.Succeeded);
        Assert.Equal(WorkoutPlanErrorCodes.Forbidden, result.ErrorCode);
        Assert.Empty(await db.WorkoutPlans.ToListAsync());
        Assert.Empty(await db.ChangeHistory.ToListAsync());
    }

    // SW-ASSIGNED: §13.5. Isolate authorization from exercise validation.
    [Fact]
    public async Task AssignedCoachCanCreatePlanWithActiveExercise()
    {
        await using var db = await CreateDbAsync(true);
        var result = await Service(db).CreateAsync(Request(), CoachId, null, null);
        Assert.True(result.Succeeded, result.Detail);
        var row = await db.WorkoutPlans.SingleAsync();
        Assert.Equal(MemberId, row.MemberId);
        Assert.Equal(CoachId, row.CoachId);
        Assert.Equal("Draft", row.Status);
    }

    // SW-EXERCISE: §13.5 S01452; JSON syntax alone must not authorize invalid exercises.
    [Theory]
    [InlineData("missing")]
    [InlineData("inactive")]
    [InlineData("scalar")]
    [InlineData("negativeSets")]
    public async Task PlanRejectsInvalidExerciseItemsWithoutPersistence(string invalid)
    {
        await using var db = await CreateDbAsync(true);
        var request = invalid switch
        {
            "scalar" => Request("42"),
            "negativeSets" => Request($"[{{\"exerciseId\":\"{ExerciseId}\",\"sets\":-1}}]"),
            _ => Request(),
        };
        if (invalid == "missing") db.Activities.Remove(await db.Activities.SingleAsync());
        if (invalid == "inactive") (await db.Activities.SingleAsync()).IsActive = false;
        await db.SaveChangesAsync();
        var result = await Service(db).CreateAsync(request, CoachId, null, null);
        Assert.False(result.Succeeded);
        Assert.Equal(WorkoutPlanErrorCodes.ValidationError, result.ErrorCode);
        Assert.Empty(await db.WorkoutPlans.ToListAsync());
    }

    // SW-PT-SCOPE: §13.7, §13.8, S01469/S01482.
    [Fact]
    public async Task ResultCannotReferenceAnotherCoachsPtSession()
    {
        await using var db = await CreateDbAsync(true);
        var plan = new WorkoutPlan { WorkoutPlanId = Guid.NewGuid(), MemberId = MemberId, CoachId = CoachId, Name = "Scope test", ExercisesAndResultsJson = "[]", CreatedAt = DateTime.UtcNow };
        db.WorkoutPlans.Add(plan);
        var pt = await db.PTSessions.SingleAsync();
        pt.CoachId = Guid.NewGuid();
        await db.SaveChangesAsync();
        var result = await new WorkoutResultService(db, Audit(db)).RecordAsync(new CreateWorkoutResultRequest
        { WorkoutPlanId = plan.WorkoutPlanId, PTSessionId = pt.PTSessionId, ActualSets = 2 }, CoachId, null, null);
        Assert.False(result.Succeeded);
        Assert.Equal(WorkoutPlanErrorCodes.Forbidden, result.ErrorCode);
        Assert.Empty(await db.WorkoutResults.ToListAsync());
    }

    private static CreateWorkoutPlanRequest Request(string? items = null) => new()
    {
        MemberId = MemberId, Name = "Assigned member training", StartDate = new DateOnly(2027, 1, 1),
        ItemsJson = items ?? $"[{{\"exerciseId\":\"{ExerciseId}\",\"sets\":3,\"reps\":8}}]",
    };

    private static AuditWriter Audit(SportsCenterDbContext db) => new(db, NullLogger<AuditWriter>.Instance);
    private static WorkoutPlanService Service(SportsCenterDbContext db) => new(db, Audit(db), new NotificationPublisher(db, NullLogger<NotificationPublisher>.Instance));
    private static async Task<SportsCenterDbContext> CreateDbAsync(bool assigned)
    {
        var db = new SportsCenterDbContext(new DbContextOptionsBuilder<SportsCenterDbContext>()
            .UseInMemoryDatabase($"spec-scheduling-{Guid.NewGuid():N}").Options);
        db.Members.Add(new Member { MemberId = MemberId, FullName = "Synthetic Member", MemberNumber = "SPEC-MEMBER", Status = "Active" });
        db.Employees.Add(new Employee { EmployeeId = CoachId, FullName = "Synthetic Coach", EmployeeNumber = "SPEC-COACH", Position = "Coach", Status = "Active" });
        db.Activities.Add(new Activity { ActivityId = ExerciseId, ActivityType = "Exercise", Code = "SPEC-EXERCISE", Name = "Synthetic Exercise", IsActive = true });
        if (assigned) db.PTSessions.Add(new PTSession { PTSessionId = Guid.NewGuid(), MemberId = MemberId, CoachId = CoachId,
            Status = "Confirmed", StartAt = new DateTime(2027, 1, 1, 8, 0, 0, DateTimeKind.Utc), EndAt = new DateTime(2027, 1, 1, 9, 0, 0, DateTimeKind.Utc) });
        await db.SaveChangesAsync();
        return db;
    }
}
