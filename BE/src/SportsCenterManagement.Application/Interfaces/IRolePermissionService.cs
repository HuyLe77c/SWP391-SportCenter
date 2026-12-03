using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Roles;

namespace SportsCenterManagement.Application.Interfaces;

public interface IRolePermissionService
{
    Task<RolePermissionMatrixResponse> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Permissions of the roles the signed-in user holds (manager always full).</summary>
    Task<MyRolePermissionsResponse> GetForRolesAsync(
        IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default);

    /// <summary>True when any of the user's roles may perform the action on the module.</summary>
    Task<bool> IsAllowedAsync(
        IReadOnlyCollection<string> roles,
        string moduleKey,
        string actionName,
        CancellationToken cancellationToken = default);

    Task<OperationResult> SaveRoleAsync(
        string role,
        UpdateRolePermissionsRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
