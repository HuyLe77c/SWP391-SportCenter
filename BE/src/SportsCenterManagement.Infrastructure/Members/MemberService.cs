using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Members;

public sealed partial class MemberService(
    SportsCenterDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IEmailSender emailSender,
    IOptions<PasswordResetOptions> passwordResetOptions,
    AuditWriter auditWriter,
    ILogger<MemberService> logger) : IMemberService
{
    private readonly PasswordResetOptions _passwordReset = passwordResetOptions.Value;

    private static readonly string[] AllowedGenders = ["Male", "Female", "Other"];
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    public async Task<MemberPageResponse> SearchAsync(
        MemberQuery query,
        CancellationToken cancellationToken = default)
    {
        var members = db.Members.AsNoTracking();

        if (query.CreatedFrom is { } createdFrom)
        {
            var fromUtc = createdFrom.UtcDateTime;
            members = members.Where(member => member.CreatedAt >= fromUtc);
        }

        if (query.CreatedTo is { } createdTo)
        {
            var toUtc = createdTo.UtcDateTime;
            members = members.Where(member => member.CreatedAt < toUtc);
        }

        if (query.HasCurrentMembership is { } hasCurrentMembership)
        {
            var now = DateTime.UtcNow;
            members = members.Where(member => db.Memberships.Any(membership =>
                membership.MemberId == member.MemberId && membership.Status == "Active"
                && membership.StartAt <= now && membership.EndAt > now) == hasCurrentMembership);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            members = members.Where(member =>
                member.FullName.Contains(term)
                || member.MemberNumber.Contains(term)
                || member.PhoneNumber.Contains(term)
                || (member.Email != null && member.Email.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = NormalizeStatus(query.Status);
            members = members.Where(member => member.Status == status);
        }

        var totalCount = await members.CountAsync(cancellationToken);
        var items = await ApplySort(members, query.SortBy, query.SortDirection)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(member => ToResponse(member))
            .ToListAsync(cancellationToken);

        return new MemberPageResponse
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize),
        };
    }

    public async Task<MemberResult> GetAsync(
        Guid memberId,
        MemberActor actor,
        CancellationToken cancellationToken = default)
    {
        var member = await db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.MemberId == memberId, cancellationToken);

        if (member is null)
        {
            return MemberResult.Failure(MemberErrorCodes.NotFound, "The member was not found.");
        }

        if (!actor.IsStaff && (member.UserId is null || member.UserId != actor.UserId))
        {
            return MemberResult.Failure(
                MemberErrorCodes.Forbidden,
                "You can only read your own member profile.");
        }

        return MemberResult.Success(ToResponse(member));
    }

    public async Task<MemberHistoryResult> GetHistoryAsync(
        Guid memberId,
        MemberHistoryQuery query,
        MemberActor actor,
        CancellationToken cancellationToken = default)
    {
        var member = await db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.MemberId == memberId, cancellationToken);

        if (member is null)
        {
            return MemberHistoryResult.Failure(MemberErrorCodes.NotFound, "The member was not found.");
        }

        if (!actor.IsStaff && (member.UserId is null || member.UserId != actor.UserId))
        {
            return MemberHistoryResult.Failure(
                MemberErrorCodes.Forbidden,
                "You can only read your own member history.");
        }

        var group = Trim(query.Group);
        if (group is not null
            && !MemberHistoryGroups.All.Contains(group, StringComparer.OrdinalIgnoreCase))
        {
            return MemberHistoryResult.Failure(
                MemberErrorCodes.ValidationError,
                $"Group must be one of {string.Join(", ", MemberHistoryGroups.All)}.");
        }

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        var items = new List<MemberHistoryItem>();
        if (Matches(group, MemberHistoryGroups.Memberships))
        {
            items.AddRange(await MembershipHistoryAsync(memberId, cancellationToken));
        }

        if (Matches(group, MemberHistoryGroups.Payments))
        {
            items.AddRange(await PaymentHistoryAsync(memberId, cancellationToken));
        }

        if (Matches(group, MemberHistoryGroups.Bookings))
        {
            items.AddRange(await BookingHistoryAsync(memberId, cancellationToken));
        }

        if (Matches(group, MemberHistoryGroups.PtSessions))
        {
            items.AddRange(await PtSessionHistoryAsync(memberId, cancellationToken));
        }

        if (Matches(group, MemberHistoryGroups.Attendances))
        {
            items.AddRange(await AttendanceHistoryAsync(memberId, cancellationToken));
        }

        if (Matches(group, MemberHistoryGroups.WorkoutPlans))
        {
            items.AddRange(await WorkoutPlanHistoryAsync(memberId, actor.IsStaff, cancellationToken));
        }

        if (Matches(group, MemberHistoryGroups.WorkoutResults))
        {
            items.AddRange(await WorkoutResultHistoryAsync(memberId, actor.IsStaff, cancellationToken));
        }

        if (Matches(group, MemberHistoryGroups.SupportRequests))
        {
            items.AddRange(await SupportRequestHistoryAsync(memberId, cancellationToken));
        }

        var ordered = items
            .OrderByDescending(item => item.OccurredAt)
            .ThenBy(item => item.Title, StringComparer.Ordinal)
            .ToList();
        var totalCount = ordered.Count;

        return MemberHistoryResult.Success(new MemberHistoryResponse
        {
            Group = group?.ToLowerInvariant() ?? AllHistoryGroups,
            Items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
        });
    }

    private const string AllHistoryGroups = "all";

    private static bool Matches(string? group, string historyGroup)
        => group is null || string.Equals(group, historyGroup, StringComparison.OrdinalIgnoreCase);

    private async Task<List<MemberHistoryItem>> MembershipHistoryAsync(
        Guid memberId,
        CancellationToken cancellationToken)
        => (await db.Memberships
                .AsNoTracking()
                .Where(item => item.MemberId == memberId)
                .ToListAsync(cancellationToken))
            .Select(item => new MemberHistoryItem
            {
                Type = "Membership",
                Id = item.MembershipId,
                OccurredAt = item.CreatedAt,
                Title = item.MembershipNumber,
                Status = item.Status,
                Amount = item.PriceAtPurchase,
            })
            .ToList();

    private async Task<List<MemberHistoryItem>> PaymentHistoryAsync(
        Guid memberId,
        CancellationToken cancellationToken)
        => (await db.Payments
                .AsNoTracking()
                .Where(item => item.MemberId == memberId)
                .ToListAsync(cancellationToken))
            .Select(item => new MemberHistoryItem
            {
                Type = "Payment",
                Id = item.PaymentId,
                OccurredAt = item.PaidAt ?? item.CreatedAt,
                Title = item.PaymentNumber,
                Status = item.Status,
                Amount = item.Amount,
            })
            .ToList();

    private async Task<List<MemberHistoryItem>> BookingHistoryAsync(
        Guid memberId,
        CancellationToken cancellationToken)
        => (await db.Bookings
                .AsNoTracking()
                .Where(item => item.MemberId == memberId)
                .ToListAsync(cancellationToken))
            .Select(item => new MemberHistoryItem
            {
                Type = "Booking",
                Id = item.BookingId,
                OccurredAt = item.BookedAt,
                Title = item.BookingNumber,
                Status = item.Status,
            })
            .ToList();

    private async Task<List<MemberHistoryItem>> PtSessionHistoryAsync(
        Guid memberId,
        CancellationToken cancellationToken)
        => (await db.PTSessions
                .AsNoTracking()
                .Where(item => item.MemberId == memberId)
                .ToListAsync(cancellationToken))
            .Select(item => new MemberHistoryItem
            {
                Type = "PTSession",
                Id = item.PTSessionId,
                OccurredAt = item.StartAt,
                Title = item.PTNumber,
                Status = item.Status,
            })
            .ToList();

    private async Task<List<MemberHistoryItem>> AttendanceHistoryAsync(
        Guid memberId,
        CancellationToken cancellationToken)
        => (await db.Attendances
                .AsNoTracking()
                .Where(item => item.MemberId == memberId)
                .ToListAsync(cancellationToken))
            .Select(item => new MemberHistoryItem
            {
                Type = "Attendance",
                Id = item.AttendanceId,
                OccurredAt = item.RecordedAt,
                Title = "Attendance",
                Status = item.Status,
            })
            .ToList();

    private async Task<List<MemberHistoryItem>> WorkoutPlanHistoryAsync(
        Guid memberId,
        bool includeHiddenPlans,
        CancellationToken cancellationToken)
        => (await db.WorkoutPlans
                .AsNoTracking()
                .Where(item => item.MemberId == memberId
                    && (includeHiddenPlans || item.VisibleToMember))
                .ToListAsync(cancellationToken))
            .Select(item => new MemberHistoryItem
            {
                Type = "WorkoutPlan",
                Id = item.WorkoutPlanId,
                OccurredAt = item.CreatedAt,
                Title = item.Name,
                Status = item.Status,
            })
            .ToList();

    private async Task<List<MemberHistoryItem>> WorkoutResultHistoryAsync(
        Guid memberId,
        bool includeHiddenResults,
        CancellationToken cancellationToken)
        => (await db.WorkoutResults
                .AsNoTracking()
                .Where(item => item.MemberId == memberId
                    && (includeHiddenResults
                        || (item.WorkoutPlanId != null
                            && db.WorkoutPlans.Any(plan => plan.WorkoutPlanId == item.WorkoutPlanId
                                && plan.VisibleToMember))))
                .ToListAsync(cancellationToken))
            .Select(item => new MemberHistoryItem
            {
                Type = "WorkoutResult",
                Id = item.WorkoutResultId,
                OccurredAt = item.PerformedAt,
                Title = "Workout result",
                Status = item.Status,
            })
            .ToList();

    private async Task<List<MemberHistoryItem>> SupportRequestHistoryAsync(
        Guid memberId,
        CancellationToken cancellationToken)
        => (await db.Messages
                .AsNoTracking()
                .Where(item => item.MessageType == "SupportRequest" && item.MemberId == memberId)
                .ToListAsync(cancellationToken))
            .Select(item => new MemberHistoryItem
            {
                Type = "SupportRequest",
                Id = item.MessageId,
                OccurredAt = item.CreatedAt,
                Title = item.Code ?? item.Subject ?? "Support request",
                Status = item.Status,
            })
            .ToList();

    public async Task<MemberResult> CreateAsync(
        CreateMemberRequest request,
        MemberActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var fullName = request.FullName.Trim();
        if (fullName.Length == 0)
        {
            return MemberResult.Failure(MemberErrorCodes.ValidationError, "FullName is required.");
        }

        if (request.DateOfBirth is { } dateOfBirth && dateOfBirth > Today)
        {
            return MemberResult.Failure(
                MemberErrorCodes.ValidationError,
                "DateOfBirth cannot be in the future.");
        }

        if (!string.IsNullOrWhiteSpace(request.Gender)
            && !AllowedGenders.Contains(request.Gender.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            return MemberResult.Failure(
                MemberErrorCodes.ValidationError,
                "Gender must be Male, Female or Other.");
        }

        if (!TryNormalizePhone(request.PhoneNumber, out var phoneNumber))
        {
            return MemberResult.Failure(
                MemberErrorCodes.ValidationError,
                "PhoneNumber is not a valid phone number.");
        }

        var email = NormalizeEmail(request.Email);
        if (request.Email is not null && email is null)
        {
            return MemberResult.Failure(MemberErrorCodes.ValidationError, "Email is not valid.");
        }

        if (await db.Members.AnyAsync(member => member.PhoneNumber == phoneNumber, cancellationToken))
        {
            return MemberResult.Failure(
                MemberErrorCodes.AlreadyExists,
                "Another member already uses this phone number.");
        }

        string? userId = null;
        if (!string.IsNullOrWhiteSpace(request.UserId))
        {
            if (!Guid.TryParse(request.UserId, out var parsedUserId))
            {
                return MemberResult.Failure(MemberErrorCodes.ValidationError, "UserId is not valid.");
            }

            var user = await userManager.FindByIdAsync(parsedUserId.ToString());
            if (user is null)
            {
                return MemberResult.Failure(MemberErrorCodes.ValidationError, "UserId does not exist.");
            }

            if (await db.Members.AnyAsync(member => member.UserId == user.Id, cancellationToken))
            {
                return MemberResult.Failure(
                    MemberErrorCodes.AlreadyExists,
                    "This account is already linked to another member.");
            }

            if (await userManager.IsInRoleAsync(user, BusinessRoles.CenterManager))
                return MemberResult.Failure(MemberErrorCodes.Forbidden, "Center Manager accounts cannot be linked through member creation.");

            userId = user.Id;
        }

        var member = new Member
        {
            MemberNumber = CreateMemberNumber(),
            UserId = userId,
            FullName = fullName,
            DateOfBirth = request.DateOfBirth,
            Gender = NormalizeGender(request.Gender),
            Email = email,
            PhoneNumber = phoneNumber,
            Address = Trim(request.Address),
            EmergencyContactName = Trim(request.EmergencyContactName),
            EmergencyContactPhone = Trim(request.EmergencyContactPhone),
            Status = "Active",
            Notes = Trim(request.Notes),
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actor.UserId,
        };

        db.Members.Add(member);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return MemberResult.Failure(
                MemberErrorCodes.AlreadyExists,
                "The member could not be created because its identifiers are already used.");
        }

        await auditWriter.TryWriteAsync(
            actor.UserId,
            "CreateMember",
            "Member",
            member.MemberId,
            "Member profile created.",
            ipAddress,
            null,
            JsonSerializer.Serialize(ToResponse(member)),
            cancellationToken);

        return MemberResult.Success(ToResponse(member));
    }

    public async Task<MemberResult> UpdateAsync(
        Guid memberId,
        UpdateMemberRequest request,
        MemberActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var member = await db.Members
            .FirstOrDefaultAsync(item => item.MemberId == memberId, cancellationToken);

        if (member is null)
        {
            return MemberResult.Failure(MemberErrorCodes.NotFound, "The member was not found.");
        }

        var isOwner = member.UserId is not null && member.UserId == actor.UserId;
        if (!actor.IsStaff && !isOwner)
        {
            return MemberResult.Failure(
                MemberErrorCodes.Forbidden,
                "You can only update your own member profile.");
        }

        if (!actor.IsStaff && HasStaffOnlyChange(request))
        {
            return MemberResult.Failure(
                MemberErrorCodes.Forbidden,
                "Members can only update their address directly.");
        }

        if (!actor.IsManager && request.Notes is not null)
        {
            return MemberResult.Failure(
                MemberErrorCodes.Forbidden,
                "Only a Center Manager can change the member notes.");
        }

        if (request.DateOfBirth is { } dateOfBirth && dateOfBirth > Today)
        {
            return MemberResult.Failure(
                MemberErrorCodes.ValidationError,
                "DateOfBirth cannot be in the future.");
        }

        if (request.Gender is not null
            && !AllowedGenders.Contains(request.Gender.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            return MemberResult.Failure(
                MemberErrorCodes.ValidationError,
                "Gender must be Male, Female or Other.");
        }

        string? phoneNumber = null;
        if (request.PhoneNumber is not null)
        {
            if (!TryNormalizePhone(request.PhoneNumber, out phoneNumber))
            {
                return MemberResult.Failure(
                    MemberErrorCodes.ValidationError,
                    "PhoneNumber is not a valid phone number.");
            }

            if (await db.Members.AnyAsync(
                    item => item.PhoneNumber == phoneNumber && item.MemberId != memberId,
                    cancellationToken))
            {
                return MemberResult.Failure(
                    MemberErrorCodes.AlreadyExists,
                    "Another member already uses this phone number.");
            }
        }

        var email = NormalizeEmail(request.Email);
        if (request.Email is not null && email is null)
        {
            return MemberResult.Failure(MemberErrorCodes.ValidationError, "Email is not valid.");
        }

        if (request.FullName is not null && request.FullName.Trim().Length == 0)
            return MemberResult.Failure(MemberErrorCodes.ValidationError, "FullName is required.");
        if (member.UserId is not null && (email is not null || phoneNumber is not null))
        {
            var user = await userManager.FindByIdAsync(member.UserId);
            if (user is null)
                return MemberResult.Failure(MemberErrorCodes.ValidationError, "The linked account no longer exists.");
            if (await userManager.IsInRoleAsync(user, BusinessRoles.CenterManager))
                return MemberResult.Failure(MemberErrorCodes.Forbidden, "Center Manager login details cannot be changed through a member profile.");
            var sync = await LinkedAccountUpdates.SetContactAsync(userManager, user, email, phoneNumber);
            if (!sync.Succeeded)
                return MemberResult.Failure(MemberErrorCodes.AlreadyExists, string.Join(" ", sync.Errors.Select(error => error.Description)));
        }

        var before = JsonSerializer.Serialize(ToResponse(member));
        var changed = false;

        if (request.FullName is not null)
        {
            var fullName = request.FullName.Trim();
            if (fullName.Length == 0)
            {
                return MemberResult.Failure(MemberErrorCodes.ValidationError, "FullName is required.");
            }

            member.FullName = fullName;
            changed = true;
        }

        if (request.DateOfBirth is not null)
        {
            member.DateOfBirth = request.DateOfBirth;
            changed = true;
        }

        if (request.Gender is not null)
        {
            member.Gender = NormalizeGender(request.Gender);
            changed = true;
        }

        if (request.Email is not null)
        {
            member.Email = email;
            changed = true;
        }

        if (phoneNumber is not null)
        {
            member.PhoneNumber = phoneNumber;
            changed = true;
        }

        if (request.Address is not null)
        {
            member.Address = Trim(request.Address);
            changed = true;
        }

        if (request.EmergencyContactName is not null)
        {
            member.EmergencyContactName = Trim(request.EmergencyContactName);
            changed = true;
        }

        if (request.EmergencyContactPhone is not null)
        {
            member.EmergencyContactPhone = Trim(request.EmergencyContactPhone);
            changed = true;
        }

        if (request.Notes is not null)
        {
            member.Notes = Trim(request.Notes);
            changed = true;
        }

        if (!changed)
        {
            return MemberResult.Success(ToResponse(member));
        }

        member.UpdatedAt = DateTime.UtcNow;
        member.UpdatedBy = actor.UserId;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return MemberResult.Failure(
                MemberErrorCodes.ConcurrencyConflict,
                "The member was changed by someone else. Reload it and try again.");
        }
        catch (DbUpdateException)
        {
            return MemberResult.Failure(MemberErrorCodes.AlreadyExists,
                "The profile or linked account identifiers are already used.");
        }


        var after = JsonSerializer.Serialize(ToResponse(member));
        await auditWriter.TryWriteAsync(
            actor.UserId,
            "UpdateMember",
            "Member",
            member.MemberId,
            "Member profile updated.",
            ipAddress,
            before,
            after,
            cancellationToken);

        return MemberResult.Success(ToResponse(member));
    }

    public async Task<OperationResult> BlockAsync(
        Guid memberId,
        string reason,
        MemberActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var mutationLock = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var member = await db.Members
            .FirstOrDefaultAsync(item => item.MemberId == memberId, cancellationToken);

        if (member is null)
        {
            return OperationResult.Failure(MemberErrorCodes.NotFound, "The member was not found.");
        }

        var accountUpdate = await LinkedAccountUpdates.SetStatusAsync(db, userManager, member.UserId, false, cancellationToken);
        if (!accountUpdate.Succeeded)
            return OperationResult.Failure(accountUpdate.ErrorCode == AuthErrorCodes.Forbidden ? MemberErrorCodes.Forbidden : MemberErrorCodes.ValidationError, accountUpdate.Detail!);

        var before = JsonSerializer.Serialize(ToResponse(member));
        member.Status = "Blocked";
        member.UpdatedAt = DateTime.UtcNow;
        member.UpdatedBy = actor.UserId;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure(
                MemberErrorCodes.ConcurrencyConflict,
                "The member was changed by someone else. Reload it and try again.");
        }

        await auditWriter.TryWriteAsync(
            actor.UserId,
            "BlockMember",
            "Member",
            member.MemberId,
            reason.Trim(),
            ipAddress,
            before,
            JsonSerializer.Serialize(ToResponse(member)),
            cancellationToken);

        return OperationResult.Success();
    }

    public async Task<OperationResult> ActivateAsync(
        Guid memberId,
        MemberActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var mutationLock = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var member = await db.Members
            .FirstOrDefaultAsync(item => item.MemberId == memberId, cancellationToken);

        if (member is null)
        {
            return OperationResult.Failure(MemberErrorCodes.NotFound, "The member was not found.");
        }

        var accountUpdate = await LinkedAccountUpdates.SetStatusAsync(db, userManager, member.UserId, true, cancellationToken);
        if (!accountUpdate.Succeeded)
            return OperationResult.Failure(accountUpdate.ErrorCode == AuthErrorCodes.Forbidden ? MemberErrorCodes.Forbidden : MemberErrorCodes.ValidationError, accountUpdate.Detail!);

        var before = JsonSerializer.Serialize(ToResponse(member));
        member.Status = "Active";
        member.UpdatedAt = DateTime.UtcNow;
        member.UpdatedBy = actor.UserId;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Failure(
                MemberErrorCodes.ConcurrencyConflict,
                "The member was changed by someone else. Reload it and try again.");
        }

        await auditWriter.TryWriteAsync(
            actor.UserId,
            "ActivateMember",
            "Member",
            member.MemberId,
            "Member reactivated.",
            ipAddress,
            before,
            JsonSerializer.Serialize(ToResponse(member)),
            cancellationToken);

        return OperationResult.Success();
    }

    public async Task<MemberResult> ProvisionAccountAsync(
        Guid memberId,
        MemberActor actor,
        string? ipAddress,
        ProvisionMemberAccountRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsStaff)
        {
            return MemberResult.Failure(
                MemberErrorCodes.Forbidden,
                "Only staff can provision a member account.");
        }

        if (request?.Password is not null && !actor.IsManager)
            return MemberResult.Failure(MemberErrorCodes.Forbidden, "Only a Center Manager can set an initial password.");

        var member = await db.Members.FirstOrDefaultAsync(
            item => item.MemberId == memberId,
            cancellationToken);

        if (member is null)
        {
            return MemberResult.Failure(MemberErrorCodes.NotFound, "The member was not found.");
        }

        if (member.Status != "Active")
            return MemberResult.Failure(MemberErrorCodes.ValidationError, "Only active members can receive a login account.");

        if (!string.IsNullOrWhiteSpace(member.UserId))
        {
            return MemberResult.Failure(
                MemberErrorCodes.AlreadyExists,
                "This member already has a linked account.");
        }

        var email = NormalizeEmail(member.Email);
        if (email is null)
        {
            return MemberResult.Failure(
                MemberErrorCodes.ValidationError,
                "The member needs a valid email before an account can be created.");
        }

        var user = await userManager.FindByEmailAsync(email);
        ApplicationUser? createdUser = null;
        if (user is not null && await userManager.IsInRoleAsync(user, BusinessRoles.CenterManager))
            return MemberResult.Failure(MemberErrorCodes.Forbidden, "Center Manager accounts cannot be linked through member provisioning.");
        if (user is not null && request?.Password is not null)
            return MemberResult.Failure(MemberErrorCodes.AlreadyExists, "This email already belongs to an account. Its password cannot be replaced through provisioning.");

        if (user is not null && await db.Members.AnyAsync(
                item => item.UserId == user.Id && item.MemberId != memberId,
                cancellationToken))
        {
            return MemberResult.Failure(
                MemberErrorCodes.AlreadyExists,
                "This account is already linked to another member.");
        }

        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                PhoneNumber = member.PhoneNumber,
                EmailConfirmed = true,
                AccountStatus = "Active",
            };

            var createResult = await userManager.CreateAsync(user, request?.Password ?? CreateRandomPassword());
            if (!createResult.Succeeded)
            {
                return MemberResult.Failure(
                    MemberErrorCodes.ValidationError,
                    string.Join(" ", createResult.Errors.Select(error => error.Description)));
            }

            createdUser = user;
        }

        if (!await roleManager.RoleExistsAsync(BusinessRoles.Member))
        {
            await roleManager.CreateAsync(new IdentityRole(BusinessRoles.Member));
        }

        if (!await userManager.IsInRoleAsync(user, BusinessRoles.Member))
        {
            var roleResult = await userManager.AddToRoleAsync(user, BusinessRoles.Member);
            if (!roleResult.Succeeded)
            {
                if (createdUser is not null)
                {
                    await userManager.DeleteAsync(createdUser);
                }

                return MemberResult.Failure(
                    MemberErrorCodes.ValidationError,
                    string.Join(" ", roleResult.Errors.Select(error => error.Description)));
            }
        }

        member.UserId = user.Id;
        member.UpdatedAt = DateTime.UtcNow;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.Entry(member).State = EntityState.Unchanged;
            if (createdUser is not null)
                await userManager.DeleteAsync(createdUser);
            return MemberResult.Failure(
                MemberErrorCodes.ConcurrencyConflict,
                "The member account could not be linked because the profile changed.");
        }

        await auditWriter.TryWriteAsync(
            actor.UserId,
            "ProvisionMemberAccount",
            "Member",
            member.MemberId,
            "Linked a login account to the member profile.",
            ipAddress,
            null,
            JsonSerializer.Serialize(ToResponse(member)),
            cancellationToken);

        if (request?.Password is null)
            await SendPasswordSetupEmailAsync(user, email, cancellationToken);

        return MemberResult.Success(ToResponse(member));
    }

    private async Task SendPasswordSetupEmailAsync(
        ApplicationUser user,
        string recipient,
        CancellationToken cancellationToken)
    {
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = $"{_passwordReset.ResetUrl}?email={Uri.EscapeDataString(recipient)}&token={Uri.EscapeDataString(token)}";
        var body = "Your member account is ready. Open this link to choose your password."
            + Environment.NewLine
            + Environment.NewLine
            + link;

        try
        {
            await emailSender.SendAsync(recipient, "Set your Sports Center password", body, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogPasswordEmailFailure(logger, exception, recipient);
        }
    }

    [LoggerMessage(
        EventId = 9101,
        Level = LogLevel.Warning,
        Message = "Could not send the member password setup email to {Recipient}.")]
    private static partial void LogPasswordEmailFailure(ILogger logger, Exception exception, string recipient);

    private static string CreateRandomPassword()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%";
        Span<char> buffer = stackalloc char[20];
        for (var index = 0; index < buffer.Length; index++)
        {
            buffer[index] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        }

        return string.Concat(new string(buffer), "Aa1!");
    }

    private static bool HasStaffOnlyChange(UpdateMemberRequest request)
        => request.FullName is not null
            || request.DateOfBirth is not null
            || request.Gender is not null
            || request.Email is not null
            || request.PhoneNumber is not null
            || request.EmergencyContactName is not null
            || request.EmergencyContactPhone is not null
            || request.Notes is not null;

    private static string CreateMemberNumber()
        => $"MB-{DateTime.UtcNow:yyyyMMdd}-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant();

    private static bool TryNormalizePhone(string input, out string normalized)
    {
        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 11 && digits.StartsWith("84", StringComparison.Ordinal))
        {
            digits = string.Concat("0", digits.AsSpan(2));
        }

        normalized = digits;
        return digits.Length is 10 or 11
            && digits[0] == '0'
            && digits.All(char.IsAsciiDigit);
    }

    private static string? NormalizeEmail(string? email)
    {
        var trimmed = Trim(email);
        if (trimmed is null)
        {
            return null;
        }

        var normalized = trimmed.ToLowerInvariant();
        return new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(normalized)
            ? normalized
            : null;
    }

    private static string? NormalizeGender(string? gender)
        => AllowedGenders.FirstOrDefault(item =>
            string.Equals(item, gender?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string NormalizeStatus(string status)
    {
        var trimmed = status.Trim();
        return char.ToUpperInvariant(trimmed[0]) + trimmed[1..].ToLowerInvariant();
    }

    private static string? Trim(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static IOrderedQueryable<Member> ApplySort(
        IQueryable<Member> members,
        string? sortBy,
        string? sortDirection)
    {
        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        return sortBy?.ToLowerInvariant() switch
        {
            "fullname" => descending
                ? members.OrderByDescending(member => member.FullName)
                : members.OrderBy(member => member.FullName),
            "membernumber" => descending
                ? members.OrderByDescending(member => member.MemberNumber)
                : members.OrderBy(member => member.MemberNumber),
            _ => descending
                ? members.OrderByDescending(member => member.CreatedAt)
                : members.OrderBy(member => member.CreatedAt),
        };
    }

    private static MemberResponse ToResponse(Member member) => new()
    {
        MemberId = member.MemberId,
        MemberNumber = member.MemberNumber,
        UserId = member.UserId,
        FullName = member.FullName,
        DateOfBirth = member.DateOfBirth,
        Gender = member.Gender,
        Email = member.Email,
        PhoneNumber = member.PhoneNumber,
        Address = member.Address,
        EmergencyContactName = member.EmergencyContactName,
        EmergencyContactPhone = member.EmergencyContactPhone,
        Status = member.Status,
        Notes = member.Notes,
        CreatedAt = member.CreatedAt,
        UpdatedAt = member.UpdatedAt,
    };
}
