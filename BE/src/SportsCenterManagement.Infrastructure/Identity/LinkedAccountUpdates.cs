using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Identity;

/// <summary>Stages linked-account changes for the profile's single SaveChanges transaction.</summary>
internal static class LinkedAccountUpdates
{
    public static async Task<IdentityResult> SetContactAsync(
        UserManager<ApplicationUser> manager, ApplicationUser user, string? email, string? phone)
    {
        if (email is not null)
        {
            var emailOwner = await manager.FindByEmailAsync(email);
            var nameOwner = await manager.FindByNameAsync(email);
            if (emailOwner is not null && emailOwner.Id != user.Id || nameOwner is not null && nameOwner.Id != user.Id)
                return IdentityResult.Failed(new IdentityError { Code = "DuplicateEmail", Description = "This email or username already belongs to another account." });
        }
        var oldEmail = user.Email;
        var oldName = user.UserName;
        if (email is not null)
        {
            user.Email = email;
            user.UserName = email;
        }

        var errors = new List<IdentityError>();
        foreach (var validator in manager.UserValidators)
        {
            var result = await validator.ValidateAsync(manager, user);
            if (!result.Succeeded) errors.AddRange(result.Errors);
        }
        if (errors.Count > 0)
        {
            user.Email = oldEmail;
            user.UserName = oldName;
            return IdentityResult.Failed(errors.ToArray());
        }

        user.NormalizedEmail = manager.NormalizeEmail(user.Email);
        user.NormalizedUserName = manager.NormalizeName(user.UserName);
        if (phone is not null && phone != user.PhoneNumber)
        {
            user.PhoneNumber = phone;
            user.PhoneNumberConfirmed = false;
        }
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        return IdentityResult.Success;
    }

    public static async Task<OperationResult> SetStatusAsync(
        SportsCenterDbContext db, UserManager<ApplicationUser> manager,
        string? userId, bool active, CancellationToken cancellationToken)
    {
        if (userId is null) return OperationResult.Success();
        var user = await manager.FindByIdAsync(userId);
        if (user is null)
            return OperationResult.Failure(AuthErrorCodes.ValidationError, "The linked account no longer exists.");
        if (await manager.IsInRoleAsync(user, BusinessRoles.CenterManager))
            return OperationResult.Failure(AuthErrorCodes.Forbidden, "Center Manager accounts cannot be changed through profile status operations.");

        user.AccountStatus = active ? "Active" : "Locked";
        user.LockoutEnd = active ? null : DateTimeOffset.UtcNow.AddYears(100);
        user.AccessFailedCount = 0;
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        if (!active)
        {
            var tokens = await db.UserTokens.Where(token => token.UserId == userId
                && token.LoginProvider == RefreshTokenService.LoginProvider).ToListAsync(cancellationToken);
            db.UserTokens.RemoveRange(tokens);
        }
        return OperationResult.Success();
    }
}
