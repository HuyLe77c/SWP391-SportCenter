using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Members;

public sealed class MemberService(
    SportsCenterDbContext db,
    UserManager<ApplicationUser> userManager,
    AuditWriter auditWriter) : IMemberService
{
    private static readonly string[] AllowedGenders = ["Male", "Female", "Other"];
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    public async Task<MemberPageResponse> SearchAsync(
        MemberQuery query,
        CancellationToken cancellationToken = default)
    {
        var members = db.Members.AsNoTracking();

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
        var member = await db.Members
            .FirstOrDefaultAsync(item => item.MemberId == memberId, cancellationToken);

        if (member is null)
        {
            return OperationResult.Failure(MemberErrorCodes.NotFound, "The member was not found.");
        }

        if (member.Status == "Blocked")
        {
            return OperationResult.Success();
        }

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
        var member = await db.Members
            .FirstOrDefaultAsync(item => item.MemberId == memberId, cancellationToken);

        if (member is null)
        {
            return OperationResult.Failure(MemberErrorCodes.NotFound, "The member was not found.");
        }

        if (member.Status == "Active")
        {
            return OperationResult.Success();
        }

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
