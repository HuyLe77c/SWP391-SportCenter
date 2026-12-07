using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Auth;

/// <summary>Public self-registration: stages a pending registration; verification creates the account and member together.</summary>
public sealed class RegisterMemberRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string FullName { get; init; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; init; } = string.Empty;

    [Required]
    [StringLength(20)]
    public string PhoneNumber { get; init; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 8)]
    public string Password { get; init; } = string.Empty;

    public string? Gender { get; init; }

    public DateOnly? DateOfBirth { get; init; }
}

public sealed class RegisterMemberResponse
{
    /// <summary>Reserved identifier, not a persisted member until OTP verification succeeds.</summary>
    public Guid MemberId { get; init; }

    public string MemberNumber { get; init; } = string.Empty;

    /// <summary>Reserved identifier, not a persisted user until OTP verification succeeds.</summary>
    public string UserId { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string FullName { get; init; } = string.Empty;

    /// <summary>No account exists until the emailed code is confirmed.</summary>
    public bool RequiresEmailVerification { get; init; }

    public DateTime? CodeExpiresAt { get; init; }
}

public sealed class VerifyRegistrationRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    [StringLength(6, MinimumLength = 6)]
    public string Code { get; init; } = string.Empty;
}

public sealed class ResendRegistrationCodeRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;
}

public static class RegisterErrorCodes
{
    public const string ValidationError = "REGISTER_VALIDATION";
    public const string EmailTaken = "REGISTER_EMAIL_TAKEN";
    public const string PhoneTaken = "REGISTER_PHONE_TAKEN";
    public const string CodeInvalid = "REGISTER_CODE_INVALID";
    public const string CodeExpired = "REGISTER_CODE_EXPIRED";
    public const string TooManyAttempts = "REGISTER_CODE_ATTEMPTS";
    public const string AlreadyVerified = "REGISTER_ALREADY_VERIFIED";
    public const string NotFound = "REGISTER_NOT_FOUND";
    public const string EmailDeliveryFailed = "REGISTER_EMAIL_FAILED";
}

public sealed class RegisterMemberResult
{
    private RegisterMemberResult(RegisterMemberResponse? member, string? errorCode, string? detail)
    {
        Member = member;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Member is not null;

    public RegisterMemberResponse? Member { get; }

    public string? ErrorCode { get; }

    public string? Detail { get; }

    public static RegisterMemberResult Success(RegisterMemberResponse member) => new(member, null, null);

    public static RegisterMemberResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
