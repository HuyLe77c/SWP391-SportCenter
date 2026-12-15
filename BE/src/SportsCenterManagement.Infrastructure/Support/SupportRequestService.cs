using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Contracts.Support;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Support;

/// <summary>
/// Chapter 16, section 16.2. Support requests live in the approved <c>Messages</c> table:
/// a request is a <c>SupportRequest</c> row, a reply is a <c>SupportReply</c> child row.
/// Status moves only through this service, a handled request is never deleted, and a request
/// about a payment must carry the payment id instead of free text alone.
/// </summary>
public sealed class SupportRequestService(
    SportsCenterDbContext db,
    NotificationPublisher notifications,
    AuditWriter auditWriter) : ISupportRequestService
{
    private const int MinSubjectLength = 5;
    private const int MaxSubjectLength = 200;
    private const int MinDescriptionLength = 10;
    private const int MaxDescriptionLength = 4000;
    private const int MaxReplyLength = 4000;

    private static readonly string[] HandlerRoles =
        [BusinessRoles.CenterManager, BusinessRoles.Receptionist];

    private static readonly Dictionary<string, string> RelatedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Payment"] = "Payment",
        ["Order"] = "Order",
        ["Membership"] = "Membership",
        ["Booking"] = "Booking",
        ["PTSession"] = "PTSession",
        ["ClassSession"] = "ClassSession",
        ["WorkoutPlan"] = "WorkoutPlan",
    };

    public async Task<SupportRequestResult<SupportRequestResponse>> CreateAsync(
        CreateSupportRequestRequest request,
        SupportActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        Member? member;
        if (actor.IsStaff)
        {
            if (request.MemberId is { } targetMemberId && targetMemberId != Guid.Empty)
            {
                member = await db.Members
                    .FirstOrDefaultAsync(item => item.MemberId == targetMemberId, cancellationToken);
                if (member is null)
                {
                    return SupportRequestResults.Failure<SupportRequestResponse>(
                        SupportErrorCodes.NotFound,
                        "The member was not found.");
                }
            }
            else
            {
                member = await db.Members
                    .FirstOrDefaultAsync(item => item.UserId == actor.UserId, cancellationToken);
                if (member is null)
                {
                    return SupportRequestResults.Failure<SupportRequestResponse>(
                        SupportErrorCodes.ValidationError,
                        "MemberId is required when staff creates a support request.");
                }
            }
        }
        else
        {
            member = await db.Members
                .FirstOrDefaultAsync(item => item.UserId == actor.UserId, cancellationToken);
            if (member is null)
            {
                return SupportRequestResults.Failure<SupportRequestResponse>(
                    SupportErrorCodes.Forbidden,
                    "Only a member can send a support request.");
            }

            if (request.MemberId is { } requestedMemberId
                && requestedMemberId != Guid.Empty
                && requestedMemberId != member.MemberId)
            {
                return SupportRequestResults.Failure<SupportRequestResponse>(
                    SupportErrorCodes.Forbidden,
                    "You can only create a support request for your own member profile.");
            }
        }

        var category = NormalizeCategory(request.Category);
        if (category is null)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.ValidationError,
                $"Category must be one of: {string.Join(", ", SupportCategories.All)}.");
        }

        var subject = request.Subject?.Trim() ?? string.Empty;
        if (subject.Length is < MinSubjectLength or > MaxSubjectLength)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.ValidationError,
                $"Subject must be between {MinSubjectLength} and {MaxSubjectLength} characters.");
        }

        var description = request.Description?.Trim() ?? string.Empty;
        if (description.Length is < MinDescriptionLength or > MaxDescriptionLength)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.ValidationError,
                $"Description must be between {MinDescriptionLength} and {MaxDescriptionLength} characters.");
        }

        if (category == "Payment"
            && !string.Equals(request.RelatedType?.Trim(), "Payment", StringComparison.OrdinalIgnoreCase))
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.RelatedResourceInvalid,
                "A payment support request must reference the member's payment.");
        }

        string? relatedType = null;
        if (!string.IsNullOrWhiteSpace(request.RelatedType))
        {
            if (!RelatedTypes.TryGetValue(request.RelatedType.Trim(), out relatedType))
            {
                return SupportRequestResults.Failure<SupportRequestResponse>(
                    SupportErrorCodes.RelatedResourceInvalid,
                    $"RelatedType must be one of: {string.Join(", ", RelatedTypes.Values)}.");
            }

            if (request.RelatedId is not { } relatedId || relatedId == Guid.Empty)
            {
                return SupportRequestResults.Failure<SupportRequestResponse>(
                    SupportErrorCodes.RelatedResourceInvalid,
                    "RelatedId is required when RelatedType is set.");
            }

            // A request about a payment has to point at the payment itself, not only describe it.
            if (!await RelatedBelongsToMemberAsync(relatedType, relatedId, member.MemberId, cancellationToken))
            {
                return SupportRequestResults.Failure<SupportRequestResponse>(
                    SupportErrorCodes.RelatedResourceInvalid,
                    "The related business record was not found for this member.");
            }
        }
        else if (request.RelatedId is { } orphanId && orphanId != Guid.Empty)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.RelatedResourceInvalid,
                "RelatedType is required when RelatedId is set.");
        }

        var now = DateTime.UtcNow;
        var supportRequest = new Message
        {
            MessageId = Guid.NewGuid(),
            MessageType = "SupportRequest",
            MemberId = member.MemberId,
            Code = NewRequestCode(),
            Category = category,
            Subject = subject,
            Body = description,
            Status = SupportStatuses.Open,
            RelatedType = relatedType,
            RelatedId = relatedType is null ? null : request.RelatedId,
            IsRead = false,
            CreatedAt = now,
        };

        db.Messages.Add(supportRequest);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var handlerUserId in await HandlerUserIdsAsync(cancellationToken))
        {
            await notifications.TryPublishAsync(
                handlerUserId,
                NotificationTypes.SupportRequestCreated,
                "New support request",
                $"Request {supportRequest.Code} ({category}) is waiting for a handler.",
                "SupportRequest",
                supportRequest.MessageId,
                cancellationToken);
        }

        await auditWriter.TryWriteAsync(
            actor.UserId,
            "CreateSupportRequest",
            "SupportRequest",
            supportRequest.MessageId,
            $"Support request {supportRequest.Code} created.",
            ipAddress,
            null,
            JsonSerializer.Serialize(new { supportRequest.Code, Category = category, Subject = subject }),
            cancellationToken);

        return SupportRequestResults.Success(await ToResponseAsync(supportRequest, cancellationToken));
    }

    public async Task<SupportRequestResult<SupportRequestPageResponse>> ListAsync(
        SupportRequestQuery query,
        SupportActor actor,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        Member? member = null;
        if (!actor.IsStaff)
        {
            member = await db.Members
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.UserId == actor.UserId, cancellationToken);
            if (member is null)
            {
                return SupportRequestResults.Failure<SupportRequestPageResponse>(
                    SupportErrorCodes.Forbidden,
                    "Only a member or the reception/management team can read support requests.");
            }
        }

        var rows = db.Messages
            .AsNoTracking()
            .Where(row => row.MessageType == "SupportRequest");

        if (member is not null)
        {
            // A member only ever sees their own requests.
            rows = rows.Where(row => row.MemberId == member.MemberId);
        }
        else
        {
            if (query.MemberId is { } memberId)
            {
                rows = rows.Where(row => row.MemberId == memberId);
            }

            if (query.AssignedToMe)
            {
                rows = rows.Where(row => row.AssignedToUserId == actor.UserId);
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = SupportStatuses.All.FirstOrDefault(item =>
                string.Equals(item, query.Status.Trim(), StringComparison.OrdinalIgnoreCase));
            if (status is null)
            {
                return SupportRequestResults.Failure<SupportRequestPageResponse>(
                    SupportErrorCodes.StatusInvalid,
                    $"Status must be one of: {string.Join(", ", SupportStatuses.All)}.");
            }

            rows = rows.Where(row => row.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = NormalizeCategory(query.Category);
            if (category is null)
            {
                return SupportRequestResults.Failure<SupportRequestPageResponse>(
                    SupportErrorCodes.ValidationError,
                    $"Category must be one of: {string.Join(", ", SupportCategories.All)}.");
            }

            rows = rows.Where(row => row.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            rows = rows.Where(row =>
                (row.Code != null && row.Code.Contains(search))
                || (row.Subject != null && row.Subject.Contains(search)));
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var pageRows = await rows
            .OrderByDescending(row => row.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var responses = await ToResponsesAsync(pageRows, cancellationToken);
        return SupportRequestResults.Success(new SupportRequestPageResponse
        {
            Items = responses,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
        });
    }

    public async Task<SupportRequestResult<SupportRequestResponse>> GetAsync(
        Guid supportRequestId,
        SupportActor actor,
        CancellationToken cancellationToken = default)
    {
        var supportRequest = await db.Messages
            .AsNoTracking()
            .FirstOrDefaultAsync(
                row => row.MessageId == supportRequestId && row.MessageType == "SupportRequest",
                cancellationToken);

        if (supportRequest is null)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.NotFound,
                "The support request was not found.");
        }

        if (!actor.IsStaff
            && !await IsRequestOwnerAsync(supportRequest, actor, cancellationToken))
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.Forbidden,
                "You can only read your own support request.");
        }

        return SupportRequestResults.Success(await ToResponseAsync(supportRequest, cancellationToken));
    }

    public async Task<SupportRequestResult<SupportRequestResponse>> AssignAsync(
        Guid supportRequestId,
        Guid employeeId,
        SupportActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsStaff)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.Forbidden,
                "Only reception or management can assign a support request.");
        }

        var supportRequest = await db.Messages
            .FirstOrDefaultAsync(
                row => row.MessageId == supportRequestId && row.MessageType == "SupportRequest",
                cancellationToken);

        if (supportRequest is null)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.NotFound,
                "The support request was not found.");
        }

        if (supportRequest.Status == SupportStatuses.Closed)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.RequestClosed,
                "A closed support request cannot be assigned again.");
        }

        var employee = await db.Employees
            .FirstOrDefaultAsync(item => item.EmployeeId == employeeId, cancellationToken);

        if (employee is null
            || employee.Status != "Active"
            || !await IsHandlerAsync(employee.UserId, cancellationToken))
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.AssigneeNotFound,
                "The assignee must be an active reception or management employee.");
        }

        // A receptionist may take a request themselves; only a manager may hand it to someone else.
        if (!actor.IsCenterManager && employee.UserId != actor.UserId)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.Forbidden,
                "Only a center manager can assign a request to another employee.");
        }

        var previousAssignee = supportRequest.AssignedToUserId;
        supportRequest.AssignedToUserId = employee.UserId;
        if (supportRequest.Status == SupportStatuses.Open)
        {
            supportRequest.Status = SupportStatuses.InProgress;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.ConcurrencyConflict,
                "The support request was changed by someone else. Reload it and try again.");
        }

        await auditWriter.TryWriteAsync(
            actor.UserId,
            "AssignSupportRequest",
            "SupportRequest",
            supportRequest.MessageId,
            $"Support request {supportRequest.Code} assigned.",
            ipAddress,
            previousAssignee,
            employee.UserId,
            cancellationToken);

        return SupportRequestResults.Success(await ToResponseAsync(supportRequest, cancellationToken));
    }

    public async Task<SupportRequestResult<SupportRequestResponse>> ReplyAsync(
        Guid supportRequestId,
        string? body,
        SupportActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var supportRequest = await db.Messages
            .FirstOrDefaultAsync(
                row => row.MessageId == supportRequestId && row.MessageType == "SupportRequest",
                cancellationToken);

        if (supportRequest is null)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.NotFound,
                "The support request was not found.");
        }

        var access = await ReplyAccessAsync(supportRequest, actor, cancellationToken);
        if (access is not null)
        {
            return access;
        }

        if (supportRequest.Status == SupportStatuses.Closed)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.RequestClosed,
                "A closed support request cannot receive new replies.");
        }

        var text = body?.Trim() ?? string.Empty;
        if (text.Length is < 1 or > MaxReplyLength)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.ValidationError,
                $"A reply must be between 1 and {MaxReplyLength} characters.");
        }

        var isMember = await IsRequestOwnerAsync(supportRequest, actor, cancellationToken);
        var now = DateTime.UtcNow;
        var replyId = Guid.NewGuid();
        db.Messages.Add(new Message
        {
            MessageId = replyId,
            MessageType = "SupportReply",
            ParentMessageId = supportRequest.MessageId,
            SenderUserId = actor.UserId,
            Body = text,
            IsRead = false,
            CreatedAt = now,
        });

        // A staff reply moves an untouched request into progress; a member reply to a resolved
        // request reopens the work, as step 9 of the documented flow allows.
        if (!isMember && supportRequest.Status == SupportStatuses.Open)
        {
            supportRequest.Status = SupportStatuses.InProgress;
        }
        else if (isMember && supportRequest.Status == SupportStatuses.Resolved)
        {
            supportRequest.Status = SupportStatuses.InProgress;
            supportRequest.ResolvedAt = null;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.ConcurrencyConflict,
                "The support request was changed by someone else. Reload it and try again.");
        }

        if (!isMember)
        {
            var recipient = await db.Members.AsNoTracking()
                .Where(m => m.MemberId == supportRequest.MemberId)
                .Select(m => m.UserId)
                .SingleOrDefaultAsync(cancellationToken);
            await notifications.TryPublishAsync(
                recipient, NotificationTypes.SupportReplyReceived,
                "Phản hồi từ bộ phận hỗ trợ",
                $"Yêu cầu {supportRequest.Code} có phản hồi mới. Vui lòng mở mục Hỗ trợ để xem.",
                "SupportReply", replyId, cancellationToken);
        }

        await auditWriter.TryWriteAsync(
            actor.UserId,
            "ReplySupportRequest",
            "SupportRequest",
            supportRequest.MessageId,
            $"Reply added to {supportRequest.Code}.",
            ipAddress,
            null,
            JsonSerializer.Serialize(new { text, Status = supportRequest.Status }),
            cancellationToken);

        return SupportRequestResults.Success(await ToResponseAsync(supportRequest, cancellationToken));
    }

    public async Task<SupportRequestResult<SupportRequestResponse>> ChangeStatusAsync(
        Guid supportRequestId,
        string? status,
        SupportActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var supportRequest = await db.Messages
            .FirstOrDefaultAsync(
                row => row.MessageId == supportRequestId && row.MessageType == "SupportRequest",
                cancellationToken);

        if (supportRequest is null)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.NotFound,
                "The support request was not found.");
        }

        var target = SupportStatuses.All.FirstOrDefault(item =>
            string.Equals(item, status?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (target is null || target == SupportStatuses.Open)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.StatusInvalid,
                $"Status can only be set to {SupportStatuses.InProgress}, {SupportStatuses.Resolved} or {SupportStatuses.Closed}.");
        }

        if (supportRequest.Status == SupportStatuses.Closed)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.RequestClosed,
                "A closed support request cannot change status.");
        }

        var isMember = await IsRequestOwnerAsync(supportRequest, actor, cancellationToken);
        var isAssignedStaff = actor.IsStaff
            && supportRequest.AssignedToUserId == actor.UserId;

        // An idempotent replay still requires access to the request it returns.
        if (string.Equals(supportRequest.Status, target, StringComparison.Ordinal))
        {
            if (!actor.IsCenterManager && !isAssignedStaff && !isMember)
            {
                return SupportRequestResults.Failure<SupportRequestResponse>(
                    SupportErrorCodes.Forbidden,
                    "Only the request owner, assigned handler or a center manager can replay this status.");
            }

            return SupportRequestResults.Success(await ToResponseAsync(supportRequest, cancellationToken));
        }

        var allowed = target switch
        {
            SupportStatuses.InProgress => actor.IsCenterManager || isAssignedStaff || (isMember && supportRequest.Status == SupportStatuses.Resolved),
            SupportStatuses.Resolved => actor.IsCenterManager || isAssignedStaff,
            SupportStatuses.Closed => actor.IsCenterManager || (isMember && supportRequest.Status == SupportStatuses.Resolved),
            _ => false,
        };

        if (!allowed)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.Forbidden,
                isMember
                    ? "A member can only confirm a resolved request."
                    : "Only the assigned handler or a center manager can change this status.");
        }

        var previous = supportRequest.Status;
        supportRequest.Status = target;
        if (target == SupportStatuses.Resolved)
        {
            supportRequest.ResolvedAt = DateTime.UtcNow;
        }
        else if (target == SupportStatuses.InProgress)
        {
            supportRequest.ResolvedAt = null;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.ConcurrencyConflict,
                "The support request was changed by someone else. Reload it and try again.");
        }

        await auditWriter.TryWriteAsync(
            actor.UserId,
            "ChangeSupportRequestStatus",
            "SupportRequest",
            supportRequest.MessageId,
            $"Support request {supportRequest.Code} moved from {previous} to {target}.",
            ipAddress,
            previous,
            target,
            cancellationToken);

        return SupportRequestResults.Success(await ToResponseAsync(supportRequest, cancellationToken));
    }

    private async Task<SupportRequestResult<SupportRequestResponse>?> ReplyAccessAsync(
        Message supportRequest,
        SupportActor actor,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actor.UserId))
        {
            return SupportRequestResults.Failure<SupportRequestResponse>(
                SupportErrorCodes.Forbidden,
                "A reply needs a signed-in sender.");
        }

        if (await IsRequestOwnerAsync(supportRequest, actor, cancellationToken))
        {
            return null;
        }

        if (actor.IsCenterManager)
        {
            return null;
        }

        if (actor.IsStaff && supportRequest.AssignedToUserId == actor.UserId)
        {
            return null;
        }

        return SupportRequestResults.Failure<SupportRequestResponse>(
            SupportErrorCodes.Forbidden,
            "Only the member, the assigned handler or a center manager can reply.");
    }

    private async Task<bool> IsRequestOwnerAsync(
        Message supportRequest,
        SupportActor actor,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actor.UserId) || supportRequest.MemberId is null)
        {
            return false;
        }

        return await db.Members
            .AsNoTracking()
            .AnyAsync(
                item => item.MemberId == supportRequest.MemberId && item.UserId == actor.UserId,
                cancellationToken);
    }

    private async Task<bool> RelatedBelongsToMemberAsync(
        string relatedType,
        Guid relatedId,
        Guid memberId,
        CancellationToken cancellationToken)
        => relatedType switch
        {
            "Payment" => await db.Payments
                .AsNoTracking()
                .AnyAsync(item => item.PaymentId == relatedId && item.MemberId == memberId, cancellationToken),
            "Order" => await db.Orders
                .AsNoTracking()
                .AnyAsync(item => item.OrderId == relatedId && item.MemberId == memberId, cancellationToken),
            "Membership" => await db.Memberships
                .AsNoTracking()
                .AnyAsync(item => item.MembershipId == relatedId && item.MemberId == memberId, cancellationToken),
            "Booking" => await db.Bookings
                .AsNoTracking()
                .AnyAsync(item => item.BookingId == relatedId && item.MemberId == memberId, cancellationToken),
            "PTSession" => await db.PTSessions
                .AsNoTracking()
                .AnyAsync(item => item.PTSessionId == relatedId && item.MemberId == memberId, cancellationToken),
            "WorkoutPlan" => await db.WorkoutPlans
                .AsNoTracking()
                .AnyAsync(item => item.WorkoutPlanId == relatedId && item.MemberId == memberId, cancellationToken),
            "ClassSession" => await db.ClassSessions
                .AsNoTracking()
                .AnyAsync(item => item.SessionId == relatedId, cancellationToken),
            _ => false,
        };

    private async Task<bool> IsHandlerAsync(string userId, CancellationToken cancellationToken)
    {
        var roleIds = await HandlerRoleIdsAsync(cancellationToken);
        return await db.UserRoles
            .AnyAsync(item => item.UserId == userId && roleIds.Contains(item.RoleId), cancellationToken);
    }

    private async Task<List<string>> HandlerRoleIdsAsync(CancellationToken cancellationToken)
        => await db.Roles
            .Where(role => role.Name != null && HandlerRoles.Contains(role.Name))
            .Select(role => role.Id)
            .ToListAsync(cancellationToken);

    private async Task<List<string>> HandlerUserIdsAsync(CancellationToken cancellationToken)
    {
        var roleIds = await HandlerRoleIdsAsync(cancellationToken);
        var handlerUserIds = db.UserRoles
            .Where(item => roleIds.Contains(item.RoleId))
            .Select(item => item.UserId)
            .Distinct();

        return await db.Employees
            .Where(employee => employee.Status == "Active" && handlerUserIds.Contains(employee.UserId))
            .Select(employee => employee.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    private async Task<SupportRequestResponse> ToResponseAsync(
        Message supportRequest,
        CancellationToken cancellationToken)
        => (await ToResponsesAsync([supportRequest], cancellationToken, includeReplies: true))[0];

    private async Task<List<SupportRequestResponse>> ToResponsesAsync(
        List<Message> rows,
        CancellationToken cancellationToken,
        bool includeReplies = false)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var memberIds = rows
            .Where(row => row.MemberId is not null)
            .Select(row => row.MemberId!.Value)
            .Distinct()
            .ToList();

        var members = await db.Members
            .AsNoTracking()
            .Where(member => memberIds.Contains(member.MemberId))
            .Select(member => new { member.MemberId, member.FullName, member.UserId })
            .ToListAsync(cancellationToken);

        var memberNames = members
            .GroupBy(item => item.MemberId)
            .ToDictionary(group => group.Key, group => group.First().FullName);

        var memberUserIds = members
            .Where(member => !string.IsNullOrWhiteSpace(member.UserId))
            .GroupBy(member => member.MemberId)
            .ToDictionary(group => group.Key, group => group.First().UserId!);

        var assigneeIds = rows
            .Where(row => !string.IsNullOrWhiteSpace(row.AssignedToUserId))
            .Select(row => row.AssignedToUserId!)
            .Distinct()
            .ToList();

        var assigneeNames = (await db.Employees
                .AsNoTracking()
                .Where(employee => assigneeIds.Contains(employee.UserId))
                .Select(employee => new { employee.UserId, employee.FullName })
                .ToListAsync(cancellationToken))
            .GroupBy(item => item.UserId)
            .ToDictionary(group => group.Key, group => group.First().FullName);

        var requestIds = rows.Select(row => (Guid?)row.MessageId).ToList();
        var replyCounts = (await db.Messages
                .AsNoTracking()
                .Where(reply => reply.MessageType == "SupportReply"
                    && reply.ParentMessageId != null
                    && requestIds.Contains(reply.ParentMessageId))
                .GroupBy(reply => reply.ParentMessageId)
                .Select(group => new { ParentId = group.Key, Count = group.Count() })
                .ToListAsync(cancellationToken))
            .GroupBy(item => item.ParentId!.Value)
            .ToDictionary(group => group.Key, group => group.First().Count);

        var replies = includeReplies
            ? await RepliesAsync(rows, memberUserIds, cancellationToken)
            : [];

        return rows.Select(row => new SupportRequestResponse
        {
            SupportRequestId = row.MessageId,
            RequestCode = row.Code ?? string.Empty,
            MemberId = row.MemberId ?? Guid.Empty,
            MemberName = row.MemberId is { } memberId ? memberNames.GetValueOrDefault(memberId, string.Empty) : string.Empty,
            Category = row.Category ?? string.Empty,
            Subject = row.Subject ?? string.Empty,
            Description = row.Body,
            Status = row.Status ?? SupportStatuses.Open,
            AssignedToUserId = row.AssignedToUserId,
            AssignedToName = row.AssignedToUserId is { } assignee
                ? assigneeNames.GetValueOrDefault(assignee)
                : null,
            RelatedType = row.RelatedType,
            RelatedId = row.RelatedId,
            CreatedAt = row.CreatedAt,
            ResolvedAt = row.ResolvedAt,
            ReplyCount = replyCounts.GetValueOrDefault(row.MessageId),
            Replies = replies.GetValueOrDefault(row.MessageId, []),
        }).ToList();
    }

    private async Task<Dictionary<Guid, IReadOnlyList<SupportReplyResponse>>> RepliesAsync(
        List<Message> requests,
        Dictionary<Guid, string> memberUserIds,
        CancellationToken cancellationToken)
    {
        var requestIds = requests.Select(row => row.MessageId).ToList();
        var owners = requests.ToDictionary(
            row => row.MessageId,
            row => row.MemberId is { } memberId ? memberUserIds.GetValueOrDefault(memberId) : null);

        var replies = await db.Messages
            .AsNoTracking()
            .Where(row => row.MessageType == "SupportReply"
                && row.ParentMessageId != null
                && requestIds.Contains(row.ParentMessageId.Value))
            .OrderBy(row => row.CreatedAt)
            .ToListAsync(cancellationToken);

        var senders = await SenderNamesAsync(
            replies
                .Select(row => row.SenderUserId)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id!)
                .Distinct()
                .ToList(),
            cancellationToken);

        return replies
            .GroupBy(row => row.ParentMessageId!.Value)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<SupportReplyResponse>)group.Select(row =>
                {
                    var senderUserId = row.SenderUserId ?? string.Empty;
                    return new SupportReplyResponse
                    {
                        ReplyId = row.MessageId,
                        SenderUserId = senderUserId,
                        SenderName = senders.GetValueOrDefault(senderUserId) ?? string.Empty,
                        // The person who owns the request answers as the member even when the
                        // same account also holds an employee profile.
                        SenderKind = !string.IsNullOrEmpty(owners.GetValueOrDefault(group.Key))
                            && owners.GetValueOrDefault(group.Key) == senderUserId
                                ? "Member"
                                : "Staff",
                        Body = row.Body,
                        CreatedAt = row.CreatedAt,
                    };
                }).ToList());
    }

    private async Task<Dictionary<string, string>> SenderNamesAsync(
        List<string> userIds,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, string>();

        if (userIds.Count == 0)
        {
            return result;
        }

        var employees = await db.Employees
            .AsNoTracking()
            .Where(employee => userIds.Contains(employee.UserId))
            .Select(employee => new { employee.UserId, employee.FullName })
            .ToListAsync(cancellationToken);

        foreach (var employee in employees)
        {
            result[employee.UserId] = employee.FullName;
        }

        var members = await db.Members
            .AsNoTracking()
            .Where(member => member.UserId != null && userIds.Contains(member.UserId))
            .Select(member => new { member.UserId, member.FullName })
            .ToListAsync(cancellationToken);

        foreach (var member in members)
        {
            result.TryAdd(member.UserId!, member.FullName);
        }

        var unresolved = userIds.Where(id => !result.ContainsKey(id)).ToList();
        if (unresolved.Count > 0)
        {
            var accounts = await db.Users
                .AsNoTracking()
                .Where(user => unresolved.Contains(user.Id))
                .Select(user => new { user.Id, user.Email })
                .ToListAsync(cancellationToken);

            foreach (var account in accounts)
            {
                result[account.Id] = account.Email ?? account.Id;
            }

            foreach (var userId in unresolved.Where(id => !result.ContainsKey(id)))
            {
                result[userId] = userId;
            }
        }

        return result;
    }

    private static string? NormalizeCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return null;
        }

        return SupportCategories.All.FirstOrDefault(item =>
            string.Equals(item, category.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static string NewRequestCode()
        => $"SUP-{DateTime.UtcNow:yyyyMMdd}-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant();
}
