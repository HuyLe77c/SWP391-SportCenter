using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Workout;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Workout;

public sealed class WorkoutResultService(SportsCenterDbContext db, AuditWriter auditWriter) : IWorkoutResultService
{
    private static readonly string[] AllowedStatuses = ["Complete", "Partial", "Skipped"];

    public async Task<WorkoutResultPageResponse> ListAsync(
        WorkoutResultQuery query,
        Guid coachId,
        CancellationToken cancellationToken = default)
    {
        var safePage = query.Page < 1 ? 1 : query.Page;
        var safePageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        var results = db.Set<WorkoutResult>()
            .AsNoTracking()
            .Where(result => result.WorkoutPlanId != null
                && db.WorkoutPlans.Any(plan => plan.WorkoutPlanId == result.WorkoutPlanId && plan.CoachId == coachId));

        if (query.MemberId is { } memberId)
        {
            results = results.Where(result => result.MemberId == memberId);
        }

        if (query.WorkoutPlanId is { } planId)
        {
            results = results.Where(result => result.WorkoutPlanId == planId);
        }

        var totalCount = await results.CountAsync(cancellationToken);

        var items = await (
                from result in results
                join member in db.Members.AsNoTracking() on result.MemberId equals member.MemberId
                join plan in db.WorkoutPlans.AsNoTracking() on result.WorkoutPlanId equals plan.WorkoutPlanId into planJoin
                from plan in planJoin.DefaultIfEmpty()
                orderby result.PerformedAt descending
                select new
                {
                    Result = result,
                    MemberName = member.FullName,
                    PlanName = plan == null ? null : plan.Name,
                    CoachId = plan == null ? (Guid?)null : plan.CoachId,
                })
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);

