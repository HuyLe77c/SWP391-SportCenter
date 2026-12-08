using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Roles;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Roles;

/// <summary>
/// Chapter 13.2 role matrix. The four business roles are fixed by the system; this service only
/// stores which module each role may open and which actions it may perform inside it. The matrix
/// is one JSON document in the settings table so a change is atomic and audited.
/// </summary>
public sealed class RolePermissionService(
    SportsCenterDbContext db,
    AuditWriter auditWriter,
    IMemoryCache cache) : IRolePermissionService
{
    private const string SettingName = "role_permissions";
    private const string CacheKey = "role-permissions:matrix";
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(30);

    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<RolePermissionMatrixResponse> GetAsync(CancellationToken cancellationToken = default)
    {
        var matrix = await LoadMatrixAsync(cancellationToken);

        return new RolePermissionMatrixResponse
        {
            Modules = RolePermissionModules.All,
            Roles = BusinessRoles.All,
            Matrix = matrix,
        };
    }

    public async Task<MyRolePermissionsResponse> GetForRolesAsync(
        IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default)
    {
        var heldRoles = BusinessRoles.All.Where(role => roles.Contains(role, StringComparer.Ordinal)).ToList();
        var isManager = heldRoles.Contains(BusinessRoles.CenterManager);
        var matrix = await LoadMatrixAsync(cancellationToken);

        var modules = new Dictionary<string, RolePermissionEntry>(StringComparer.Ordinal);
        foreach (var module in RolePermissionModules.All)
        {
            var entry = new RolePermissionEntry
            {
                View = isManager || heldRoles.Any(role => matrix[role][module].View),
                Create = isManager || heldRoles.Any(role => matrix[role][module].Create),
                Edit = isManager || heldRoles.Any(role => matrix[role][module].Edit),
                Delete = isManager || heldRoles.Any(role => matrix[role][module].Delete),
            };
            modules[module] = entry;
        }

        return new MyRolePermissionsResponse
        {
            Roles = heldRoles,
            Modules = modules,
            IsManager = isManager,
        };
    }

    public async Task<bool> IsAllowedAsync(
        IReadOnlyCollection<string> roles,
        string moduleKey,
        string actionName,
        CancellationToken cancellationToken = default)
    {
        if (roles.Contains(BusinessRoles.CenterManager, StringComparer.Ordinal))
        {
            return true;
        }

        if (!RolePermissionModules.All.Contains(moduleKey))
        {
            return true;
        }

        var matrix = await LoadMatrixAsync(cancellationToken);

        foreach (var role in BusinessRoles.All)
        {
            if (!roles.Contains(role, StringComparer.Ordinal))
            {
                continue;
            }

            var entry = matrix[role][moduleKey];
            var allowed = actionName switch
            {
                "view" => entry.View,
                "create" => entry.Create,
                "edit" => entry.Edit,
                "delete" => entry.Delete,
                _ => true,
            };

            if (allowed)
            {
                return true;
            }
        }

        return false;
    }

    private async Task<Dictionary<string, IReadOnlyDictionary<string, RolePermissionEntry>>> LoadMatrixAsync(
        CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(CacheKey, out Dictionary<string, IReadOnlyDictionary<string, RolePermissionEntry>>? cached)
            && cached is not null)
        {
            return cached;
        }

        var stored = await LoadStoredAsync(cancellationToken);
        var matrix = BuildMatrix(stored);
        cache.Set(CacheKey, matrix, CacheLifetime);
        return matrix;
    }

    public async Task<OperationResult> SaveRoleAsync(
        string role,
        UpdateRolePermissionsRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!BusinessRoles.All.Contains(role, StringComparer.Ordinal))
        {
            return OperationResult.Failure(RolePermissionErrorCodes.RoleUnknown, "The role does not exist.");
        }

        if (role == BusinessRoles.CenterManager)
        {
            return OperationResult.Failure(
                RolePermissionErrorCodes.RoleProtected,
                "The centre manager keeps full access and cannot be restricted.");
        }

        if (request.Modules is null || request.Modules.Count == 0)
        {
            return OperationResult.Failure(
                RolePermissionErrorCodes.ValidationError,
                "At least one module must be provided.");
        }

        var unknown = request.Modules.Keys.FirstOrDefault(key => !RolePermissionModules.All.Contains(key));
        if (unknown is not null)
        {
            return OperationResult.Failure(
                RolePermissionErrorCodes.ModuleUnknown,
                $"Unknown module '{unknown}'.");
        }

        var stored = await LoadStoredAsync(cancellationToken);
        stored[role] = request.Modules.ToDictionary(
            pair => pair.Key,
            pair => new RolePermissionEntry
            {
                View = pair.Value.View,
                Create = pair.Value.Create,
                Edit = pair.Value.Edit,
                Delete = pair.Value.Delete,
            });

        var payload = JsonSerializer.Serialize(stored);
        var setting = await db.Settings.FirstOrDefaultAsync(item => item.Name == SettingName, cancellationToken);
        if (setting is null)
        {
            db.Settings.Add(new Setting
            {
                Name = SettingName,
                ValueJson = payload,
                UpdatedAt = DateTime.UtcNow,
                UpdatedBy = actorUserId,
            });
        }
        else
        {
            setting.ValueJson = payload;
            setting.UpdatedAt = DateTime.UtcNow;
            setting.UpdatedBy = actorUserId;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure(
                RolePermissionErrorCodes.ValidationError,
                "The matrix was changed by someone else. Reload it and try again.");
        }

        cache.Remove(CacheKey);

        await auditWriter.TryWriteAsync(
            actorUserId,
            "UpdateRolePermissions",
            "RolePermissions",
            null,
            $"Role permissions updated for {role}.",
            ipAddress,
            null,
            payload,
            cancellationToken);

        return OperationResult.Success();
    }

    private async Task<Dictionary<string, Dictionary<string, RolePermissionEntry>>> LoadStoredAsync(
        CancellationToken cancellationToken)
    {
        var json = await db.Settings
            .AsNoTracking()
            .Where(item => item.Name == SettingName)
            .Select(item => item.ValueJson)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, Dictionary<string, RolePermissionEntry>>(StringComparer.Ordinal);
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, RolePermissionEntry>>>(
                    json,
                    ReadOptions)
                ?? new Dictionary<string, Dictionary<string, RolePermissionEntry>>(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new Dictionary<string, Dictionary<string, RolePermissionEntry>>(StringComparer.Ordinal);
        }
    }

    private static Dictionary<string, IReadOnlyDictionary<string, RolePermissionEntry>> BuildMatrix(
        Dictionary<string, Dictionary<string, RolePermissionEntry>> stored)
    {
        var matrix = new Dictionary<string, IReadOnlyDictionary<string, RolePermissionEntry>>(StringComparer.Ordinal);

        foreach (var role in BusinessRoles.All)
        {
            var defaults = DefaultsFor(role);
            if (stored.TryGetValue(role, out var overrides))
            {
                foreach (var pair in overrides)
                {
                    if (RolePermissionModules.All.Contains(pair.Key))
                    {
                        defaults[pair.Key] = pair.Value;
                    }
                }
            }

            matrix[role] = defaults;
        }

        return matrix;
    }

    private static Dictionary<string, RolePermissionEntry> DefaultsFor(string role)
    {
        var all = RolePermissionModules.All.ToDictionary(
            module => module,
            _ => new RolePermissionEntry { View = true, Create = true, Edit = true, Delete = true });

        var none = RolePermissionModules.All.ToDictionary(
            module => module,
            _ => new RolePermissionEntry());

        if (role == BusinessRoles.CenterManager)
        {
            return all;
        }

        if (role == BusinessRoles.Receptionist)
        {
            return new Dictionary<string, RolePermissionEntry>
            {
                [RolePermissionModules.Members] = new() { View = true, Create = true, Edit = true },
                [RolePermissionModules.Packages] = new() { View = true, Create = true, Edit = true },
                [RolePermissionModules.Classes] = new() { View = true },
                [RolePermissionModules.Payments] = new() { View = true, Create = true, Edit = true },
                [RolePermissionModules.Reports] = new(),
                [RolePermissionModules.Roles] = new(),
                [RolePermissionModules.Audit] = new(),
                [RolePermissionModules.CoachWorkspace] = new(),
                [RolePermissionModules.Operations] = new() { View = true, Create = true, Edit = true },
            };
        }

        if (role == BusinessRoles.Coach)
        {
            return new Dictionary<string, RolePermissionEntry>
            {
                [RolePermissionModules.Members] = new() { View = true },
                [RolePermissionModules.Packages] = new() { View = true },
                [RolePermissionModules.Classes] = new() { View = true },
                [RolePermissionModules.Payments] = new(),
                [RolePermissionModules.Reports] = new() { View = true },
                [RolePermissionModules.Roles] = new(),
                [RolePermissionModules.Audit] = new(),
                [RolePermissionModules.CoachWorkspace] = new() { View = true, Create = true, Edit = true },
                [RolePermissionModules.Operations] = new() { View = true, Create = true, Edit = true },
            };
        }

        if (role == BusinessRoles.Member)
        {
            return new Dictionary<string, RolePermissionEntry>
            {
                [RolePermissionModules.Members] = new() { View = true, Edit = true },
                [RolePermissionModules.Packages] = new() { View = true },
                [RolePermissionModules.Classes] = new() { View = true },
                [RolePermissionModules.Operations] = new() { View = true, Create = true, Edit = true },
                [RolePermissionModules.Payments] = new() { View = true, Create = true },
                [RolePermissionModules.Reports] = new(),
                [RolePermissionModules.Roles] = new(),
                [RolePermissionModules.Audit] = new(),
                [RolePermissionModules.CoachWorkspace] = new(),
            };
        }

        return none;
    }
}
