using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Identity;

public sealed partial class IdentityAuthService
{
    public async Task<RegisterMemberResult> RegisterMemberAsync(
        RegisterMemberRequest request, string? ipAddress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var mutationLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var email = request.Email.Trim().ToLowerInvariant();
        var phone = NormalizePhone(request.PhoneNumber);
        var fullName = request.FullName.Trim();
        if (fullName.Length is < 2 or > 150 || !new EmailAddressAttribute().IsValid(email) || email.Length > 256
            || phone is null || request.Password.Length is < 8 or > 100
            || request.DateOfBirth > DateOnly.FromDateTime(DateTime.UtcNow)
            || request.Gender is not null && request.Gender is not ("Male" or "Female" or "Other"))
            return RegisterMemberResult.Failure(RegisterErrorCodes.ValidationError, "The registration details are invalid.");

        var conflict = await RegistrationConflictAsync(email, phone, cancellationToken);
        if (conflict is not null)
            return RegisterMemberResult.Failure(conflict.ErrorCode!, conflict.Detail!);

        var user = NewRegistrationUser(Guid.NewGuid().ToString(), email, phone);
        var errors = new List<IdentityError>();
        foreach (var validator in userManager.UserValidators)
        {
            var result = await validator.ValidateAsync(userManager, user);
            errors.AddRange(result.Errors);
        }
        foreach (var validator in userManager.PasswordValidators)
        {
            var result = await validator.ValidateAsync(userManager, user, request.Password);
            errors.AddRange(result.Errors);
        }
        if (errors.Count > 0)
            return RegisterMemberResult.Failure(RegisterErrorCodes.ValidationError, string.Join(" ", errors.Select(error => error.Description)));

        var pending = new PendingRegistration
        {
            UserId = user.Id,
            MemberId = Guid.NewGuid(),
            MemberNumber = $"MB-{DateTime.UtcNow:yyyyMMdd}-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant(),
            FullName = fullName, Email = email, PhoneNumber = phone,
            PasswordHash = userManager.PasswordHasher.HashPassword(user, request.Password),
            Gender = request.Gender, DateOfBirth = request.DateOfBirth,
        };
        var code = NewRegistrationCode(pending);
        var name = RegistrationSettingName(email);
        var setting = await db.Settings.SingleOrDefaultAsync(item => item.Name == name, cancellationToken);
        if (setting is null)
        {
            setting = new Setting { Name = name };
            db.Settings.Add(setting);
        }
        setting.ValueJson = JsonSerializer.Serialize(pending);
        setting.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            await emailSender.SendAsync(email, "Mã xác nhận đăng ký SportHub", BuildRegistrationEmail(fullName, code, pending.ExpiresAt), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogEmailFailure(logger, exception, email);
            db.Settings.Remove(setting);
            await db.SaveChangesAsync(cancellationToken);
            return RegisterMemberResult.Failure(RegisterErrorCodes.EmailDeliveryFailed, "The confirmation email could not be sent. Please register again.");
        }
        return RegisterMemberResult.Success(new RegisterMemberResponse
        {
            // These identifiers are reserved only; no account/profile exists until verification.
            UserId = pending.UserId, MemberId = pending.MemberId, MemberNumber = pending.MemberNumber,
            Email = email, FullName = fullName, RequiresEmailVerification = true, CodeExpiresAt = pending.ExpiresAt,
        });
    }

    public async Task<OperationResult> VerifyRegistrationAsync(
        VerifyRegistrationRequest request, string? ipAddress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var mutationLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var email = request.Email.Trim().ToLowerInvariant();
        var setting = await db.Settings.SingleOrDefaultAsync(item => item.Name == RegistrationSettingName(email), cancellationToken);
        if (setting is null) return await MissingRegistrationAsync(email);
        var pending = JsonSerializer.Deserialize<PendingRegistration>(setting.ValueJson);
        if (pending is null || pending.Email != email)
            return OperationResult.Failure(RegisterErrorCodes.CodeInvalid, "The registration is invalid.");
        if (pending.ExpiresAt <= DateTime.UtcNow)
        {
            db.Settings.Remove(setting);
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Failure(RegisterErrorCodes.CodeExpired, "The registration has expired. Please register again.");
        }
        if (pending.Attempts >= MaxRegistrationAttempts)
            return OperationResult.Failure(RegisterErrorCodes.TooManyAttempts, "Too many incorrect attempts. Request a new code.");
        if (!FixedTimeEquals(pending.CodeHash, HashOneTimeCode(email, request.Code.Trim())))
        {
            pending.Attempts++;
            setting.ValueJson = JsonSerializer.Serialize(pending);
            setting.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Failure(RegisterErrorCodes.CodeInvalid, "The confirmation code is incorrect.");
        }
        var conflict = await RegistrationConflictAsync(email, pending.PhoneNumber, cancellationToken);
        if (conflict is not null) return conflict;

        var user = NewRegistrationUser(pending.UserId, email, pending.PhoneNumber);
        user.PasswordHash = pending.PasswordHash;
        user.NormalizedEmail = userManager.NormalizeEmail(email);
        user.NormalizedUserName = userManager.NormalizeName(email);
        foreach (var validator in userManager.UserValidators)
        {
            var result = await validator.ValidateAsync(userManager, user);
            if (!result.Succeeded)
                return OperationResult.Failure(RegisterErrorCodes.ValidationError, string.Join(" ", result.Errors.Select(error => error.Description)));
        }
        var role = await db.Roles.SingleOrDefaultAsync(item => item.NormalizedName == userManager.NormalizeName(BusinessRoles.Member), cancellationToken);
        if (role is null)
        {
            role = new IdentityRole(BusinessRoles.Member) { NormalizedName = userManager.NormalizeName(BusinessRoles.Member) };
            db.Roles.Add(role);
        }
        var member = new Member
        {
            MemberId = pending.MemberId, MemberNumber = pending.MemberNumber, UserId = user.Id,
            FullName = pending.FullName, Email = email, PhoneNumber = pending.PhoneNumber,
            Gender = pending.Gender, DateOfBirth = pending.DateOfBirth, Status = "Active", CreatedAt = DateTime.UtcNow,
        };
        db.Users.Add(user);
        db.Members.Add(member);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
        db.Settings.Remove(setting);
        try
        {
            // One relational transaction creates both rows, assigns Member and consumes the OTP.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // No partial account can commit. Avoid saving staged entities from subsequent operations.
            db.ChangeTracker.Clear();
            return OperationResult.Failure(RegisterErrorCodes.ValidationError, "The registration changed or its identifiers are already used. Please try again.");
        }
        await auditWriter.TryWriteAsync(user.Id, "VerifyRegistration", "Member", member.MemberId,
            "Created the member account after email verification.", ipAddress, cancellationToken: cancellationToken);
        await notifications.TryPublishAsync(user.Id, NotificationTypes.AccountCreated, "Account created",
            "Your SportHub account is verified. Sign in to choose a membership plan and book a class.", "Member", member.MemberId, cancellationToken);
        return OperationResult.Success();
    }

