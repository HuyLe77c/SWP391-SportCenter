namespace SportsCenterManagement.Application.Contracts.Roles;

/// <summary>
/// One module of the role matrix. The centre's four roles are fixed; the matrix only records
/// which modules each role may use, so a manager can hide a module from reception or coaches.
/// </summary>
public sealed class RolePermissionEntry
{
    public bool View { get; init; }

    public bool Create { get; init; }

    public bool Edit { get; init; }

    public bool Delete { get; init; }
}

public sealed class RolePermissionMatrixResponse
{
    public required IReadOnlyCollection<string> Modules { get; init; }

    public required IReadOnlyCollection<string> Roles { get; init; }

    /// <summary>Role name to module key to the four actions.</summary>
    public required IReadOnlyDictionary<string, IReadOnlyDictionary<string, RolePermissionEntry>> Matrix { get; init; }
}

/// <summary>The signed-in user's own permissions, so the UI can hide what the API refuses.</summary>
public sealed class MyRolePermissionsResponse
{
    public required IReadOnlyCollection<string> Roles { get; init; }

    public required IReadOnlyDictionary<string, RolePermissionEntry> Modules { get; init; }

    public required bool IsManager { get; init; }
}

public sealed class UpdateRolePermissionsRequest
{
    public required Dictionary<string, RolePermissionEntry> Modules { get; init; }
}

public static class RolePermissionModules
{
    public const string Members = "users";
    public const string Packages = "packages";
    public const string Classes = "classes";
    public const string Payments = "payments";
    public const string Reports = "reports";
    public const string Roles = "roles";
    public const string Audit = "audit";
    public const string CoachWorkspace = "coach";
    public const string Operations = "operations";

    public static readonly string[] All =
        [Members, Packages, Classes, Payments, Reports, Roles, Audit, CoachWorkspace, Operations];
}

public static class RolePermissionErrorCodes
{
    public const string RoleUnknown = "ROLE_UNKNOWN";
    public const string ModuleUnknown = "ROLE_MODULE_UNKNOWN";
    public const string RoleProtected = "ROLE_PROTECTED";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string ModuleForbidden = "MODULE_FORBIDDEN";
}
