using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Contracts.Workout;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Workout;

public sealed class WorkoutPlanService(
    SportsCenterDbContext db,
    AuditWriter auditWriter,
    NotificationPublisher notifications) : IWorkoutPlanService
{
    private static readonly string[] ItemNumericFields = ["sets", "reps", "repetitions", "durationSeconds", "restSeconds", "targetWeight"];
    public async Task<WorkoutPlanPageResponse> ListAsync(
        WorkoutPlanQuery query,
        Guid coachId,
        CancellationToken cancellationToken = default)
    {
        var safePage = query.Page < 1 ? 1 : query.Page;
        var safePageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        var plans = db.WorkoutPlans
            .AsNoTracking()
            .Where(plan => plan.CoachId == coachId);

        if (query.MemberId is { } memberId)
        {
            plans = plans.Where(plan => plan.MemberId == memberId);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = query.Status.Trim();
            plans = plans.Where(plan => plan.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var memberIds = db.Members
                .Where(member => member.FullName.Contains(term))
                .Select(member => member.MemberId);
            plans = plans.Where(plan => plan.Name.Contains(term) || memberIds.Contains(plan.MemberId));
        }

        var totalCount = await plans.CountAsync(cancellationToken);

        var items = await (
                from plan in plans
                join member in db.Members.AsNoTracking() on plan.MemberId equals member.MemberId
                orderby plan.CreatedAt descending
                select new
                {
                    Plan = plan,
                    member.FullName,
                })
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);

        return new WorkoutPlanPageResponse
        {
            Items = items.Select(item => ToListItem(item.Plan, item.FullName)).ToList(),
            Page = safePage,
            PageSize = safePageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)safePageSize),
        };
    }

    public async Task<WorkoutPlanPageResponse> ListForMemberAsync(
        WorkoutPlanQuery query,
        string userId,
        CancellationToken cancellationToken = default)
    {
        var safePage = query.Page < 1 ? 1 : query.Page;
        var safePageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;
        var memberId = await db.Members
            .AsNoTracking()
            .Where(member => member.UserId == userId)
            .Select(member => (Guid?)member.MemberId)
            .FirstOrDefaultAsync(cancellationToken);

        if (memberId is null)
        {
            return new WorkoutPlanPageResponse
            {
                Items = [], Page = safePage, PageSize = safePageSize, TotalCount = 0, TotalPages = 0,
            };
        }

        var plans = db.WorkoutPlans
            .AsNoTracking()
            .Where(plan => plan.MemberId == memberId.Value && plan.VisibleToMember);

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            plans = plans.Where(plan => plan.Status == query.Status.Trim());
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            plans = plans.Where(plan => plan.Name.Contains(term) || (plan.Goal != null && plan.Goal.Contains(term)));
        }

        var totalCount = await plans.CountAsync(cancellationToken);
        var items = await (
            from plan in plans
            join member in db.Members.AsNoTracking() on plan.MemberId equals member.MemberId
            orderby plan.CreatedAt descending
            select new { Plan = plan, member.FullName })
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);

        return new WorkoutPlanPageResponse
        {
            Items = items.Select(item => ToListItem(item.Plan, item.FullName)).ToList(),
            Page = safePage,
            PageSize = safePageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)safePageSize),
        };
    }

    private static WorkoutPlanListItem ToListItem(WorkoutPlan plan, string memberName) => new()
    {
        WorkoutPlanId = plan.WorkoutPlanId,
        Name = plan.Name,
        Goal = plan.Goal,
        StartDate = plan.StartDate,
        EndDate = plan.EndDate,
        Status = plan.Status,
        VisibleToMember = plan.VisibleToMember,
        Notes = plan.Notes,
        CreatedAt = plan.CreatedAt,
        MemberId = plan.MemberId,
        MemberName = memberName,
        CoachId = plan.CoachId,
        ItemCount = CountItems(plan.ExercisesAndResultsJson),
        ItemsJson = plan.ExercisesAndResultsJson,
    };

    private static int CountItems(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "[]" : json);
            return document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.GetArrayLength()
                : 0;
        }
        catch (JsonException)
        {
            return 0;
        }
    }

    public async Task<WorkoutPlanResult> CreateAsync(
        CreateWorkoutPlanRequest request,
        Guid coachId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (name.Length is 0 or > 150)
        {
            return WorkoutPlanResult.Failure(
                WorkoutPlanErrorCodes.ValidationError,
                "Name is required and must not exceed 150 characters.");
        }

        if (!DateOnly.FromDateTime(DateTime.UtcNow).Equals(request.StartDate) &&
            request.StartDate < DateOnly.FromDateTime(DateTime.UtcNow))
        {
            // Allow start dates at or after today.
        }

        var goal = ScheduleRules.Trim(request.Goal);
        if (goal is { Length: > 500 })
        {
            return WorkoutPlanResult.Failure(
                WorkoutPlanErrorCodes.ValidationError,
                "Goal must not exceed 500 characters.");
        }

        if (request.EndDate is { } endDate && endDate < request.StartDate)
        {
            return WorkoutPlanResult.Failure(
                WorkoutPlanErrorCodes.ValidationError,
                "EndDate must not be before StartDate.");
        }

        var notes = ScheduleRules.Trim(request.Notes);
        if (notes is { Length: > 2000 })
        {
            return WorkoutPlanResult.Failure(
                WorkoutPlanErrorCodes.ValidationError,
                "Notes must not exceed 2000 characters.");
        }

        if (request.ItemsJson is not null)
        {
            try
            {
                using var document = JsonDocument.Parse(request.ItemsJson);
            }
            catch (JsonException)
            {
                return WorkoutPlanResult.Failure(
                    WorkoutPlanErrorCodes.ValidationError,
                    "ItemsJson is not valid JSON.");
            }
        }

        var member = await db.Members.FirstOrDefaultAsync(m => m.MemberId == request.MemberId, cancellationToken);
        if (member is null)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.MemberNotFound, "The member was not found.");
        }

        var coach = await db.Employees.FirstOrDefaultAsync(e => e.EmployeeId == coachId, cancellationToken);
        if (coach is null)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.CoachNotFound, "The coach was not found.");
        }

        if (!await HasMemberAssignmentAsync(coachId, request.MemberId, cancellationToken))
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.Forbidden, "The member is not assigned to this coach.");
        }

        if (await ValidateItemsAsync(request.ItemsJson ?? "[]", cancellationToken) is { } itemError)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.ValidationError, itemError);
        }

        var status = request.Active ? "Active" : "Draft";
        var itemsJson = request.ItemsJson ?? "[]";

        var plan = new WorkoutPlan
        {
            WorkoutPlanId = Guid.NewGuid(),
            MemberId = request.MemberId,
            CoachId = coachId,
            Name = name,
            Goal = goal,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Status = status,
            ExercisesAndResultsJson = itemsJson,
            VisibleToMember = request.VisibleToMember,
            Notes = notes,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorUserId,
        };

        db.WorkoutPlans.Add(plan);
        await db.SaveChangesAsync(cancellationToken);

        var response = new WorkoutPlanResponse
        {
            WorkoutPlanId = plan.WorkoutPlanId,
            Name = plan.Name,
            Goal = plan.Goal,
            StartDate = plan.StartDate,
            EndDate = plan.EndDate,
            Status = plan.Status,
            VisibleToMember = plan.VisibleToMember,
            Notes = plan.Notes,
            CreatedAt = plan.CreatedAt,
            MemberId = plan.MemberId,
            CoachId = plan.CoachId,
        };

        await auditWriter.TryWriteAsync(
            actorUserId,
            "CreateWorkoutPlan",
            "WorkoutPlan",
            plan.WorkoutPlanId,
            "Workout plan created.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return WorkoutPlanResult.Success(response);
    }

    public async Task<WorkoutPlanResult> GetForMemberAsync(
        Guid workoutPlanId,
        string userId,
        CancellationToken cancellationToken = default)
    {
        var memberId = await db.Members
            .AsNoTracking()
            .Where(member => member.UserId == userId)
            .Select(member => (Guid?)member.MemberId)
            .FirstOrDefaultAsync(cancellationToken);

        var plan = await db.WorkoutPlans
            .FirstOrDefaultAsync(item => item.WorkoutPlanId == workoutPlanId
                && item.VisibleToMember
                && memberId != null
                && item.MemberId == memberId.Value,
                cancellationToken);

        if (plan is null)
        {
            return WorkoutPlanResult.Failure(
                WorkoutPlanErrorCodes.Forbidden,
                "The workout plan is not visible to this member.");
        }

        return WorkoutPlanResult.Success(ToResponse(plan, await LatestEvaluationAsync(plan.WorkoutPlanId, cancellationToken)));
    }

    public async Task<WorkoutPlanResult> GetAsync(
        Guid workoutPlanId,
        Guid coachId,
        CancellationToken cancellationToken = default)
    {
        var plan = await db.WorkoutPlans.FirstOrDefaultAsync(p => p.WorkoutPlanId == workoutPlanId, cancellationToken);
        if (plan is null)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.NotFound, "The workout plan was not found.");
        }

        if (plan.CoachId != coachId)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.Forbidden, "The workout plan is not assigned to this coach.");
        }

        return WorkoutPlanResult.Success(ToResponse(plan, await LatestEvaluationAsync(plan.WorkoutPlanId, cancellationToken)));
    }

    public async Task<WorkoutPlanResult> UpdateAsync(
        Guid workoutPlanId,
        UpdateWorkoutPlanRequest request,
        Guid coachId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var plan = await db.WorkoutPlans.FirstOrDefaultAsync(p => p.WorkoutPlanId == workoutPlanId, cancellationToken);
        if (plan is null)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.NotFound, "The workout plan was not found.");
        }

        if (plan.CoachId != coachId)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.Forbidden, "The workout plan is not assigned to this coach.");
        }

        var coach = await db.Employees.FirstOrDefaultAsync(e => e.EmployeeId == coachId, cancellationToken);
        if (coach is null)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.CoachNotFound, "The coach was not found.");
        }

        if (plan.Status == "Archived")
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.Archived, "An archived workout plan cannot be edited.");
        }

        // Archiving has its own endpoint; a PATCH must not move a plan into the final state
        // where the full archive audit entry would be skipped.
        if (string.Equals(request.Status?.Trim(), "Archived", StringComparison.OrdinalIgnoreCase))
        {
            return WorkoutPlanResult.Failure(
                WorkoutPlanErrorCodes.StatusTransitionInvalid,
                "Use the archive endpoint to archive a workout plan.");
        }

        var before = System.Text.Json.JsonSerializer.Serialize(ToResponse(plan));
        var wasVisibleToMember = plan.VisibleToMember;
        var changed = false;

        if (request.Name is not null)
        {
            var name = request.Name.Trim();
            if (name.Length is 0 or > 150)
            {
                return WorkoutPlanResult.Failure(
                    WorkoutPlanErrorCodes.ValidationError,
                    "Name is required and must not exceed 150 characters.");
            }

            plan.Name = name;
            changed = true;
        }

        if (request.Goal is not null)
        {
            var goal = ScheduleRules.Trim(request.Goal);
            if (goal is { Length: > 500 })
            {
                return WorkoutPlanResult.Failure(
                    WorkoutPlanErrorCodes.ValidationError,
                    "Goal must not exceed 500 characters.");
            }

            plan.Goal = goal;
            changed = true;
        }

        if (request.StartDate is { } startDate)
        {
            plan.StartDate = startDate;
            changed = true;
        }

        if (request.EndDate is { } endDate)
        {
            plan.EndDate = endDate;
            changed = true;
        }

        // Clear end date when explicitly provided as null? Cannot distinguish. Keep existing.

        if (request.StartDate is not null || request.EndDate is not null)
        {
            if (plan.EndDate is { } end && end < plan.StartDate)
            {
                return WorkoutPlanResult.Failure(
                    WorkoutPlanErrorCodes.ValidationError,
                    "EndDate must not be before StartDate.");
            }
        }

        if (request.Status is not null)
        {
            var status = request.Status.Trim();
            if (status is not ("Draft" or "Active" or "Completed" or "Archived"))
            {
                return WorkoutPlanResult.Failure(
                    WorkoutPlanErrorCodes.ValidationError,
                    "Status must be Draft, Active, Completed or Archived.");
            }

            plan.Status = status;
            changed = true;
        }

        if (request.Active is { } active)
        {
            plan.Status = active ? "Active" : "Draft";
            changed = true;
        }

        if (request.VisibleToMember is { } visible)
        {
            plan.VisibleToMember = visible;
            changed = true;
        }

        if (request.Notes is not null)
        {
            var notes = ScheduleRules.Trim(request.Notes);
            if (notes is { Length: > 2000 })
            {
                return WorkoutPlanResult.Failure(
                    WorkoutPlanErrorCodes.ValidationError,
                    "Notes must not exceed 2000 characters.");
            }

            plan.Notes = notes;
            changed = true;
        }

        if (request.ItemsJson is not null)
        {
            if (await ValidateItemsAsync(request.ItemsJson, cancellationToken) is { } itemError)
            {
                return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.ValidationError, itemError);
            }

            JsonDocument? document;
            try
            {
                document = JsonDocument.Parse(request.ItemsJson);
            }
            catch (JsonException)
            {
                return WorkoutPlanResult.Failure(
                    WorkoutPlanErrorCodes.ValidationError,
                    "ItemsJson is not valid JSON.");
            }

            using (document)
            {
                if (document.RootElement.ValueKind != JsonValueKind.Array)
                {
                    return WorkoutPlanResult.Failure(
                        WorkoutPlanErrorCodes.ValidationError,
                        "ItemsJson must be a JSON array.");
                }
            }

            if (!await CanRemoveUsedItemsAsync(plan.WorkoutPlanId, plan.ExercisesAndResultsJson, request.ItemsJson, cancellationToken))
            {
                return WorkoutPlanResult.Failure(
                    WorkoutPlanErrorCodes.ValidationError,
                    "A workout plan item that already has a result cannot be removed.");
            }

            plan.ExercisesAndResultsJson = request.ItemsJson;
            changed = true;
        }

        if (!changed)
        {
            return WorkoutPlanResult.Success(ToResponse(plan));
        }

        plan.UpdatedAt = DateTime.UtcNow;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return WorkoutPlanResult.Failure(
                WorkoutPlanErrorCodes.ValidationError,
                "The workout plan was changed by someone else. Reload it and try again.");
        }

        var response = ToResponse(plan);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "UpdateWorkoutPlan",
            "WorkoutPlan",
            plan.WorkoutPlanId,
            "Workout plan updated.",
            ipAddress,
            before,
            System.Text.Json.JsonSerializer.Serialize(response),
            cancellationToken);

        if (!wasVisibleToMember && plan.VisibleToMember)
        {
            var memberUserId = await db.Members
                .AsNoTracking()
                .Where(member => member.MemberId == plan.MemberId)
                .Select(member => member.UserId)
                .FirstOrDefaultAsync(cancellationToken);

            await notifications.TryPublishAsync(
                memberUserId,
                NotificationTypes.WorkoutPlanShared,
                "New workout plan",
                $"Your coach shared the workout plan {plan.Name} with you.",
                "WorkoutPlan",
                plan.WorkoutPlanId,
                cancellationToken);
        }

        return WorkoutPlanResult.Success(response);
    }

    public async Task<WorkoutPlanResult> ArchiveAsync(
        Guid workoutPlanId,
        Guid coachId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var plan = await db.WorkoutPlans.FirstOrDefaultAsync(p => p.WorkoutPlanId == workoutPlanId, cancellationToken);
        if (plan is null)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.NotFound, "The workout plan was not found.");
        }

        if (plan.CoachId != coachId)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.Forbidden, "The workout plan is not assigned to this coach.");
        }

        if (plan.Status == "Archived")
        {
            return WorkoutPlanResult.Success(ToResponse(plan));
        }

        var before = System.Text.Json.JsonSerializer.Serialize(ToResponse(plan));
        plan.Status = "Archived";
        plan.UpdatedAt = DateTime.UtcNow;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return WorkoutPlanResult.Failure(
                WorkoutPlanErrorCodes.ValidationError,
                "The workout plan was changed by someone else. Reload it and try again.");
        }

        var response = ToResponse(plan);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "ArchiveWorkoutPlan",
            "WorkoutPlan",
            plan.WorkoutPlanId,
            "Workout plan archived.",
            ipAddress,
            before,
            System.Text.Json.JsonSerializer.Serialize(response),
            cancellationToken);

        return WorkoutPlanResult.Success(response);
    }

    public async Task<WorkoutPlanResult> EvaluateAsync(
        Guid workoutPlanId,
        EvaluateMemberRequest request,
        Guid coachId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var plan = await db.WorkoutPlans.FirstOrDefaultAsync(p => p.WorkoutPlanId == workoutPlanId, cancellationToken);
        if (plan is null)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.NotFound, "The workout plan was not found.");
        }

        if (plan.CoachId != coachId)
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.Forbidden, "The workout plan is not assigned to this coach.");
        }

        var completionLevel = request.CompletionLevel?.Trim();
        if (completionLevel is { Length: > 50 })
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.ValidationError, "CompletionLevel must not exceed 50 characters.");
        }

        var progress = ScheduleRules.Trim(request.Progress);
        if (progress is { Length: > 500 })
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.ValidationError, "Progress must not exceed 500 characters.");
        }

        var improvementAreas = ScheduleRules.Trim(request.ImprovementAreas);
        if (improvementAreas is { Length: > 500 })
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.ValidationError, "ImprovementAreas must not exceed 500 characters.");
        }

        var nextGoal = ScheduleRules.Trim(request.NextGoal);
        if (nextGoal is { Length: > 500 })
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.ValidationError, "NextGoal must not exceed 500 characters.");
        }

        var notes = ScheduleRules.Trim(request.Notes);
        if (notes is { Length: > 2000 })
        {
            return WorkoutPlanResult.Failure(WorkoutPlanErrorCodes.ValidationError, "Notes must not exceed 2000 characters.");
        }

        if (string.IsNullOrWhiteSpace(completionLevel)
            && string.IsNullOrWhiteSpace(progress)
            && string.IsNullOrWhiteSpace(improvementAreas)
            && string.IsNullOrWhiteSpace(nextGoal)
            && string.IsNullOrWhiteSpace(notes))
        {
            return WorkoutPlanResult.Failure(
                WorkoutPlanErrorCodes.ValidationError,
                "At least one evaluation field must be provided.");
        }

        var evaluation = new WorkoutEvaluationResponse
        {
            CompletionLevel = completionLevel,
            Progress = progress,
            ImprovementAreas = improvementAreas,
            NextGoal = nextGoal,
            Notes = notes,
            EvaluatedAt = DateTime.UtcNow,
            EvaluatedBy = actorUserId,
        };

        await auditWriter.TryWriteAsync(
            actorUserId,
            "EvaluateMember",
            "WorkoutPlan",
            plan.WorkoutPlanId,
            "Member evaluated.",
            ipAddress,
            null,
            System.Text.Json.JsonSerializer.Serialize(evaluation),
            cancellationToken);

        return WorkoutPlanResult.Success(ToResponse(plan, evaluation));
    }

    private static WorkoutPlanResponse ToResponse(
        WorkoutPlan plan,
        WorkoutEvaluationResponse? latestEvaluation = null) => new()
    {
        WorkoutPlanId = plan.WorkoutPlanId,
        Name = plan.Name,
        Goal = plan.Goal,
        StartDate = plan.StartDate,
        EndDate = plan.EndDate,
        Status = plan.Status,
        VisibleToMember = plan.VisibleToMember,
        Notes = plan.Notes,
        CreatedAt = plan.CreatedAt,
        MemberId = plan.MemberId,
        CoachId = plan.CoachId,
        ItemsJson = plan.ExercisesAndResultsJson,
        LatestEvaluation = latestEvaluation,
    };

    /// <summary>
    /// WORK-004 stores the evaluation as an audited event; the plan row has no evaluation
    /// column in the approved schema, so the latest entry is read back from ChangeHistory.
    /// </summary>
    private async Task<WorkoutEvaluationResponse?> LatestEvaluationAsync(
        Guid workoutPlanId,
        CancellationToken cancellationToken)
    {
        var json = await db.ChangeHistory
            .AsNoTracking()
            .Where(record => record.RecordType == "WorkoutPlan"
                && record.RecordId == workoutPlanId
                && record.Action == "EvaluateMember")
            .OrderByDescending(record => record.CreatedAt)
            .Select(record => record.AfterJson)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<WorkoutEvaluationResponse>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// WORK-002: only the items that already have a recorded result are frozen. Removing an
    /// unused item stays possible even when another item of the same plan was performed.
    /// </summary>
    private async Task<bool> CanRemoveUsedItemsAsync(
        Guid planId,
        string oldItemsJson,
        string newItemsJson,
        CancellationToken cancellationToken)
    {
        var oldIdentifiers = GetItemIdentifiers(oldItemsJson);
        if (oldIdentifiers.Count == 0)
        {
            return true;
        }

        var usedItemIds = await db.WorkoutResults
            .AsNoTracking()
            .Where(result => result.WorkoutPlanId == planId && result.WorkoutPlanItemId != null)
            .Select(result => result.WorkoutPlanItemId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
        if (usedItemIds.Count == 0)
        {
            return true;
        }

        var newItemIdentifiers = GetItemIdentifiers(newItemsJson);
        return usedItemIds
            .Select(identifier => $"id:{identifier:N}")
            .All(identifier => !oldIdentifiers.Contains(identifier) || newItemIdentifiers.Contains(identifier));
    }

    private async Task<bool> HasMemberAssignmentAsync(Guid coachId, Guid memberId, CancellationToken cancellationToken)
    {
        if (await db.PTSessions.AnyAsync(session => session.CoachId == coachId && session.MemberId == memberId
                && session.Status != "Cancelled", cancellationToken)
            || await db.WorkoutPlans.AnyAsync(plan => plan.CoachId == coachId && plan.MemberId == memberId
                && plan.Status != "Archived", cancellationToken))
        {
            return true;
        }

        return await (from assignment in db.ClassCoaches
                      join booking in db.Bookings on assignment.SessionId equals booking.SessionId
                      join session in db.ClassSessions on booking.SessionId equals session.SessionId
                      where assignment.CoachId == coachId && assignment.EndedAt == null
                          && booking.MemberId == memberId && booking.Status == "Confirmed" && session.Status != "Cancelled"
                      select assignment.ClassCoachId).AnyAsync(cancellationToken);
    }

    private async Task<string?> ValidateItemsAsync(string json, CancellationToken cancellationToken)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(json); }
        catch (JsonException) { return "ItemsJson is not valid JSON."; }
        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Array) return "ItemsJson must be a JSON array.";
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object || !Guid.TryParse(GetExerciseId(item), out var exerciseId)
                    || !await db.Activities.AnyAsync(exercise => exercise.ActivityId == exerciseId
                        && exercise.ActivityType == "Exercise" && exercise.IsActive, cancellationToken))
                {
                    return "Each item must reference an active exercise.";
                }

                foreach (var field in ItemNumericFields)
                {
                    if (item.TryGetProperty(field, out var value) && value.ValueKind != JsonValueKind.Null
                        && (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var number) || number < 0))
                    {
                        return $"{field} must be a non-negative number.";
                    }
                }
            }
        }
        return null;
    }

    private static HashSet<string> GetItemIdentifiers(string itemsJson)
    {
        var identifiers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(itemsJson) ? "[]" : itemsJson);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return identifiers;
            }

            foreach (var item in document.RootElement.EnumerateArray())
            {
                var id = GetItemId(item);
                if (!string.IsNullOrWhiteSpace(id))
                {
                    identifiers.Add(Guid.TryParse(id, out var parsed) ? $"id:{parsed:N}" : $"id:{id}");
                    continue;
                }

                var exerciseId = GetExerciseId(item);
                if (!string.IsNullOrWhiteSpace(exerciseId))
                {
                    identifiers.Add($"ex:{exerciseId}");
                }
            }
        }
        catch
        {
            // Invalid JSON is handled before this helper is called.
        }

        return identifiers;
    }

    private static string? GetItemId(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var propertyName in new[] { "id", "Id", "workoutPlanItemId", "WorkoutPlanItemId" })
        {
            if (item.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
        }

        return null;
    }

    private static string? GetExerciseId(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var propertyName in new[] { "exerciseId", "ExerciseId" })
        {
            if (item.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
        }

        return null;
    }
}
