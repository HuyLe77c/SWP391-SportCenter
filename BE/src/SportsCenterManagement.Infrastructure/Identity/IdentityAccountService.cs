using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Identity;

public sealed class IdentityAccountService(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    RefreshTokenService refreshTokens,
    AuditWriter auditWriter) : IAccountService
{
    public async Task<OperationResult> LockAsync(
        string userId,
        string? reason,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId == userId)
        {
            return OperationResult.Failure(
                AuthErrorCodes.SelfOperationForbidden,
                "You cannot lock your own account.");
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return AccountNotFound();
        }

        if (await IsLastActiveManagerAsync(user))
        {
            return OperationResult.Failure(
                AuthErrorCodes.ValidationError,
                "The last active Center Manager cannot be locked.");
        }

        if (user.AccountStatus != "Locked")
        {
            user.AccountStatus = "Locked";
            user.LockoutEnd = DateTimeOffset.UtcNow.AddYears(100);
            var update = await userManager.UpdateAsync(user);
            if (!update.Succeeded)
            {
                return FailureFrom(update);
            }
        }

        await refreshTokens.RevokeAllAsync(user.Id, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "LockAccount",
            "User",
            TargetId(user.Id),
            reason ?? "Account locked by an administrator.",
            ipAddress,
            cancellationToken: cancellationToken);

        return OperationResult.Success();
    }

    public async Task<OperationResult> UnlockAsync(
        string userId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return AccountNotFound();
        }

        if (user.AccountStatus == "Active" && user.LockoutEnd is null && user.AccessFailedCount == 0)
        {
            return OperationResult.Success();
        }

        user.AccountStatus = "Active";
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        var update = await userManager.UpdateAsync(user);
        if (!update.Succeeded)
        {
            return FailureFrom(update);
        }

        await auditWriter.TryWriteAsync(
            actorUserId,
            "UnlockAccount",
            "User",
            TargetId(user.Id),
            "Account unlocked by an administrator.",
            ipAddress,
            cancellationToken: cancellationToken);

        return OperationResult.Success();
    }

    public async Task<OperationResult> ReplaceRolesAsync(
        string userId,
        IReadOnlyCollection<string> roles,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId == userId)
        {
            return OperationResult.Failure(
                AuthErrorCodes.SelfOperationForbidden,
                "You cannot change your own roles.");
        }

        var desired = roles.Distinct(StringComparer.Ordinal).ToArray();
        if (desired.Length == 0)
        {
            return OperationResult.Failure(AuthErrorCodes.ValidationError, "At least one role is required.");
        }

        var unknown = desired.Where(role => !BusinessRoles.All.Contains(role, StringComparer.Ordinal)).ToArray();
        if (unknown.Length > 0)
        {
            return OperationResult.Failure(
                AuthErrorCodes.ValidationError,
                $"Unknown role: {string.Join(", ", unknown)}.");
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return AccountNotFound();
        }

        var current = await userManager.GetRolesAsync(user);
        var toRemove = current.Except(desired, StringComparer.Ordinal).ToArray();
        var toAdd = desired.Except(current, StringComparer.Ordinal).ToArray();
        if (toRemove.Length == 0 && toAdd.Length == 0)
        {
            return OperationResult.Success();
        }

        if (toRemove.Contains(BusinessRoles.CenterManager, StringComparer.Ordinal)
            && await IsLastActiveManagerAsync(user))
        {
            return OperationResult.Failure(
                AuthErrorCodes.ValidationError,
                "The last active Center Manager must keep the CenterManager role.");
        }

        var ensureRoles = await EnsureRolesExistAsync(toAdd);
        if (ensureRoles is not null)
        {
            return ensureRoles;
        }

        if (toRemove.Length > 0)
        {
            var remove = await userManager.RemoveFromRolesAsync(user, toRemove);
            if (!remove.Succeeded)
            {
                return FailureFrom(remove);
            }
        }

        if (toAdd.Length > 0)
        {
            var add = await userManager.AddToRolesAsync(user, toAdd);
            if (!add.Succeeded)
            {
                return FailureFrom(add);
            }
        }

        await refreshTokens.RevokeAllAsync(user.Id, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "AssignRoles",
            "User",
            TargetId(user.Id),
            "Roles changed by an administrator.",
            ipAddress,
            JsonSerializer.Serialize(current),
            JsonSerializer.Serialize(desired),
            cancellationToken);

        return OperationResult.Success();
    }

    public async Task<OperationResult> RevokeSessionsAsync(
        string userId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return AccountNotFound();
        }

        await refreshTokens.RevokeAllAsync(user.Id, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "RevokeSessions",
            "User",
            TargetId(user.Id),
            "Sessions revoked.",
            ipAddress,
            cancellationToken: cancellationToken);

        return OperationResult.Success();
    }

    private async Task<bool> IsLastActiveManagerAsync(ApplicationUser user)
    {
        if (!await userManager.IsInRoleAsync(user, BusinessRoles.CenterManager))
        {
            return false;
        }

        var managers = await userManager.GetUsersInRoleAsync(BusinessRoles.CenterManager);
        return managers.All(manager => manager.Id == user.Id || manager.AccountStatus != "Active");
    }

    private async Task<OperationResult?> EnsureRolesExistAsync(IReadOnlyCollection<string> roles)
    {
        foreach (var role in roles)
        {
            if (await roleManager.RoleExistsAsync(role))
            {
                continue;
            }

            var created = await roleManager.CreateAsync(new IdentityRole(role));
            if (!created.Succeeded)
            {
                return FailureFrom(created);
            }
        }

        return null;
    }

    private static OperationResult AccountNotFound()
        => OperationResult.Failure(AuthErrorCodes.AccountNotFound, "The account was not found.");

    private static OperationResult FailureFrom(IdentityResult result)
        => OperationResult.Failure(
            AuthErrorCodes.ValidationError,
            string.Join(" ", result.Errors.Select(error => error.Description)));

    private static Guid? TargetId(string userId)
        => Guid.TryParse(userId, out var recordId) ? recordId : null;
}
