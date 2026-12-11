using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Rooms;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Scheduling;

public sealed class RoomService(SportsCenterDbContext db, AuditWriter auditWriter) : IRoomService
{
    public async Task<RoomPageResponse> SearchAsync(
        RoomQuery query,
        CancellationToken cancellationToken = default)
    {
        var rooms = db.Rooms.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            rooms = rooms.Where(item => item.Name.Contains(term) || item.Code.Contains(term));
        }

        if (query.IsActive is { } isActive)
        {
            rooms = rooms.Where(item => item.IsActive == isActive);
        }

        if (query.MinCapacity is { } minCapacity)
        {
            rooms = rooms.Where(item => item.Capacity >= minCapacity);
        }

        var totalCount = await rooms.CountAsync(cancellationToken);
        var items = await ApplySort(rooms, query.SortBy, query.SortDirection)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(item => ToResponse(item))
            .ToListAsync(cancellationToken);

        return new RoomPageResponse
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize),
        };
    }

    public async Task<RoomResult> GetAsync(Guid roomId, CancellationToken cancellationToken = default)
    {
        var room = await db.Rooms
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.RoomId == roomId, cancellationToken);

        return room is null
            ? RoomResult.Failure(RoomErrorCodes.NotFound, "The room was not found.")
            : RoomResult.Success(ToResponse(room));
    }

    public async Task<RoomResult> CreateAsync(
        CreateRoomRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (name.Length is 0 or > 150)
        {
            return RoomResult.Failure(
                RoomErrorCodes.ValidationError,
                "Name is required and must not exceed 150 characters.");
        }

        if (request.Capacity < 1)
        {
            return RoomResult.Failure(
                RoomErrorCodes.ValidationError,
                "Capacity must be at least 1.");
        }

        var description = ScheduleRules.Trim(request.Description);
        if (description is { Length: > 2000 })
        {
            return RoomResult.Failure(
                RoomErrorCodes.ValidationError,
                "Description must not exceed 2000 characters.");
        }

        if (!string.IsNullOrWhiteSpace(request.Code) && ScheduleRules.NormalizeCode(request.Code) is null)
        {
            return RoomResult.Failure(
                RoomErrorCodes.ValidationError,
                "Code must use 2 to 30 letters, digits, '-' or '_'.");
        }

        var code = ScheduleRules.NormalizeCode(request.Code) ?? ScheduleRules.CreateCode("RM", false);

        if (await db.Rooms.AnyAsync(item => item.Code == code, cancellationToken))
        {
            return RoomResult.Failure(
                RoomErrorCodes.AlreadyExists,
                "Another room already uses this code.");
        }

        if (await db.Rooms.AnyAsync(item => item.Name == name, cancellationToken))
        {
            return RoomResult.Failure(
                RoomErrorCodes.AlreadyExists,
                "Another room already uses this name.");
        }

        var room = new Room
        {
            RoomId = Guid.NewGuid(),
            Code = code,
            Name = name,
            Capacity = request.Capacity,
            Description = description,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        db.Rooms.Add(room);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return RoomResult.Failure(
                RoomErrorCodes.AlreadyExists,
                "The room could not be created because its code is already used.");
        }

        var response = ToResponse(room);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "CreateRoom",
            "Room",
            room.RoomId,
            "Room created.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return RoomResult.Success(response);
    }

    public async Task<RoomResult> UpdateAsync(
        Guid roomId,
        UpdateRoomRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var room = await FindRoomAsync(roomId, cancellationToken);
        if (room is null)
        {
            return RoomResult.Failure(RoomErrorCodes.NotFound, "The room was not found.");
        }

        var before = JsonSerializer.Serialize(ToResponse(room));
        var changed = false;

        if (request.Name is not null)
        {
            var name = request.Name.Trim();
            if (name.Length is 0 or > 150)
            {
                return RoomResult.Failure(
                    RoomErrorCodes.ValidationError,
                    "Name is required and must not exceed 150 characters.");
            }

            if (await db.Rooms.AnyAsync(
                    item => item.RoomId != roomId && item.Name == name,
                    cancellationToken))
            {
                return RoomResult.Failure(
                    RoomErrorCodes.AlreadyExists,
                    "Another room already uses this name.");
            }

            room.Name = name;
            changed = true;
        }

        if (request.Capacity is { } capacity)
        {
            if (capacity < 1)
            {
                return RoomResult.Failure(
                    RoomErrorCodes.ValidationError,
                    "Capacity must be at least 1.");
            }

            // A smaller room would leave upcoming sessions over capacity.
            if (capacity < room.Capacity && await db.ClassSessions.AnyAsync(
                    session => session.RoomId == roomId
                        && session.Status != ScheduleRules.Cancelled
                        && session.EndAt > DateTime.UtcNow
                        && session.Capacity > capacity,
                    cancellationToken))
            {
                return RoomResult.Failure(
                    RoomErrorCodes.AlreadyExists,
                    "Cannot lower the capacity below an upcoming session already booked into this room.");
            }

            room.Capacity = capacity;
            changed = true;
        }

        if (request.Description is not null)
        {
            var description = ScheduleRules.Trim(request.Description);
            if (description is { Length: > 2000 })
            {
                return RoomResult.Failure(
                    RoomErrorCodes.ValidationError,
                    "Description must not exceed 2000 characters.");
            }

            room.Description = description;
            changed = true;
        }

        if (!changed)
        {
            return RoomResult.Success(ToResponse(room));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return RoomResult.Failure(
                RoomErrorCodes.ConcurrencyConflict,
                "The room was changed by someone else. Reload it and try again.");
        }

        var response = ToResponse(room);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "UpdateRoom",
            "Room",
            room.RoomId,
            "Room profile updated.",
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return RoomResult.Success(response);
    }

    public async Task<OperationResult> SetActiveAsync(
        Guid roomId,
        bool isActive,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var room = await FindRoomAsync(roomId, cancellationToken);
        if (room is null)
        {
            return OperationResult.Failure(RoomErrorCodes.NotFound, "The room was not found.");
        }

        // Only deactivation is blocked by upcoming sessions. Reactivating an
        // inactive room must always be possible.
        if (!isActive && await db.ClassSessions.AnyAsync(
                session => session.RoomId == roomId
                    && session.Status != ScheduleRules.Cancelled
                    && session.EndAt > DateTime.UtcNow,
                cancellationToken))
        {
            return OperationResult.Failure(
                RoomErrorCodes.AlreadyExists,
                "Cannot deactivate a room that has upcoming scheduled sessions.");
        }

        if (room.IsActive == isActive)
        {
            return OperationResult.Success();
        }

        var before = JsonSerializer.Serialize(ToResponse(room));
        room.IsActive = isActive;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure(
                RoomErrorCodes.ConcurrencyConflict,
                "The room was changed by someone else. Reload it and try again.");
        }

        await auditWriter.TryWriteAsync(
            actorUserId,
            isActive ? "ActivateRoom" : "DeactivateRoom",
            "Room",
            room.RoomId,
            isActive
                ? "Room activated for scheduling."
                : "Room deactivated. Existing sessions and their history stay unchanged.",
            ipAddress,
            before,
            JsonSerializer.Serialize(ToResponse(room)),
            cancellationToken);

        return OperationResult.Success();
    }

    public async Task<OperationResult> DeleteAsync(
        Guid roomId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var room = await FindRoomAsync(roomId, cancellationToken);
        if (room is null)
        {
            return OperationResult.Failure(RoomErrorCodes.NotFound, "The room was not found.");
        }

        if (await db.ClassSessions.AnyAsync(
                session => session.RoomId == roomId
                    && session.Status != ScheduleRules.Cancelled
                    && session.EndAt > DateTime.UtcNow,
                cancellationToken))
        {
            return OperationResult.Failure(
                RoomErrorCodes.AlreadyExists,
                "Cannot delete a room that has upcoming scheduled sessions.");
        }

        var before = JsonSerializer.Serialize(ToResponse(room));
        db.Rooms.Remove(room);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure(
                RoomErrorCodes.ConcurrencyConflict,
                "The room was changed by someone else. Reload it and try again.");
        }
        catch (DbUpdateException)
        {
            return OperationResult.Failure(
                RoomErrorCodes.AlreadyExists,
                "The room cannot be deleted because it is referenced by other records.");
        }

        await auditWriter.TryWriteAsync(
            actorUserId,
            "DeleteRoom",
            "Room",
            room.RoomId,
            "Room deleted.",
            ipAddress,
            before,
            null,
            cancellationToken);

        return OperationResult.Success();
    }

    private Task<Room?> FindRoomAsync(Guid roomId, CancellationToken cancellationToken)
        => db.Rooms.FirstOrDefaultAsync(item => item.RoomId == roomId, cancellationToken);

    private static RoomResponse ToResponse(Room room) => new()
    {
        RoomId = room.RoomId,
        Code = room.Code,
        Name = room.Name,
        Capacity = room.Capacity,
        Description = room.Description,
        IsActive = room.IsActive,
        CreatedAt = room.CreatedAt,
    };

    private static IOrderedQueryable<Room> ApplySort(
        IQueryable<Room> rooms,
        string? sortBy,
        string? sortDirection)
    {
        var descending = string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        return sortBy?.ToLowerInvariant() switch
        {
            "code" => descending
                ? rooms.OrderByDescending(item => item.Code)
                : rooms.OrderBy(item => item.Code),
            "capacity" => descending
                ? rooms.OrderByDescending(item => item.Capacity)
                : rooms.OrderBy(item => item.Capacity),
            "createdat" => descending
                ? rooms.OrderByDescending(item => item.CreatedAt)
                : rooms.OrderBy(item => item.CreatedAt),
            _ => descending
                ? rooms.OrderByDescending(item => item.Name)
                : rooms.OrderBy(item => item.Name),
        };
    }
}

