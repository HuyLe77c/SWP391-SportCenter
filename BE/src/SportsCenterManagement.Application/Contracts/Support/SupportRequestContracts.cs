namespace SportsCenterManagement.Application.Contracts.Support;

/// <summary>The actor resolved by the controller: user id plus the role flags used by the rules.</summary>
public sealed class SupportActor
{
    public string? UserId { get; init; }
    public bool IsStaff { get; init; }
    public bool IsCenterManager { get; init; }
}

public sealed class CreateSupportRequestRequest
{
    public Guid? MemberId { get; init; }
    public string? Category { get; init; }
    public string? Subject { get; init; }
    public string? Description { get; init; }

    /// <summary>Optional business object the request is about, e.g. <c>Payment</c>.</summary>
    public string? RelatedType { get; init; }

    public Guid? RelatedId { get; init; }
}

public sealed class AddSupportReplyRequest
{
    public string? Body { get; init; }
}

public sealed class AssignSupportRequestRequest
{
    public Guid EmployeeId { get; init; }
}

public sealed class ChangeSupportStatusRequest
{
    /// <summary><c>InProgress</c>, <c>Resolved</c> or <c>Closed</c>.</summary>
    public string? Status { get; init; }
}

public sealed class SupportRequestQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? Status { get; init; }
    public string? Category { get; init; }
    public Guid? MemberId { get; init; }

    /// <summary>A staff member can narrow the list to requests assigned to them.</summary>
    public bool AssignedToMe { get; init; }

    public string? Search { get; init; }
}

public sealed class SupportReplyResponse
{
    public Guid ReplyId { get; init; }
    public string SenderUserId { get; init; } = string.Empty;
    public string SenderName { get; init; } = string.Empty;

    /// <summary><c>Member</c>, <c>Coach</c> or <c>Staff</c>.</summary>
    public string SenderKind { get; init; } = string.Empty;

    public string Body { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
}

public sealed class SupportRequestResponse
{
    public Guid SupportRequestId { get; init; }
    public string RequestCode { get; init; } = string.Empty;
    public Guid MemberId { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? AssignedToUserId { get; init; }
    public string? AssignedToName { get; init; }
    public string? RelatedType { get; init; }
    public Guid? RelatedId { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ResolvedAt { get; init; }
    public int ReplyCount { get; init; }

    /// <summary>Filled by the single-request endpoint; the list leaves it empty.</summary>
    public IReadOnlyList<SupportReplyResponse> Replies { get; init; } = [];
}

public sealed class SupportRequestPageResponse
{
    public IReadOnlyList<SupportRequestResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}