    public async Task<OperationResult> ResendRegistrationCodeAsync(
        string email, string? ipAddress = null, CancellationToken cancellationToken = default)
    {
        await using var mutationLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var normalized = email.Trim().ToLowerInvariant();
        var setting = await db.Settings.SingleOrDefaultAsync(item => item.Name == RegistrationSettingName(normalized), cancellationToken);
        if (setting is null) return await MissingRegistrationAsync(normalized);
        var pending = JsonSerializer.Deserialize<PendingRegistration>(setting.ValueJson);
        if (pending is null) return OperationResult.Failure(RegisterErrorCodes.NotFound, "This registration was not found.");
        if (pending.ExpiresAt <= DateTime.UtcNow)
        {
            db.Settings.Remove(setting);
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Failure(RegisterErrorCodes.CodeExpired, "The registration has expired. Please register again.");
        }
        var previousJson = setting.ValueJson;
        var previousHash = pending.CodeHash;
        string code;
        do { code = NewRegistrationCode(pending); } while (pending.CodeHash == previousHash);
        setting.ValueJson = JsonSerializer.Serialize(pending);
        setting.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            await emailSender.SendAsync(normalized, "Mã xác nhận đăng ký SportHub", BuildRegistrationEmail(pending.FullName, code, pending.ExpiresAt), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogEmailFailure(logger, exception, normalized);
            setting.ValueJson = previousJson;
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Failure(RegisterErrorCodes.EmailDeliveryFailed, "The confirmation email could not be sent.");
        }
        return OperationResult.Success();
    }

    private async Task<OperationResult?> RegistrationConflictAsync(string email, string phone, CancellationToken cancellationToken)
    {
        if (await userManager.FindByEmailAsync(email) is not null || await userManager.FindByNameAsync(email) is not null
            || await db.Members.AnyAsync(item => item.Email == email, cancellationToken))
            return OperationResult.Failure(RegisterErrorCodes.EmailTaken, "This email is already registered.");
        if (await db.Members.AnyAsync(item => item.PhoneNumber == phone, cancellationToken))
            return OperationResult.Failure(RegisterErrorCodes.PhoneTaken, "This phone number is already registered.");
        return null;
    }

    private async Task<OperationResult> MissingRegistrationAsync(string email)
    {
        var user = await userManager.FindByEmailAsync(email);
        return user is { EmailConfirmed: true }
            ? OperationResult.Failure(RegisterErrorCodes.AlreadyVerified, "The account is already verified.")
            : OperationResult.Failure(RegisterErrorCodes.NotFound, "This registration was not found. Please register again.");
    }

    private ApplicationUser NewRegistrationUser(string id, string email, string phone) => new()
    {
        Id = id, UserName = email, Email = email, PhoneNumber = phone, EmailConfirmed = true,
        AccountStatus = "Active", CreatedAt = DateTime.UtcNow,
        SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString(),
        LockoutEnabled = userManager.Options.Lockout.AllowedForNewUsers,
    };

    private static string RegistrationSettingName(string email)
        => "pending_registration:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email)));

    private static string NewRegistrationCode(PendingRegistration pending)
    {
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        pending.CodeHash = HashOneTimeCode(pending.Email, code);
        pending.ExpiresAt = DateTime.UtcNow.AddMinutes(RegistrationCodeMinutes);
        pending.Attempts = 0;
        return code;
    }

    private sealed class PendingRegistration
    {
        public string UserId { get; set; } = string.Empty;
        public Guid MemberId { get; set; }
        public string MemberNumber { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string? Gender { get; set; }
        public DateOnly? DateOfBirth { get; set; }
        public string CodeHash { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public int Attempts { get; set; }
    }
}
