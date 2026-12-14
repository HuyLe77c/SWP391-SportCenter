using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Classes;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Scheduling;

public sealed class ClassService(SportsCenterDbContext db, AuditWriter auditWriter) : IClassService
{
    private const string SportType = ScheduleRules.SportActivityType;

    public async Task<ClassPageResponse> SearchAsync(
        ClassQuery query,
        CancellationToken cancellationToken = default)
    {
        var classes = db.Classes.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            classes = classes.Where(item =>
                item.ClassName.Contains(term) || item.ClassNumber.Contains(term));
        }

        if (query.SportId is { } sportId)
        {
            classes = classes.Where(item => item.SportId == sportId);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = ScheduleRules.NormalizeStatus(query.Status);
            classes = classes.Where(item => item.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Level))
        {
            var level = query.Level.Trim();
            classes = classes.Where(item => item.Level == level);
        }

        var totalCount = await classes.CountAsync(cancellationToken);
        var items = await ApplySort(classes, query.SortBy, query.SortDirection)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(item => new ClassResponse
            {
                ClassId = item.ClassId,
                ClassNumber = item.ClassNumber,
                SportId = item.SportId,
                SportName = db.Activities
                    .Where(sport => sport.ActivityId == item.SportId)
                    .Select(sport => sport.Name)
                    .FirstOrDefault() ?? string.Empty,
                SportIsActive = db.Activities
                    .Where(sport => sport.ActivityId == item.SportId)
                    .Select(sport => sport.IsActive)
                    .FirstOrDefault(),
                ClassName = item.ClassName,
                Description = item.Description,
                Level = item.Level,
                RegistrationType = item.RegistrationType,
                DefaultCapacity = item.MaxMembers,
                DefaultDurationMinutes = item.DurationMinutes,
                Status = item.Status,
                SessionCount = db.ClassSessions.Count(session => session.ClassId == item.ClassId),
                CreatedAt = item.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        return new ClassPageResponse
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize),
        };
    }

    public async Task<ClassResult> GetAsync(Guid classId, CancellationToken cancellationToken = default)
    {
        var sportClass = await FindClassAsync(classId, cancellationToken);
        return sportClass is null
            ? ClassResult.Failure(ClassErrorCodes.NotFound, "The class was not found.")
            : ClassResult.Success(await ToResponseAsync(sportClass, cancellationToken));
    }

    public async Task<ClassResult> CreateAsync(
        CreateClassRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var sport = await db.Activities.FirstOrDefaultAsync(
            item => item.ActivityId == request.SportId && item.ActivityType == SportType,
            cancellationToken);

        if (sport is null)
        {
            return ClassResult.Failure(ClassErrorCodes.SportNotFound, "The sport was not found.");
        }

        if (!sport.IsActive)
        {
            return ClassResult.Failure(
                ClassErrorCodes.SportInactive,
                "A new class cannot belong to an inactive sport.");
        }

        var className = request.ClassName.Trim();
        var description = ScheduleRules.Trim(request.Description);

        if (ShapeError(
                className,
                request.DefaultCapacity,
                request.DefaultDurationMinutes,
                description) is { } shapeError)
        {
            return ClassResult.Failure(ClassErrorCodes.ValidationError, shapeError);
        }

        if (!string.IsNullOrWhiteSpace(request.Code) && ScheduleRules.NormalizeCode(request.Code) is null)
        {
            return ClassResult.Failure(
                ClassErrorCodes.ValidationError,
                "Code must use 2 to 30 letters, digits, '-' or '_'.");
        }

        var code = ScheduleRules.NormalizeCode(request.Code) ?? ScheduleRules.CreateCode("CLS", true);
        if (await db.Classes.AnyAsync(item => item.ClassNumber == code, cancellationToken))
        {
            return ClassResult.Failure(
                ClassErrorCodes.AlreadyExists,
                "Another class already uses this code.");
        }

        var sportClass = new SportClass
        {
            ClassId = Guid.NewGuid(),
            ClassNumber = code,
            SportId = sport.ActivityId,
            ClassName = className,
            Description = description,
            Level = ScheduleRules.Trim(request.Level),
            RegistrationType = request.RegistrationType,
            MaxMembers = request.DefaultCapacity,
            DurationMinutes = request.DefaultDurationMinutes,
            Status = ScheduleRules.Draft,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorUserId,
        };

        db.Classes.Add(sportClass);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return ClassResult.Failure(
                ClassErrorCodes.AlreadyExists,
                "The class could not be created because its code is already used.");
        }

        var response = await ToResponseAsync(sportClass, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "CreateClass",
            "Class",
            sportClass.ClassId,
            "Class created as Draft.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return ClassResult.Success(response);
    }

    public async Task<ClassResult> UpdateAsync(
        Guid classId,
        UpdateClassRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var sportClass = await FindClassAsync(classId, cancellationToken);
        if (sportClass is null)
        {
            return ClassResult.Failure(ClassErrorCodes.NotFound, "The class was not found.");
        }

        if (sportClass.Status == ScheduleRules.Archived)
        {
            return ClassResult.Failure(
                ClassErrorCodes.Archived,
                "An archived class cannot be edited.");
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(sportClass, cancellationToken));
        var changed = false;

        if (request.ClassName is not null)
        {
            var className = request.ClassName.Trim();
            if (ShapeError(className, null, null, null) is { } nameError)
            {
                return ClassResult.Failure(ClassErrorCodes.ValidationError, nameError);
            }

            sportClass.ClassName = className;
            changed = true;
        }

        if (request.Description is not null)
        {
            var description = ScheduleRules.Trim(request.Description);
            if (ShapeError(null, null, null, description) is { } descriptionError)
            {
                return ClassResult.Failure(ClassErrorCodes.ValidationError, descriptionError);
            }

            sportClass.Description = description;
            changed = true;
        }

        if (request.Level is not null)
        {
            sportClass.Level = ScheduleRules.Trim(request.Level);
            changed = true;
        }

        if (request.RegistrationType is not null)
        {
            sportClass.RegistrationType = request.RegistrationType;
            changed = true;
        }

        if (request.DefaultCapacity is { } capacity)
        {
            if (ShapeError(null, capacity, null, null) is { } capacityError)
            {
                return ClassResult.Failure(ClassErrorCodes.ValidationError, capacityError);
            }

            sportClass.MaxMembers = capacity;
            changed = true;
        }

        if (request.DefaultDurationMinutes is { } durationMinutes)
        {
            if (ShapeError(null, null, durationMinutes, null) is { } durationError)
            {
                return ClassResult.Failure(ClassErrorCodes.ValidationError, durationError);
            }

            sportClass.DurationMinutes = durationMinutes;
            changed = true;
        }

        if (request.SportId is { } sportId && sportId != sportClass.SportId)
        {
            if (await db.ClassSessions.AnyAsync(
                    session => session.ClassId == classId,
                    cancellationToken))
            {
                return ClassResult.Failure(
                    ClassErrorCodes.ValidationError,
                    "The sport cannot change after the class has sessions.");
            }

            var sport = await db.Activities.FirstOrDefaultAsync(
                item => item.ActivityId == sportId && item.ActivityType == SportType,
                cancellationToken);

            if (sport is null)
            {
                return ClassResult.Failure(ClassErrorCodes.SportNotFound, "The sport was not found.");
            }

            if (!sport.IsActive)
            {
                return ClassResult.Failure(
                    ClassErrorCodes.SportInactive,
                    "A class cannot move to an inactive sport.");
            }

            sportClass.SportId = sport.ActivityId;
            changed = true;
        }

        if (!changed)
        {
            return ClassResult.Success(await ToResponseAsync(sportClass, cancellationToken));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ClassResult.Failure(
                ClassErrorCodes.ConcurrencyConflict,
                "The class was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(sportClass, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "UpdateClass",
            "Class",
            sportClass.ClassId,
            "Class profile updated. Existing session history is unchanged.",
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return ClassResult.Success(response);
    }

    public async Task<ClassResult> PublishAsync(
        Guid classId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var sportClass = await FindClassAsync(classId, cancellationToken);
        if (sportClass is null)
        {
            return ClassResult.Failure(ClassErrorCodes.NotFound, "The class was not found.");
        }

        if (sportClass.Status == ScheduleRules.Archived)
        {
            return ClassResult.Failure(
                ClassErrorCodes.Archived,
                "An archived class cannot be published.");
        }

        if (sportClass.Status == ScheduleRules.Published)
        {
            return ClassResult.Success(await ToResponseAsync(sportClass, cancellationToken));
        }

        if (sportClass.Status is not (ScheduleRules.Draft or ScheduleRules.Paused))
        {
            return ClassResult.Failure(
                ClassErrorCodes.InvalidStatusTransition,
                "Only a Draft or Paused class can be published.");
        }

        var sport = await db.Activities.FirstOrDefaultAsync(
            item => item.ActivityId == sportClass.SportId,
            cancellationToken);

        if (sport is null || !sport.IsActive)
        {
            return ClassResult.Failure(
                ClassErrorCodes.SportInactive,
                "The class cannot be published while its sport is inactive.");
        }

        if (ShapeError(
                sportClass.ClassName,
                sportClass.MaxMembers,
                sportClass.DurationMinutes,
                null) is not null)
        {
            return ClassResult.Failure(
                ClassErrorCodes.Incomplete,
                "A class needs a name, a capacity and a duration before it can be published.");
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(sportClass, cancellationToken));
        var now = DateTime.UtcNow;
        sportClass.Status = ScheduleRules.Published;

        var futureSessions = await db.ClassSessions
            .Where(session => session.ClassId == classId
                && session.StartAt > now
                && session.Status == ScheduleRules.Scheduled)
            .ToListAsync(cancellationToken);

        foreach (var session in futureSessions)
        {
            session.Status = ScheduleRules.Open;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ClassResult.Failure(
                ClassErrorCodes.ConcurrencyConflict,
                "The class was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(sportClass, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "PublishClass",
            "Class",
            sportClass.ClassId,
            $"Class published. {futureSessions.Count} future session(s) opened for booking.",
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return ClassResult.Success(response);
    }

    public async Task<ClassResult> PauseAsync(
        Guid classId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var sportClass = await FindClassAsync(classId, cancellationToken);
        if (sportClass is null)
        {
            return ClassResult.Failure(ClassErrorCodes.NotFound, "The class was not found.");
        }

        if (sportClass.Status == ScheduleRules.Archived)
        {
            return ClassResult.Failure(
                ClassErrorCodes.Archived,
                "An archived class cannot be paused.");
        }

        if (sportClass.Status == ScheduleRules.Paused)
        {
            return ClassResult.Success(await ToResponseAsync(sportClass, cancellationToken));
        }

        if (sportClass.Status != ScheduleRules.Published)
        {
            return ClassResult.Failure(
                ClassErrorCodes.InvalidStatusTransition,
                "Only a published class can be paused.");
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(sportClass, cancellationToken));
        var now = DateTime.UtcNow;
        sportClass.Status = ScheduleRules.Paused;

        var futureSessions = await db.ClassSessions
            .Where(session => session.ClassId == classId
                && session.StartAt > now
                && session.Status == ScheduleRules.Open)
            .ToListAsync(cancellationToken);

        foreach (var session in futureSessions)
        {
            session.Status = ScheduleRules.Scheduled;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ClassResult.Failure(
                ClassErrorCodes.ConcurrencyConflict,
                "The class was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(sportClass, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "PauseClass",
            "Class",
            sportClass.ClassId,
            $"Class paused. {futureSessions.Count} future session(s) stopped accepting bookings.",
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return ClassResult.Success(response);
    }

    public async Task<ClassResult> ArchiveAsync(
        Guid classId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var sportClass = await FindClassAsync(classId, cancellationToken);
        if (sportClass is null)
        {
            return ClassResult.Failure(ClassErrorCodes.NotFound, "The class was not found.");
        }

        if (sportClass.Status == ScheduleRules.Archived)
        {
            return ClassResult.Success(await ToResponseAsync(sportClass, cancellationToken));
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(sportClass, cancellationToken));
        sportClass.Status = ScheduleRules.Archived;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ClassResult.Failure(
                ClassErrorCodes.ConcurrencyConflict,
                "The class was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(sportClass, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "ArchiveClass",
            "Class",
            sportClass.ClassId,
            "Class archived. Existing sessions and their history are kept.",
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return ClassResult.Success(response);
    }

    /// <summary>
    /// Single place for the class shape rules, so creation and editing answer with the
    /// same message for the same defect. A null argument means "not part of this check".
    /// </summary>
    private static string? ShapeError(
        string? className,
        int? capacity,
        int? durationMinutes,
        string? description)
    {
        if (className is not null && (className.Trim().Length is 0 or > 150))
        {
            return "ClassName is required and must not exceed 150 characters.";
        }

        if (capacity is <= 0)
        {
            return "DefaultCapacity must be greater than 0.";
        }

        if (durationMinutes is <= 0)
        {
            return "DefaultDurationMinutes must be greater than 0.";
        }

        if (description is { Length: > 2000 })
        {
            return "Description must not exceed 2000 characters.";
        }

        return null;
    }

    private Task<SportClass?> FindClassAsync(Guid classId, CancellationToken cancellationToken)
        => db.Classes.FirstOrDefaultAsync(item => item.ClassId == classId, cancellationToken);

    private async Task<ClassResponse> ToResponseAsync(SportClass sportClass, CancellationToken cancellationToken)
    {
        var sport = await db.Activities
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ActivityId == sportClass.SportId, cancellationToken);

        return new ClassResponse
        {
            ClassId = sportClass.ClassId,
            ClassNumber = sportClass.ClassNumber,
            SportId = sportClass.SportId,
            SportName = sport?.Name ?? string.Empty,
            SportIsActive = sport?.IsActive ?? false,
            ClassName = sportClass.ClassName,
            Description = sportClass.Description,
            Level = sportClass.Level,
            RegistrationType = sportClass.RegistrationType,
            DefaultCapacity = sportClass.MaxMembers,
            DefaultDurationMinutes = sportClass.DurationMinutes,
            Status = sportClass.Status,
            SessionCount = await db.ClassSessions.CountAsync(
                session => session.ClassId == sportClass.ClassId,
                cancellationToken),
            CreatedAt = sportClass.CreatedAt,
        };
    }

    private static IOrderedQueryable<SportClass> ApplySort(
        IQueryable<SportClass> classes,
        string? sortBy,
        string? sortDirection)
    {
        var descending = string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        return sortBy?.ToLowerInvariant() switch
        {
            "classnumber" => descending
                ? classes.OrderByDescending(item => item.ClassNumber)
                : classes.OrderBy(item => item.ClassNumber),
            "createdat" => descending
                ? classes.OrderByDescending(item => item.CreatedAt)
                : classes.OrderBy(item => item.CreatedAt),
            _ => descending
                ? classes.OrderByDescending(item => item.ClassName)
                : classes.OrderBy(item => item.ClassName),
        };
    }
}
