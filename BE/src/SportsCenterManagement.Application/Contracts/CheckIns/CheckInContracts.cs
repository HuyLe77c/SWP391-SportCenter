namespace SportsCenterManagement.Application.Contracts.CheckIns;

/// <summary>Front-desk check-in: staff identifies the booking, the server records attendance.</summary>
public sealed class CheckInRequest
{
    public Guid? BookingId { get; init; }

    public string? BookingNumber { get; init; }
}

public sealed class CheckInDayResponse
{
    public DateOnly Date { get; init; }

    public string TimeZone { get; init; } = "Asia/Ho_Chi_Minh";

    public IReadOnlyCollection<CheckInSessionResponse> Sessions { get; init; } = [];
}

public sealed class CheckInSessionResponse
{
    public Guid SessionId { get; init; }

    public string ClassName { get; init; } = string.Empty;

    public string SportName { get; init; } = string.Empty;

    public DateTime StartAt { get; init; }

    public DateTime EndAt { get; init; }

    public string? Location { get; init; }

    public string Status { get; init; } = string.Empty;

    public IReadOnlyCollection<CheckInRowResponse> Bookings { get; init; } = [];
}

public sealed class CheckInRowResponse
{
    public Guid BookingId { get; init; }

    public string BookingNumber { get; init; } = string.Empty;

    public Guid MemberId { get; init; }

    public string MemberName { get; init; } = string.Empty;

    public string MemberPhone { get; init; } = string.Empty;

    public string? MembershipStatus { get; init; }

    public Guid? AttendanceId { get; init; }

    /// <summary>Null until the member is checked in.</summary>
    public string? AttendanceStatus { get; init; }

    public DateTime? CheckInAt { get; init; }

    public bool IsLocked { get; init; }
}

public sealed class CheckInResponse
{
    public Guid AttendanceId { get; init; }

    public Guid BookingId { get; init; }

    public Guid SessionId { get; init; }

    public Guid MemberId { get; init; }

    public string MemberName { get; init; } = string.Empty;

    public string ClassName { get; init; } = string.Empty;

    public DateTime StartAt { get; init; }

    public DateTime? CheckInAt { get; init; }

    public string Status { get; init; } = string.Empty;
}

public static class CheckInErrorCodes
{
    public const string MemberBlocked = "CHECKIN_MEMBER_BLOCKED";
    public const string BenefitInvalid = "CHECKIN_BENEFIT_INVALID";
    public const string InsufficientCredit = "CHECKIN_INSUFFICIENT_CREDIT";
    public const string SessionCancelled = "CHECKIN_SESSION_CANCELLED";
    public const string MembershipNotFound = "MEMBERSHIP_NOT_FOUND";
    public const string MembershipExpired = "MEMBERSHIP_EXPIRED";
    public const string MembershipSuspended = "MEMBERSHIP_SUSPENDED";
    public const string MembershipCancelled = "MEMBERSHIP_CANCELLED";
    public const string NotFound = "CHECKIN_BOOKING_NOT_FOUND";
    public const string NotConfirmed = "CHECKIN_BOOKING_NOT_CONFIRMED";
    public const string SessionNotFound = "CHECKIN_SESSION_NOT_FOUND";
    public const string WindowClosed = "CHECKIN_WINDOW_CLOSED";
    public const string Locked = "CHECKIN_ATTENDANCE_LOCKED";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}

public sealed class CheckInResult
{
    private CheckInResult(CheckInResponse? checkIn, string? errorCode, string? detail)
    {
        CheckIn = checkIn;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => CheckIn is not null;

    public CheckInResponse? CheckIn { get; }

    public string? ErrorCode { get; }

    public string? Detail { get; }

    public static CheckInResult Success(CheckInResponse checkIn) => new(checkIn, null, null);

    public static CheckInResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
