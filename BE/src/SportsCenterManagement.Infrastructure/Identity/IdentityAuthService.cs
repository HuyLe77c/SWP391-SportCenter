using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Identity;

public sealed partial class IdentityAuthService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    JwtTokenIssuer tokenIssuer,
    RefreshTokenService refreshTokens,
    IEmailSender emailSender,
    IOptions<PasswordResetOptions> passwordResetOptions,
    AuditWriter auditWriter,
    SportsCenterDbContext db,
    NotificationPublisher notifications,
    ILogger<IdentityAuthService> logger) : IAuthService
{
    private const string PasswordMismatchError = "PasswordMismatch";
    private const string InvalidTokenError = "InvalidToken";
    // Users.AccountStatus is varchar(10) in the deployed schema.
    private const string RegistrationPendingStatus = "Pending";
    private const int RegistrationCodeMinutes = 10;
    private const int MaxRegistrationAttempts = 5;
    private const int PasswordResetCodeMinutes = 10;
    private const int MaxPasswordResetAttempts = 5;

    private readonly PasswordResetOptions _passwordReset = passwordResetOptions.Value;

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByNameAsync(request.Login)
            ?? await userManager.FindByEmailAsync(request.Login);
        if (user is null || !user.EmailConfirmed)
        {
            return LoginResult.InvalidCredentials();
        }

        // Chapter 25.1: locked and disabled accounts are rejected with their own business code.
        if (user.AccountStatus == "Locked")
        {
            return LoginResult.AccountLocked();
        }

        if (user.AccountStatus != "Active")
        {
            return LoginResult.AccountDisabled();
        }

        var signInResult = await signInManager.CheckPasswordSignInAsync(
            user,
            request.Password,
            lockoutOnFailure: true);
        if (signInResult.IsLockedOut)
        {
            return LoginResult.AccountLocked();
        }

        if (!signInResult.Succeeded)
        {
            return LoginResult.InvalidCredentials();
        }

        var roles = await userManager.GetRolesAsync(user);
        var refreshToken = await refreshTokens.IssueAsync(user.Id, cancellationToken);
        return LoginResult.Success(tokenIssuer.Create(user, roles.ToArray(), refreshToken));
    }

    public async Task<LoginResult> RefreshAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var issued = await refreshTokens.RotateAsync(request.RefreshToken, cancellationToken);
        if (issued is null)
        {
            return LoginResult.InvalidRefreshToken();
        }

        var user = await userManager.FindByIdAsync(issued.UserId);
        if (user is null || user.AccountStatus != "Active" || !user.EmailConfirmed)
        {
            await refreshTokens.RevokeAllAsync(issued.UserId, cancellationToken);
            return LoginResult.InvalidRefreshToken();
        }

        var roles = await userManager.GetRolesAsync(user);
        return LoginResult.Success(tokenIssuer.Create(user, roles.ToArray(), issued));
    }

    public async Task LogoutAsync(
        string userId,
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await refreshTokens.RevokeAsync(request.RefreshToken, userId, cancellationToken);
    }

    public async Task<CurrentUserResponse?> GetCurrentUserAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null || user.AccountStatus != "Active")
        {
            return null;
        }

        var roles = await userManager.GetRolesAsync(user);
        var member = await db.Members
            .Where(item => item.UserId == userId)
            .Select(item => new { item.MemberId, item.FullName })
            .FirstOrDefaultAsync(cancellationToken);
        var employee = await db.Employees
            .Where(item => item.UserId == userId)
            .Select(item => new { item.EmployeeId, item.FullName })
            .FirstOrDefaultAsync(cancellationToken);

        return new CurrentUserResponse
        {
            UserId = user.Id,
            UserName = user.UserName ?? user.Id,
            Email = user.Email ?? string.Empty,
            FullName = member?.FullName ?? employee?.FullName,
            Status = user.AccountStatus,
            Roles = roles.ToArray(),
            MemberId = member?.MemberId,
            EmployeeId = employee?.EmployeeId,
            CreatedAt = DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc),
        };
    }

    public async Task<OperationResult> ChangePasswordAsync(
        string userId,
        ChangePasswordRequest request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByIdAsync(userId);
        if (user is null || user.AccountStatus != "Active")
        {
            return OperationResult.Failure(
                AuthErrorCodes.InvalidCredentials,
                "The current account is not available.");
        }

        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
        {
            return OperationResult.Failure(
                AuthErrorCodes.ValidationError,
                "The new password must differ from the current password.");
        }

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (result.Succeeded)
        {
            await auditWriter.TryWriteAsync(
                user.Id,
                "ChangePassword",
                "User",
                TargetId(user.Id),
                "Password changed by the account owner.",
                ipAddress,
                cancellationToken: cancellationToken);
            await TryRevokeRefreshTokensAsync(user.Id, cancellationToken);
            return OperationResult.Success();
        }

        if (result.Errors.Any(error => error.Code == PasswordMismatchError))
        {
            return OperationResult.Failure(
                AuthErrorCodes.InvalidCredentials,
                "The current password is invalid.");
        }

        return OperationResult.Failure(
            AuthErrorCodes.ValidationError,
            string.Join(" ", result.Errors.Select(error => error.Description)));
    }

    public async Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null || user.AccountStatus != "Active" || !user.EmailConfirmed)
        {
            return;
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var recipient = (user.Email ?? email.Trim()).ToLowerInvariant();
        var link = $"{_passwordReset.ResetUrl}?email={Uri.EscapeDataString(recipient)}&token={Uri.EscapeDataString(token)}";
        var (code, expiresAt) = await IssuePasswordResetCodeAsync(recipient, cancellationToken);
        var body = BuildPasswordResetEmail(user.UserName ?? recipient, code, expiresAt, link);

        try
        {
            await emailSender.SendAsync(recipient, "Mã đặt lại mật khẩu SportHub", body, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogEmailFailure(logger, exception, recipient);
        }
    }

    public async Task<OperationResult> ResetPasswordAsync(
        ResetPasswordRequest request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || user.AccountStatus != "Active")
        {
            return InvalidResetToken();
        }

        var result = await userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            return result.Errors.Any(error => error.Code == InvalidTokenError)
                ? InvalidResetToken()
                : OperationResult.Failure(
                    AuthErrorCodes.ValidationError,
                    string.Join(" ", result.Errors.Select(error => error.Description)));
        }

        await auditWriter.TryWriteAsync(
            user.Id,
            "ResetPassword",
            "User",
            TargetId(user.Id),
            "Password reset with a single-use email token.",
            ipAddress,
            cancellationToken: cancellationToken);
        await RemoveOneTimeCodeAsync(PasswordResetSettingName(request.Email.Trim().ToLowerInvariant()), cancellationToken);
        await TryRevokeRefreshTokensAsync(user.Id, cancellationToken);
        return OperationResult.Success();
    }

    public async Task<OperationResult> ResetPasswordWithCodeAsync(
        ResetPasswordWithCodeRequest request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = request.Email.Trim().ToLowerInvariant();
        var code = request.Code.Trim();
        var user = await userManager.FindByEmailAsync(email);
        if (user is null || user.AccountStatus != "Active")
        {
            return InvalidResetToken();
        }

        var settingName = PasswordResetSettingName(email);
        var stored = await LoadOneTimeCodeAsync(settingName, cancellationToken);
        if (stored is null)
        {
            return OperationResult.Failure(
                AuthErrorCodes.ResetCodeInvalid,
                "The reset code is invalid or was already used.");
        }

        if (stored.ExpiresAt <= DateTime.UtcNow)
        {
            return OperationResult.Failure(
                AuthErrorCodes.ResetCodeExpired,
                "The reset code has expired. Request a new one.");
        }

        if (stored.Attempts >= MaxPasswordResetAttempts)
        {
            return OperationResult.Failure(
                AuthErrorCodes.ResetCodeAttempts,
                "Too many incorrect attempts. Request a new code.");
        }

        if (!FixedTimeEquals(stored.CodeHash, HashOneTimeCode(email, code)))
        {
            stored.Attempts += 1;
            await SaveOneTimeCodeAsync(settingName, stored, cancellationToken);
            return OperationResult.Failure(AuthErrorCodes.ResetCodeInvalid, "The reset code is incorrect.");
        }

        // The code proved mailbox ownership; a fresh Identity token performs the change.
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var result = await userManager.ResetPasswordAsync(user, token, request.NewPassword);
        if (!result.Succeeded)
        {
            return result.Errors.Any(error => error.Code == InvalidTokenError)
                ? InvalidResetToken()
                : OperationResult.Failure(
                    AuthErrorCodes.ValidationError,
                    string.Join(" ", result.Errors.Select(error => error.Description)));
        }

        await RemoveOneTimeCodeAsync(settingName, cancellationToken);
        await auditWriter.TryWriteAsync(
            user.Id,
            "ResetPassword",
            "User",
            TargetId(user.Id),
            "Password reset with a single-use email code.",
            ipAddress,
            cancellationToken: cancellationToken);
        await TryRevokeRefreshTokensAsync(user.Id, cancellationToken);
        return OperationResult.Success();
    }

    /// <summary>
    /// Public registration: one transaction creates the Identity account with the member's own
    /// password, the Member profile linked to it, and the Member role. The profile starts
    /// without a membership; a plan has to be bought at the desk or online afterwards.
    /// </summary>
    public async Task<RegisterMemberResult> RegisterMemberAsync(
        RegisterMemberRequest request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var fullName = request.FullName?.Trim() ?? string.Empty;
        if (fullName.Length is < 2 or > 150)
        {
            return RegisterMemberResult.Failure(
                RegisterErrorCodes.ValidationError,
                "Full name must be between 2 and 150 characters.");
        }

        var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        if (email.Length == 0 || !email.Contains('@', StringComparison.Ordinal))
        {
            return RegisterMemberResult.Failure(
                RegisterErrorCodes.ValidationError,
                "A valid email address is required.");
        }

        var phone = NormalizePhone(request.PhoneNumber);
        if (phone is null)
        {
            return RegisterMemberResult.Failure(
                RegisterErrorCodes.ValidationError,
                "Phone number must be 10 digits starting with 0.");
        }

        if (await db.Members.AnyAsync(member => member.Email == email, cancellationToken))
        {
            return RegisterMemberResult.Failure(
                RegisterErrorCodes.EmailTaken,
                "This email is already registered.");
        }

        if (await db.Members.AnyAsync(member => member.PhoneNumber == phone, cancellationToken))
        {
            return RegisterMemberResult.Failure(
                RegisterErrorCodes.PhoneTaken,
                "This phone number is already registered.");
        }

        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return RegisterMemberResult.Failure(
                RegisterErrorCodes.EmailTaken,
                "This email is already registered.");
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            PhoneNumber = phone,
            // The account only becomes usable after the emailed code is confirmed.
            EmailConfirmed = false,
            AccountStatus = RegistrationPendingStatus,
            CreatedAt = DateTime.UtcNow,
        };

        var created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            return RegisterMemberResult.Failure(
                RegisterErrorCodes.ValidationError,
                string.Join(" ", created.Errors.Select(error => error.Description)));
        }

        var roleAdded = await userManager.AddToRoleAsync(user, BusinessRoles.Member);
        if (!roleAdded.Succeeded)
        {
            await userManager.DeleteAsync(user);
            return RegisterMemberResult.Failure(
                RegisterErrorCodes.ValidationError,
                string.Join(" ", roleAdded.Errors.Select(error => error.Description)));
        }

        var member = new Member
        {
            MemberId = Guid.NewGuid(),
            MemberNumber = $"MB-{DateTime.UtcNow:yyyyMMdd}-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant(),
            UserId = user.Id,
            FullName = fullName,
            Email = email,
            PhoneNumber = phone,
            Gender = string.IsNullOrWhiteSpace(request.Gender) ? null : request.Gender.Trim(),
            DateOfBirth = request.DateOfBirth,
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "self-registration",
        };

        db.Members.Add(member);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await userManager.DeleteAsync(user);
            return RegisterMemberResult.Failure(
                RegisterErrorCodes.ValidationError,
                "The registration could not be saved. Please try again.");
        }

        var (code, expiresAt) = await IssueRegistrationCodeAsync(email, cancellationToken);

        var response = new RegisterMemberResponse
        {
            MemberId = member.MemberId,
            MemberNumber = member.MemberNumber,
            UserId = user.Id,
            Email = email,
            FullName = fullName,
            RequiresEmailVerification = true,
            CodeExpiresAt = expiresAt,
        };

        await auditWriter.TryWriteAsync(
            user.Id,
            "RegisterMember",
            "Member",
            member.MemberId,
            "Member self-registered a public account; waiting for the email code.",
            ipAddress,
            null,
            System.Text.Json.JsonSerializer.Serialize(response),
            cancellationToken);

        try
        {
            await emailSender.SendAsync(
                email,
                "Mã xác nhận đăng ký SportHub",
                BuildRegistrationEmail(fullName, code, expiresAt),
                cancellationToken);
        }
        catch (Exception exception)
        {
            // Without the code the account can never be activated, so undo the registration.
            LogEmailFailure(logger, exception, email);
            db.Members.Remove(member);
            await db.SaveChangesAsync(cancellationToken);
            await userManager.DeleteAsync(user);
            await RemoveOneTimeCodeAsync(RegistrationSettingName(email), cancellationToken);
            return RegisterMemberResult.Failure(
                RegisterErrorCodes.EmailDeliveryFailed,
                "The confirmation email could not be sent. Please try again.");
        }

        return RegisterMemberResult.Success(response);
    }

    public async Task<OperationResult> VerifyRegistrationAsync(
        VerifyRegistrationRequest request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = request.Email.Trim().ToLowerInvariant();
        var code = request.Code.Trim();

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return OperationResult.Failure(RegisterErrorCodes.NotFound, "This registration was not found.");
        }

        if (user.AccountStatus == "Active" && user.EmailConfirmed)
        {
            return OperationResult.Failure(RegisterErrorCodes.AlreadyVerified, "The account is already verified.");
        }

        var stored = await LoadOneTimeCodeAsync(RegistrationSettingName(email), cancellationToken);
        if (stored is null)
        {
            return OperationResult.Failure(
                RegisterErrorCodes.CodeInvalid,
                "The confirmation code is invalid or was already used.");
        }

        if (stored.ExpiresAt <= DateTime.UtcNow)
        {
            return OperationResult.Failure(
                RegisterErrorCodes.CodeExpired,
                "The confirmation code has expired. Request a new one.");
        }

        if (stored.Attempts >= MaxRegistrationAttempts)
        {
            return OperationResult.Failure(
                RegisterErrorCodes.TooManyAttempts,
                "Too many incorrect attempts. Request a new code.");
        }

        if (!FixedTimeEquals(stored.CodeHash, HashOneTimeCode(email, code)))
        {
            stored.Attempts += 1;
            await SaveOneTimeCodeAsync(RegistrationSettingName(email), stored, cancellationToken);
            return OperationResult.Failure(RegisterErrorCodes.CodeInvalid, "The confirmation code is incorrect.");
        }

        user.AccountStatus = "Active";
        user.EmailConfirmed = true;
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return OperationResult.Failure(
                RegisterErrorCodes.CodeInvalid,
                string.Join(" ", updated.Errors.Select(error => error.Description)));
        }

        await RemoveOneTimeCodeAsync(RegistrationSettingName(email), cancellationToken);

        await auditWriter.TryWriteAsync(
            user.Id,
            "VerifyRegistration",
            "User",
            TargetId(user.Id),
            "Member confirmed the registration email code.",
            ipAddress,
            cancellationToken: cancellationToken);

        // NOTI-001 in Chapter 16.1: the first usable member account gets the welcome
        // notification once. The member row is the related object, so a repeated verify
        // cannot write a second message.
        var profileId = await db.Members
            .AsNoTracking()
            .Where(member => member.UserId == user.Id)
            .Select(member => (Guid?)member.MemberId)
            .FirstOrDefaultAsync(cancellationToken);

        if (profileId is { } memberId)
        {
            await notifications.TryPublishAsync(
                user.Id,
                NotificationTypes.AccountCreated,
                "Account created",
                "Your SportHub account is verified. Sign in to choose a membership plan and book a class.",
                "Member",
                memberId,
                cancellationToken);
        }

        return OperationResult.Success();
    }

    public async Task<OperationResult> ResendRegistrationCodeAsync(
        string email,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = (email ?? string.Empty).Trim().ToLowerInvariant();
        var user = await userManager.FindByEmailAsync(normalized);
        if (user is null)
        {
            return OperationResult.Failure(RegisterErrorCodes.NotFound, "This registration was not found.");
        }

        if (user.AccountStatus == "Active" && user.EmailConfirmed)
        {
            return OperationResult.Failure(RegisterErrorCodes.AlreadyVerified, "The account is already verified.");
        }

        var (code, expiresAt) = await IssueRegistrationCodeAsync(normalized, cancellationToken);

        try
        {
            await emailSender.SendAsync(
                normalized,
                "Mã xác nhận đăng ký SportHub",
                BuildRegistrationEmail(normalized, code, expiresAt),
                cancellationToken);
        }
        catch (Exception exception)
        {
            LogEmailFailure(logger, exception, normalized);
            return OperationResult.Failure(
                RegisterErrorCodes.EmailDeliveryFailed,
                "The confirmation email could not be sent. Please try again.");
        }

        await auditWriter.TryWriteAsync(
            user.Id,
            "ResendRegistrationCode",
            "User",
            TargetId(user.Id),
            "A new registration code was emailed.",
            ipAddress,
            cancellationToken: cancellationToken);

        return OperationResult.Success();
    }

    private async Task<(string Code, DateTime ExpiresAt)> IssueRegistrationCodeAsync(
        string email,
        CancellationToken cancellationToken)
    {
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var record = new StoredOneTimeCode
        {
            CodeHash = HashOneTimeCode(email, code),
            ExpiresAt = DateTime.UtcNow.AddMinutes(RegistrationCodeMinutes),
            Attempts = 0,
        };

        await SaveOneTimeCodeAsync(RegistrationSettingName(email), record, cancellationToken);
        return (code, record.ExpiresAt);
    }

    private async Task<(string Code, DateTime ExpiresAt)> IssuePasswordResetCodeAsync(
        string email,
        CancellationToken cancellationToken)
    {
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var record = new StoredOneTimeCode
        {
            CodeHash = HashOneTimeCode(email, code),
            ExpiresAt = DateTime.UtcNow.AddMinutes(PasswordResetCodeMinutes),
            Attempts = 0,
        };

        await SaveOneTimeCodeAsync(PasswordResetSettingName(email), record, cancellationToken);
        return (code, record.ExpiresAt);
    }

    private static string HashOneTimeCode(string email, string code)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{email}:{code}")));

    private static bool FixedTimeEquals(string left, string right)
        => CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(left),
            Encoding.UTF8.GetBytes(right));

    private static string BuildRegistrationEmail(string name, string code, DateTime expiresAt)
        => $"Xin chào {name},{Environment.NewLine}{Environment.NewLine}"
            + $"Mã xác nhận tài khoản SportHub của bạn là: {code}{Environment.NewLine}"
            + $"Mã có hiệu lực đến {expiresAt:HH:mm} UTC ({RegistrationCodeMinutes} phút).{Environment.NewLine}{Environment.NewLine}"
            + "Nếu bạn không tạo tài khoản này, hãy bỏ qua email.";

    private static string RegistrationSettingName(string email) => $"registration_otp:{email}";

    private static string PasswordResetSettingName(string email) => $"password_reset_otp:{email}";

    private static string BuildPasswordResetEmail(string name, string code, DateTime expiresAt, string link)
        => $"Xin chào {name},{Environment.NewLine}{Environment.NewLine}"
            + $"Mã xác nhận đặt lại mật khẩu SportHub của bạn là: {code}{Environment.NewLine}"
            + $"Mã có hiệu lực đến {expiresAt:HH:mm} UTC ({PasswordResetCodeMinutes} phút).{Environment.NewLine}{Environment.NewLine}"
            + $"Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua email.{Environment.NewLine}{Environment.NewLine}"
            + $"Hoặc mở liên kết sau để chọn mật khẩu mới:{Environment.NewLine}{link}";

    private async Task<StoredOneTimeCode?> LoadOneTimeCodeAsync(
        string name,
        CancellationToken cancellationToken)
    {
        var json = await db.Settings
            .AsNoTracking()
            .Where(setting => setting.Name == name)
            .Select(setting => setting.ValueJson)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<StoredOneTimeCode>(json);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private async Task SaveOneTimeCodeAsync(
        string name,
        StoredOneTimeCode record,
        CancellationToken cancellationToken)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(record);
        var setting = await db.Settings.FirstOrDefaultAsync(item => item.Name == name, cancellationToken);
        if (setting is null)
        {
            db.Settings.Add(new Setting
            {
                Name = name,
                ValueJson = json,
                UpdatedAt = DateTime.UtcNow,
            });
        }
        else
        {
            setting.ValueJson = json;
            setting.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task RemoveOneTimeCodeAsync(string name, CancellationToken cancellationToken)
    {
        var setting = await db.Settings.FirstOrDefaultAsync(item => item.Name == name, cancellationToken);
        if (setting is null)
        {
            return;
        }

        db.Settings.Remove(setting);
        await db.SaveChangesAsync(cancellationToken);
    }

    private sealed class StoredOneTimeCode
    {
        public string CodeHash { get; set; } = string.Empty;

        public DateTime ExpiresAt { get; set; }

        public int Attempts { get; set; }
    }

    private static string? NormalizePhone(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 11 && digits.StartsWith("84", StringComparison.Ordinal))
        {
            digits = string.Concat("0", digits.AsSpan(2));
        }

        return digits.Length == 10 && digits[0] == '0' ? digits : null;
    }

    private static OperationResult InvalidResetToken()
        => OperationResult.Failure(AuthErrorCodes.ResetTokenInvalid, "The reset request is invalid or has expired.");

    private static Guid? TargetId(string userId)
        => Guid.TryParse(userId, out var recordId) ? recordId : null;

    private async Task TryRevokeRefreshTokensAsync(string userId, CancellationToken cancellationToken)
    {
        try
        {
            await refreshTokens.RevokeAllAsync(userId, cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            LogRevocationFailure(logger, exception, userId);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Could not revoke refresh tokens for user {UserId}.")]
    private static partial void LogRevocationFailure(ILogger logger, Exception exception, string userId);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Could not deliver the email to {Recipient}.")]
    private static partial void LogEmailFailure(ILogger logger, Exception exception, string recipient);
}
