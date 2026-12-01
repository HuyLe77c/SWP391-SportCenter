using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Sports;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Scheduling;

public sealed class SportService(SportsCenterDbContext db, AuditWriter auditWriter) : ISportService
{
    private const string SportType = ScheduleRules.SportActivityType;

    public async Task<SportPageResponse> SearchAsync(
        SportQuery query,
        CancellationToken cancellationToken = default)
    {
        var sports = db.Activities.AsNoTracking().Where(item => item.ActivityType == SportType);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            sports = sports.Where(item => item.Name.Contains(term) || item.Code.Contains(term));
        }

        if (query.IsActive is { } isActive)
        {
            sports = sports.Where(item => item.IsActive == isActive);
        }

        var totalCount = await sports.CountAsync(cancellationToken);
        var items = await ApplySort(sports, query.SortBy, query.SortDirection)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(item => new SportResponse
            {
                SportId = item.ActivityId,
                Code = item.Code,
                Name = item.Name,
                Description = item.Description,
                IsActive = item.IsActive,
                ClassCount = db.Classes.Count(sportClass => sportClass.SportId == item.ActivityId),
                CreatedAt = item.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        return new SportPageResponse
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize),
        };
    }

    public async Task<SportResult> GetAsync(Guid sportId, CancellationToken cancellationToken = default)
    {
        var sport = await FindSportAsync(sportId, cancellationToken);
        return sport is null
            ? SportResult.Failure(SportErrorCodes.NotFound, "The sport was not found.")
            : SportResult.Success(await ToResponseAsync(sport, cancellationToken));
    }

    public async Task<SportResult> CreateAsync(
        CreateSportRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (name.Length is 0 or > 100)
        {
            return SportResult.Failure(
                SportErrorCodes.ValidationError,
                "Name is required and must not exceed 100 characters.");
        }

        var description = ScheduleRules.Trim(request.Description);
        if (description is { Length: > 1000 })
        {
            return SportResult.Failure(
                SportErrorCodes.ValidationError,
                "Description must not exceed 1000 characters.");
        }

        if (!string.IsNullOrWhiteSpace(request.Code) && ScheduleRules.NormalizeCode(request.Code) is null)
        {
            return SportResult.Failure(
                SportErrorCodes.ValidationError,
                "Code must use 2 to 30 letters, digits, '-' or '_'.");
        }

        var code = ScheduleRules.NormalizeCode(request.Code) ?? ScheduleRules.CreateCode("SPT", false);

        if (await db.Activities.AnyAsync(
                item => item.ActivityType == SportType && item.Code == code,
                cancellationToken))
        {
            return SportResult.Failure(
                SportErrorCodes.AlreadyExists,
                "Another sport already uses this code.");
        }

        if (await db.Activities.AnyAsync(
                item => item.ActivityType == SportType && item.Name == name,
                cancellationToken))
        {
            return SportResult.Failure(
                SportErrorCodes.AlreadyExists,
                "Another sport already uses this name.");
        }

        var sport = new Activity
        {
            ActivityId = Guid.NewGuid(),
            ActivityType = SportType,
            Code = code,
            Name = name,
            Description = description,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorUserId,
        };

        db.Activities.Add(sport);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return SportResult.Failure(
                SportErrorCodes.AlreadyExists,
                "The sport could not be created because its code is already used.");
        }

        var response = await ToResponseAsync(sport, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "CreateSport",
            "Sport",
            sport.ActivityId,
            "Sport created.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return SportResult.Success(response);
    }

    public async Task<SportResult> UpdateAsync(
        Guid sportId,
        UpdateSportRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var sport = await FindSportAsync(sportId, cancellationToken);
        if (sport is null)
        {
            return SportResult.Failure(SportErrorCodes.NotFound, "The sport was not found.");
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(sport, cancellationToken));
        var changed = false;

        if (request.Name is not null)
        {
            var name = request.Name.Trim();
            if (name.Length is 0 or > 100)
            {
                return SportResult.Failure(
                    SportErrorCodes.ValidationError,
                    "Name is required and must not exceed 100 characters.");
            }

            if (await db.Activities.AnyAsync(
                    item => item.ActivityType == SportType
                        && item.ActivityId != sportId
                        && item.Name == name,
                    cancellationToken))
            {
                return SportResult.Failure(
                    SportErrorCodes.AlreadyExists,
                    "Another sport already uses this name.");
            }

            sport.Name = name;
            changed = true;
        }

        if (request.Description is not null)
        {
            var description = ScheduleRules.Trim(request.Description);
            if (description is { Length: > 1000 })
            {
                return SportResult.Failure(
                    SportErrorCodes.ValidationError,
                    "Description must not exceed 1000 characters.");
            }

            sport.Description = description;
            changed = true;
        }

        if (!changed)
        {
            return SportResult.Success(await ToResponseAsync(sport, cancellationToken));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return SportResult.Failure(
                SportErrorCodes.ConcurrencyConflict,
                "The sport was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(sport, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "UpdateSport",
            "Sport",
            sport.ActivityId,
            "Sport profile updated.",
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return SportResult.Success(response);
    }

    public async Task<OperationResult> SetActiveAsync(
        Guid sportId,
        bool isActive,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var sport = await FindSportAsync(sportId, cancellationToken);
        if (sport is null)
        {
            return OperationResult.Failure(SportErrorCodes.NotFound, "The sport was not found.");
        }

        if (sport.IsActive == isActive)
        {
            return OperationResult.Success();
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(sport, cancellationToken));
        sport.IsActive = isActive;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure(
                SportErrorCodes.ConcurrencyConflict,
                "The sport was changed by someone else. Reload it and try again.");
        }

        await auditWriter.TryWriteAsync(
            actorUserId,
            isActive ? "ActivateSport" : "DeactivateSport",
            "Sport",
            sport.ActivityId,
            isActive
                ? "Sport activated for new classes."
                : "Sport deactivated. Existing classes and their history stay unchanged.",
            ipAddress,
            before,
            JsonSerializer.Serialize(await ToResponseAsync(sport, cancellationToken)),
            cancellationToken);

        return OperationResult.Success();
    }

    private Task<Activity?> FindSportAsync(Guid sportId, CancellationToken cancellationToken)
        => db.Activities.FirstOrDefaultAsync(
            item => item.ActivityId == sportId && item.ActivityType == SportType,
            cancellationToken);

    private async Task<SportResponse> ToResponseAsync(Activity sport, CancellationToken cancellationToken) => new()
    {
        SportId = sport.ActivityId,
        Code = sport.Code,
        Name = sport.Name,
        Description = sport.Description,
        IsActive = sport.IsActive,
        ClassCount = await db.Classes.CountAsync(
            sportClass => sportClass.SportId == sport.ActivityId,
            cancellationToken),
        CreatedAt = sport.CreatedAt,
    };

    private static IOrderedQueryable<Activity> ApplySort(
        IQueryable<Activity> sports,
        string? sortBy,
        string? sortDirection)
    {
        var descending = string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        return sortBy?.ToLowerInvariant() switch
        {
            "code" => descending
                ? sports.OrderByDescending(item => item.Code)
                : sports.OrderBy(item => item.Code),
            "createdat" => descending
                ? sports.OrderByDescending(item => item.CreatedAt)
                : sports.OrderBy(item => item.CreatedAt),
            _ => descending
                ? sports.OrderByDescending(item => item.Name)
                : sports.OrderBy(item => item.Name),
        };
    }
}