        return new WorkoutResultPageResponse
        {
            Items = items.Select(item => new WorkoutResultListItem
            {
                WorkoutResultId = item.Result.WorkoutResultId,
                MemberId = item.Result.MemberId,
                MemberName = item.MemberName,
                CoachId = item.CoachId,
                WorkoutPlanId = item.Result.WorkoutPlanId,
                PlanName = item.PlanName,
                WorkoutPlanItemId = item.Result.WorkoutPlanItemId,
                PerformedAt = item.Result.PerformedAt,
                Status = item.Result.Status,
                ActualSets = item.Result.ActualSets,
                ActualRepetitions = item.Result.ActualRepetitions,
                ActualWeight = item.Result.ActualWeight,
                ActualDurationSeconds = item.Result.ActualDurationSeconds,
                Rating = item.Result.Rating,
                Notes = item.Result.Notes,
                CreatedAt = item.Result.CreatedAt,
            }).ToList(),
            Page = safePage,
            PageSize = safePageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)safePageSize),
        };
    }

    public async Task<WorkoutResultPageResponse> ListForMemberAsync(
        WorkoutResultQuery query,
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
            return new WorkoutResultPageResponse
            {
                Items = [], Page = safePage, PageSize = safePageSize, TotalCount = 0, TotalPages = 0,
            };
        }

        var results = db.Set<WorkoutResult>()
            .AsNoTracking()
            .Where(result => result.MemberId == memberId.Value
                && result.WorkoutPlanId != null
                && db.WorkoutPlans.Any(plan => plan.WorkoutPlanId == result.WorkoutPlanId
                    && plan.VisibleToMember));

        if (query.WorkoutPlanId is { } planId)
        {
            results = results.Where(result => result.WorkoutPlanId == planId);
        }

        var totalCount = await results.CountAsync(cancellationToken);
        var items = await (
            from result in results
            join member in db.Members.AsNoTracking() on result.MemberId equals member.MemberId
            join plan in db.WorkoutPlans.AsNoTracking() on result.WorkoutPlanId equals plan.WorkoutPlanId into planJoin
            from plan in planJoin.DefaultIfEmpty()
            orderby result.PerformedAt descending
            select new { Result = result, MemberName = member.FullName, PlanName = plan == null ? null : plan.Name, CoachId = plan == null ? (Guid?)null : plan.CoachId })
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);

        return new WorkoutResultPageResponse
        {
            Items = items.Select(item => new WorkoutResultListItem
            {
                WorkoutResultId = item.Result.WorkoutResultId,
                MemberId = item.Result.MemberId,
                MemberName = item.MemberName,
                CoachId = item.CoachId,
                WorkoutPlanId = item.Result.WorkoutPlanId,
                PlanName = item.PlanName,
                WorkoutPlanItemId = item.Result.WorkoutPlanItemId,
                PerformedAt = item.Result.PerformedAt,
                Status = item.Result.Status,
                ActualSets = item.Result.ActualSets,
                ActualRepetitions = item.Result.ActualRepetitions,
                ActualWeight = item.Result.ActualWeight,
                ActualDurationSeconds = item.Result.ActualDurationSeconds,
                Rating = item.Result.Rating,
                Notes = item.Result.Notes,
                CreatedAt = item.Result.CreatedAt,
            }).ToList(),
            Page = safePage,
            PageSize = safePageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)safePageSize),
        };
    }

    public async Task<WorkoutResultResult> RecordAsync(
        CreateWorkoutResultRequest request,
        Guid coachId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (request.WorkoutPlanId == Guid.Empty)
        {
            return WorkoutResultResult.Failure(
                WorkoutPlanErrorCodes.ValidationError,
                "WorkoutPlanId is required.");
        }

        var plan = await db.WorkoutPlans.FirstOrDefaultAsync(p => p.WorkoutPlanId == request.WorkoutPlanId, cancellationToken);
        if (plan is null)
        {
            return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.NotFound, "The workout plan was not found.");
        }

        if (plan.CoachId != coachId)
        {
            return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.Forbidden, "The workout plan is not assigned to this coach.");
        }

        var memberId = request.MemberId ?? plan.MemberId;
        if (memberId != plan.MemberId)
        {
            return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.ValidationError, "MemberId must match the workout plan.");
        }

        var member = await db.Members.FirstOrDefaultAsync(m => m.MemberId == memberId, cancellationToken);
        if (member is null)
        {
            return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.MemberNotFound, "The member was not found.");
        }

        if (request.PTSessionId is { } ptSessionId)
        {
            var ptSession = await db.PTSessions.FirstOrDefaultAsync(s => s.PTSessionId == ptSessionId, cancellationToken);
            if (ptSession is null)
            {
                return WorkoutResultResult.Failure("PT_SESSION_NOT_FOUND", "The PT session was not found.");
            }

            if (ptSession.MemberId != memberId)
            {
                return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.ValidationError, "The PT session does not belong to this member.");
            }

            if (ptSession.CoachId != coachId)
            {
                return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.Forbidden, "The PT session is not assigned to this coach.");
            }
        }

        var status = string.IsNullOrWhiteSpace(request.Status) ? "Complete" : request.Status.Trim();
        if (!AllowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
        {
            return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.ValidationError, "Status must be Complete, Partial or Skipped.");
        }

        status = AllowedStatuses.First(s => string.Equals(s, status, StringComparison.OrdinalIgnoreCase));

        if (request.ActualSets is < 0)
        {
            return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.ValidationError, "ActualSets cannot be negative.");
        }

        if (request.ActualRepetitions is < 0)
        {
            return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.ValidationError, "ActualRepetitions cannot be negative.");
        }

        if (request.ActualWeight is < 0)
        {
            return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.ValidationError, "ActualWeight cannot be negative.");
        }

        if (request.ActualDurationSeconds is < 0)
        {
            return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.ValidationError, "ActualDurationSeconds cannot be negative.");
        }

        if (request.Rating is { } rating && (rating < 1 || rating > 5))
        {
            return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.ValidationError, "Rating must be between 1 and 5.");
        }

        var notes = request.Notes?.Trim();
        if (notes is { Length: > 2000 })
        {
            return WorkoutResultResult.Failure(WorkoutPlanErrorCodes.ValidationError, "Notes must not exceed 2000 characters.");
        }

        var result = new WorkoutResult
        {
            WorkoutResultId = Guid.NewGuid(),
            MemberId = memberId,
            WorkoutPlanId = plan.WorkoutPlanId,
            WorkoutPlanItemId = request.WorkoutPlanItemId,
            PTSessionId = request.PTSessionId,
            PerformedAt = request.PerformedAt ?? DateTime.UtcNow,
            Status = status,
            ActualSets = request.ActualSets,
            ActualRepetitions = request.ActualRepetitions,
            ActualWeight = request.ActualWeight,
            ActualDurationSeconds = request.ActualDurationSeconds,
            Rating = request.Rating,
            Notes = notes,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorUserId,
        };

        db.Set<WorkoutResult>().Add(result);
        await db.SaveChangesAsync(cancellationToken);

        var response = new WorkoutResultResponse
        {
            WorkoutResultId = result.WorkoutResultId,
            MemberId = result.MemberId,
            WorkoutPlanId = result.WorkoutPlanId,
            WorkoutPlanItemId = result.WorkoutPlanItemId,
            ExerciseId = request.ExerciseId,
            PTSessionId = result.PTSessionId,
            PerformedAt = result.PerformedAt,
            Status = result.Status,
            ActualSets = result.ActualSets,
            ActualRepetitions = result.ActualRepetitions,
            ActualWeight = result.ActualWeight,
            ActualDurationSeconds = result.ActualDurationSeconds,
            Rating = result.Rating,
            Notes = result.Notes,
            CreatedAt = result.CreatedAt,
        };

        await auditWriter.TryWriteAsync(
            actorUserId,
            "RecordWorkoutResult",
            "WorkoutResult",
            result.WorkoutResultId,
            "Workout result recorded.",
            ipAddress,
            null,
            System.Text.Json.JsonSerializer.Serialize(response),
            cancellationToken);

        return WorkoutResultResult.Success(response);
    }
}
