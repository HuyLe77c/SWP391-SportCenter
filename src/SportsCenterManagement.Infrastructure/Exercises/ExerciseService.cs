using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Exercises;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Exercises;

public sealed class ExerciseService(SportsCenterDbContext db, AuditWriter auditWriter) : IExerciseService
{
    private const string ExerciseType = "Exercise";

    public async Task<ExercisePageResponse> SearchAsync(
        ExerciseQuery query,
        CancellationToken cancellationToken = default)
    {
        var exercises = db.Activities.AsNoTracking().Where(item => item.ActivityType == ExerciseType);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            exercises = exercises.Where(item => item.Name.Contains(term) || item.Code.Contains(term));
        }

        if (query.IsActive is { } isActive)
        {
            exercises = exercises.Where(item => item.IsActive == isActive);
        }

        var totalCount = await exercises.CountAsync(cancellationToken);
        var items = await ApplySort(exercises, query.SortBy, query.SortDirection)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(item => new ExerciseResponse
            {
                ExerciseId = item.ActivityId,
                Code = item.Code,
                Name = item.Name,
                Description = item.Description,
                IsActive = item.IsActive,
                CreatedAt = item.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        return new ExercisePageResponse
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize),
        };
    }

    public async Task<ExerciseResult> GetAsync(Guid exerciseId, CancellationToken cancellationToken = default)
    {
        var exercise = await FindExerciseAsync(exerciseId, cancellationToken);
        return exercise is null
            ? ExerciseResult.Failure(ExerciseErrorCodes.NotFound, "The exercise was not found.")
            : ExerciseResult.Success(await ToResponseAsync(exercise, cancellationToken));
    }

    public async Task<ExerciseResult> CreateAsync(
        CreateExerciseRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (name.Length is 0 or > 100)
        {
            return ExerciseResult.Failure(
                ExerciseErrorCodes.ValidationError,
                "Name is required and must not exceed 100 characters.");
        }

        var description = ScheduleRules.Trim(request.Description);
        if (description is { Length: > 1000 })
        {
            return ExerciseResult.Failure(
                ExerciseErrorCodes.ValidationError,
                "Description must not exceed 1000 characters.");
        }

        if (!string.IsNullOrWhiteSpace(request.Code) && ScheduleRules.NormalizeCode(request.Code) is null)
        {
            return ExerciseResult.Failure(
                ExerciseErrorCodes.ValidationError,
                "Code must use 2 to 30 letters, digits, '-' or '_'.");
        }

        var code = ScheduleRules.NormalizeCode(request.Code) ?? ScheduleRules.CreateCode("EX", false);

        if (await db.Activities.AnyAsync(
                item => item.ActivityType == ExerciseType && item.Code == code,
                cancellationToken))
        {
            return ExerciseResult.Failure(
                ExerciseErrorCodes.AlreadyExists,
                "Another exercise already uses this code.");
        }

        var exercise = new Activity
        {
            ActivityId = Guid.NewGuid(),
            ActivityType = ExerciseType,
            Code = code,
            Name = name,
            Description = description,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorUserId,
        };

        db.Activities.Add(exercise);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return ExerciseResult.Failure(
                ExerciseErrorCodes.AlreadyExists,
                "The exercise could not be created because its code is already used.");
        }

        var response = await ToResponseAsync(exercise, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "CreateExercise",
            "Exercise",
            exercise.ActivityId,
            "Exercise created.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return ExerciseResult.Success(response);
    }

    public async Task<ExerciseResult> UpdateAsync(
        Guid exerciseId,
        UpdateExerciseRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var exercise = await FindExerciseAsync(exerciseId, cancellationToken);
        if (exercise is null)
        {
            return ExerciseResult.Failure(ExerciseErrorCodes.NotFound, "The exercise was not found.");
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(exercise, cancellationToken));
        var changed = false;

        if (request.Name is not null)
        {
            var name = request.Name.Trim();
            if (name.Length is 0 or > 100)
            {
                return ExerciseResult.Failure(
                    ExerciseErrorCodes.ValidationError,
                    "Name is required and must not exceed 100 characters.");
            }

            exercise.Name = name;
            changed = true;
        }

        if (request.Description is not null)
        {
            var description = ScheduleRules.Trim(request.Description);
            if (description is { Length: > 1000 })
            {
                return ExerciseResult.Failure(
                    ExerciseErrorCodes.ValidationError,
                    "Description must not exceed 1000 characters.");
            }

            exercise.Description = description;
            changed = true;
        }

        if (!changed)
        {
            return ExerciseResult.Success(await ToResponseAsync(exercise, cancellationToken));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ExerciseResult.Failure(
                ExerciseErrorCodes.AlreadyExists,
                "The exercise was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(exercise, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "UpdateExercise",
            "Exercise",
            exercise.ActivityId,
            "Exercise updated.",
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return ExerciseResult.Success(response);
    }

    public async Task<OperationResult> SetActiveAsync(
        Guid exerciseId,
        bool isActive,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var exercise = await FindExerciseAsync(exerciseId, cancellationToken);
        if (exercise is null)
        {
            return OperationResult.Failure(ExerciseErrorCodes.NotFound, "The exercise was not found.");
        }

        if (exercise.IsActive == isActive)
        {
            return OperationResult.Success();
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(exercise, cancellationToken));
        exercise.IsActive = isActive;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure(
                ExerciseErrorCodes.AlreadyExists,
                "The exercise was changed by someone else. Reload it and try again.");
        }

        await auditWriter.TryWriteAsync(
            actorUserId,
            isActive ? "ActivateExercise" : "DeactivateExercise",
            "Exercise",
            exercise.ActivityId,
            isActive
                ? "Exercise activated."
                : "Exercise deactivated. Existing plans and results are unaffected.",
            ipAddress,
            before,
            JsonSerializer.Serialize(await ToResponseAsync(exercise, cancellationToken)),
            cancellationToken);

        return OperationResult.Success();
    }

    private Task<Activity?> FindExerciseAsync(Guid exerciseId, CancellationToken cancellationToken)
        => db.Activities.FirstOrDefaultAsync(
            item => item.ActivityType == ExerciseType && item.ActivityId == exerciseId,
            cancellationToken);

    private static Task<ExerciseResponse> ToResponseAsync(Activity exercise, CancellationToken cancellationToken)
        => Task.FromResult(new ExerciseResponse
        {
            ExerciseId = exercise.ActivityId,
            Code = exercise.Code,
            Name = exercise.Name,
            Description = exercise.Description,
            IsActive = exercise.IsActive,
            CreatedAt = exercise.CreatedAt,
        });

    private static IOrderedQueryable<Activity> ApplySort(
        IQueryable<Activity> exercises,
        string? sortBy,
        string? sortDirection)
    {
        var descending = string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        return sortBy?.ToLowerInvariant() switch
        {
            "code" => descending
                ? exercises.OrderByDescending(item => item.Code)
                : exercises.OrderBy(item => item.Code),
            "createdat" => descending
                ? exercises.OrderByDescending(item => item.CreatedAt)
                : exercises.OrderBy(item => item.CreatedAt),
            _ => descending
                ? exercises.OrderByDescending(item => item.Name)
                : exercises.OrderBy(item => item.Name),
        };
    }
}
