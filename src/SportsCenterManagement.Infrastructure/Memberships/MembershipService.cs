using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Plans;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Memberships;

public sealed class MembershipService(
    SportsCenterDbContext db,
    AuditWriter auditWriter,
    NotificationPublisher notifications) : IMembershipService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<MembershipResult> PurchaseAsync(
        Guid memberId,
        PurchaseMembershipRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var member = await db.Members
            .FirstOrDefaultAsync(item => item.MemberId == memberId, cancellationToken);
        if (member is null)
        {
            return MembershipResult.Failure(MembershipErrorCodes.MemberNotFound, "The member was not found.");
        }

        if (member.Status != "Active")
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.MemberInactive,
                $"A member with status {member.Status} cannot buy a membership.");
        }

        var plan = await db.Plans
            .FirstOrDefaultAsync(item => item.PlanId == request.PlanId, cancellationToken);
        if (plan is null)
        {
            return MembershipResult.Failure(MembershipErrorCodes.PlanNotFound, "The plan was not found.");
        }

        var now = DateTime.UtcNow;
        if (!plan.IsActive
            || (plan.EffectiveFrom is { } from && from > now)
            || (plan.EffectiveTo is { } to && to <= now))
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.PlanInactive,
                "The plan is not on sale at this time.");
        }

        var current = await db.Memberships
            .Where(item => item.MemberId == memberId && (item.Status == "Active" || item.Status == "Suspended"))
            .Select(item => new { item.MembershipId, item.Status })
            .FirstOrDefaultAsync(cancellationToken);
        if (current is not null)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.MembershipAlreadyActive,
                "The member already has a current membership. Use the renewal flow.");
        }

        var receiver = await ResolveReceiverAsync(request.ReceivedByEmployeeId, actorUserId, cancellationToken);
        if (receiver is null)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ReceiverRequired,
                "A cash payment needs the employee who received it.");
        }

        var startAt = now;
        var endAt = CalculateEndAt(startAt, plan.DurationValue, plan.DurationUnit);

        var order = new Order
        {
            OrderId = Guid.NewGuid(),
            OrderNumber = CreateNumber("ORD"),
            MemberId = memberId,
            PlanId = plan.PlanId,
            OrderType = "Membership",
            Subtotal = plan.Price,
            DiscountAmount = 0,
            TaxAmount = 0,
            Status = "Paid",
            CreatedAt = now,
            CreatedBy = actorUserId,
        };

        var payment = new Payment
        {
            PaymentId = Guid.NewGuid(),
            PaymentNumber = CreateNumber("PAY"),
            OrderId = order.OrderId,
            MemberId = memberId,
            Amount = plan.Price,
            Currency = "VND",
            Method = "Cash",
            Status = "Succeeded",
            PaidAt = now,
            ReceivedBy = receiver.EmployeeId,
            ReceiptCode = CreateNumber("RC"),
            ReceiptTime = now,
            CreatedAt = now,
        };

        var membership = new Membership
        {
            MembershipId = Guid.NewGuid(),
            MembershipNumber = CreateNumber("MBR"),
            MemberId = memberId,
            PlanId = plan.PlanId,
            PaymentId = payment.PaymentId,
            PlanNameAtPurchase = plan.Name,
            PriceAtPurchase = plan.Price,
            BenefitsAtPurchaseJson = plan.BenefitsJson,
            StartAt = startAt,
            EndAt = endAt,
            Status = "Active",
            CreatedAt = now,
            CreatedBy = actorUserId,
        };

        payment.OrderId = order.OrderId;
        membership.PaymentId = payment.PaymentId;

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        db.Orders.Add(order);
        db.Payments.Add(payment);
        db.Memberships.Add(membership);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (DbUpdateException)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.MembershipAlreadyActive,
                "The membership could not be created because the member already has a current one.");
        }

        var response = ToResponse(membership);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "PurchaseMembership",
            "Membership",
            membership.MembershipId,
            "Membership purchased with a cash payment.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response, JsonOptions),
            cancellationToken);

        return MembershipResult.Success(response);
    }

    public async Task<MembershipResult> GetAsync(
        Guid membershipId,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default)
    {
        var membership = await db.Memberships
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.MembershipId == membershipId, cancellationToken);

        if (membership is null)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.MembershipNotFound,
                "The membership was not found.");
        }

        if (!isStaff && !await OwnsMemberAsync(membership.MemberId, actorUserId, cancellationToken))
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.Forbidden,
                "You can only read your own memberships.");
        }

        return MembershipResult.Success(ToResponse(membership));
    }

    public async Task<MembershipListResponse> ListForMemberAsync(
        Guid memberId,
        int page,
        int pageSize,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default)
    {
        var safePage = page < 1 ? 1 : page;
        var safePageSize = pageSize is < 1 or > 100 ? 20 : pageSize;

        if (!isStaff && !await OwnsMemberAsync(memberId, actorUserId, cancellationToken))
        {
            return new MembershipListResponse { Page = safePage, PageSize = safePageSize };
        }

        var memberships = db.Memberships.AsNoTracking().Where(item => item.MemberId == memberId);
        var totalCount = await memberships.CountAsync(cancellationToken);
        var items = await memberships
            .OrderByDescending(item => item.CreatedAt)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);

        return new MembershipListResponse
        {
            Items = items.Select(ToResponse).ToList(),
            Page = safePage,
            PageSize = safePageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)safePageSize),
        };
    }

    public async Task<EntitlementResponse> CheckEntitlementAsync(
        Guid memberId,
        string? benefitType,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var membership = await db.Memberships
            .AsNoTracking()
            .Where(item => item.MemberId == memberId && (item.Status == "Active" || item.Status == "Suspended"))
            .OrderByDescending(item => item.EndAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (membership is null)
        {
            return new EntitlementResponse { Allowed = false, Reason = "The member has no active membership." };
        }

        if (membership.Status == "Suspended")
        {
            return new EntitlementResponse
            {
                Allowed = false,
                MembershipId = membership.MembershipId,
                MembershipStatus = membership.Status,
                StartAt = membership.StartAt,
                EndAt = membership.EndAt,
                BenefitType = benefitType,
                Reason = "The membership is suspended.",
            };
        }

        if (now < membership.StartAt || now > membership.EndAt)
        {
            return new EntitlementResponse
            {
                Allowed = false,
                MembershipId = membership.MembershipId,
                MembershipStatus = membership.Status,
                StartAt = membership.StartAt,
                EndAt = membership.EndAt,
                BenefitType = benefitType,
                Reason = "The membership is outside its validity period.",
            };
        }

        if (string.IsNullOrWhiteSpace(benefitType))
        {
            return new EntitlementResponse
            {
                Allowed = true,
                MembershipId = membership.MembershipId,
                MembershipStatus = membership.Status,
                StartAt = membership.StartAt,
                EndAt = membership.EndAt,
                Reason = "The membership is active.",
            };
        }

        var benefits = PlanService.ParseBenefits(membership.BenefitsAtPurchaseJson);
        var benefit = benefits.FirstOrDefault(item =>
            string.Equals(item.Type, benefitType.Trim(), StringComparison.OrdinalIgnoreCase));

        if (benefit is null)
        {
            return new EntitlementResponse
            {
                Allowed = false,
                MembershipId = membership.MembershipId,
                MembershipStatus = membership.Status,
                StartAt = membership.StartAt,
                EndAt = membership.EndAt,
                BenefitType = benefitType,
                Reason = $"The membership does not include the {benefitType} benefit.",
            };
        }

        if (!benefit.IsUnlimited)
        {
            var allowance = benefit.Value ?? 0;
            var used = await MembershipUsage.CommittedAsync(
                db,
                membership.MembershipId,
                benefit.Type,
                cancellationToken);
            if (allowance <= 0 || used >= allowance)
            {
                return new EntitlementResponse
                {
                    Allowed = false,
                    MembershipId = membership.MembershipId,
                    MembershipStatus = membership.Status,
                    StartAt = membership.StartAt,
                    EndAt = membership.EndAt,
                    BenefitType = benefit.Type,
                    Benefit = benefit,
                    Reason = "The benefit has no remaining allowance.",
                };
            }
        }

        return new EntitlementResponse
        {
            Allowed = true,
            MembershipId = membership.MembershipId,
            MembershipStatus = membership.Status,
            StartAt = membership.StartAt,
            EndAt = membership.EndAt,
            BenefitType = benefit.Type,
            Benefit = benefit,
            Reason = "The membership covers this benefit.",
        };
    }

    private async Task<Employee?> ResolveReceiverAsync(
        Guid? requestedEmployeeId,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        if (requestedEmployeeId is not null)
        {
            return await db.Employees
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    employee => employee.EmployeeId == requestedEmployeeId && employee.Status == "Active",
                    cancellationToken);
        }

        if (actorUserId is null)
        {
            return null;
        }

        return await db.Employees
            .AsNoTracking()
            .FirstOrDefaultAsync(
                employee => employee.UserId == actorUserId && employee.Status == "Active",
                cancellationToken);
    }

    public async Task<MembershipResult> RenewAsync(
        Guid membershipId,
        RenewMembershipRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var current = await db.Memberships
            .FirstOrDefaultAsync(item => item.MembershipId == membershipId, cancellationToken);
        if (current is null)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.MembershipNotFound,
                "The membership was not found.");
        }

        var member = await db.Members
            .FirstOrDefaultAsync(item => item.MemberId == current.MemberId, cancellationToken);
        if (member is null)
        {
            return MembershipResult.Failure(MembershipErrorCodes.MemberNotFound, "The member was not found.");
        }

        if (member.Status != "Active")
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.MemberInactive,
                $"A member with status {member.Status} cannot renew a membership.");
        }

        var plan = await db.Plans
            .FirstOrDefaultAsync(item => item.PlanId == request.PlanId, cancellationToken);
        if (plan is null)
        {
            return MembershipResult.Failure(MembershipErrorCodes.PlanNotFound, "The plan was not found.");
        }

        var now = DateTime.UtcNow;
        if (!plan.IsActive
            || (plan.EffectiveFrom is { } from && from > now)
            || (plan.EffectiveTo is { } to && to <= now))
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.PlanInactive,
                "The plan is not on sale at this time.");
        }

        var receiver = await ResolveReceiverAsync(request.ReceivedByEmployeeId, actorUserId, cancellationToken);
        if (receiver is null)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ReceiverRequired,
                "A cash payment needs the employee who received it.");
        }

        var startAt = current.Status is "Active" or "Suspended" ? current.EndAt : now;
        if (startAt < now)
        {
            startAt = now;
        }

        var status = startAt > now ? "Scheduled" : "Active";
        var endAt = CalculateEndAt(startAt, plan.DurationValue, plan.DurationUnit);

        var order = new Order
        {
            OrderId = Guid.NewGuid(),
            OrderNumber = CreateNumber("ORD"),
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            OrderType = "Membership",
            Subtotal = plan.Price,
            DiscountAmount = 0,
            TaxAmount = 0,
            Status = "Paid",
            CreatedAt = now,
            CreatedBy = actorUserId,
        };

        var payment = new Payment
        {
            PaymentId = Guid.NewGuid(),
            OrderId = order.OrderId,
            PaymentNumber = CreateNumber("PAY"),
            MemberId = member.MemberId,
            Amount = plan.Price,
            Currency = "VND",
            Method = "Cash",
            Status = "Succeeded",
            PaidAt = now,
            ReceivedBy = receiver.EmployeeId,
            ReceiptCode = CreateNumber("RC"),
            ReceiptTime = now,
            CreatedAt = now,
        };

        var membership = new Membership
        {
            MembershipId = Guid.NewGuid(),
            MembershipNumber = CreateNumber("MBR"),
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            PaymentId = payment.PaymentId,
            RenewedFromId = current.MembershipId,
            PlanNameAtPurchase = plan.Name,
            PriceAtPurchase = plan.Price,
            BenefitsAtPurchaseJson = plan.BenefitsJson,
            StartAt = startAt,
            EndAt = endAt,
            Status = status,
            CreatedAt = now,
            CreatedBy = actorUserId,
        };

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        db.Orders.Add(order);
        db.Payments.Add(payment);
        db.Memberships.Add(membership);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (DbUpdateException)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.MembershipAlreadyActive,
                "The renewal could not be created because the member already has a current membership.");
        }

        var response = ToResponse(membership);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "RenewMembership",
            "Membership",
            membership.MembershipId,
            $"Membership renewed from {current.MembershipNumber}.",
            ipAddress,
            JsonSerializer.Serialize(ToResponse(current), JsonOptions),
            JsonSerializer.Serialize(response, JsonOptions),
            cancellationToken);

        return MembershipResult.Success(response);
    }

    public async Task<MembershipResult> PauseAsync(
        Guid membershipId,
        PauseMembershipRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var membership = await db.Memberships
            .FirstOrDefaultAsync(item => item.MembershipId == membershipId, cancellationToken);
        if (membership is null)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.MembershipNotFound,
                "The membership was not found.");
        }

        if (membership.Status != "Active")
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ValidationError,
                "Only an active membership can be paused.");
        }

        if (request.PauseEndAt <= request.PauseStartAt)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ValidationError,
                "PauseEndAt must be later than PauseStartAt.");
        }

        if (request.PauseEndAt > request.PauseStartAt.AddDays(30))
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ValidationError,
                "A pause cannot be longer than 30 days.");
        }

        if (request.PauseStartAt < DateTime.UtcNow.AddDays(-1))
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ValidationError,
                "PauseStartAt cannot be in the past.");
        }

        var before = JsonSerializer.Serialize(ToResponse(membership), JsonOptions);
        membership.Status = "Suspended";
        membership.PauseStartAt = request.PauseStartAt;
        membership.PauseEndAt = request.PauseEndAt;
        membership.PauseReason = request.Reason.Trim();
        membership.PauseApprovedBy = actorUserId;
        membership.PauseApprovedAt = DateTime.UtcNow;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ConcurrencyConflict,
                "The membership was changed by someone else. Reload it and try again.");
        }

        var response = ToResponse(membership);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "PauseMembership",
            "Membership",
            membership.MembershipId,
            request.Reason.Trim(),
            ipAddress,
            before,
            JsonSerializer.Serialize(response, JsonOptions),
            cancellationToken);

        return MembershipResult.Success(response);
    }

    public async Task<MembershipResult> ResumeAsync(
        Guid membershipId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var membership = await db.Memberships
            .FirstOrDefaultAsync(item => item.MembershipId == membershipId, cancellationToken);
        if (membership is null)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.MembershipNotFound,
                "The membership was not found.");
        }

        if (membership.Status != "Suspended")
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ValidationError,
                "Only a suspended membership can be resumed.");
        }

        // A suspended term that has already ended must not become Active again; the state
        // machine only allows a renewal or a new membership from there.
        if (membership.EndAt <= DateTime.UtcNow)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ValidationError,
                "The membership term already ended, so it cannot be resumed. Renew it instead.");
        }

        var before = JsonSerializer.Serialize(ToResponse(membership), JsonOptions);
        membership.Status = "Active";
        membership.PauseStartAt = null;
        membership.PauseEndAt = null;
        membership.PauseReason = null;
        membership.PauseApprovedBy = null;
        membership.PauseApprovedAt = null;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ConcurrencyConflict,
                "The membership was changed by someone else. Reload it and try again.");
        }

        var response = ToResponse(membership);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "ResumeMembership",
            "Membership",
            membership.MembershipId,
            "Membership resumed.",
            ipAddress,
            before,
            JsonSerializer.Serialize(response, JsonOptions),
            cancellationToken);

        return MembershipResult.Success(response);
    }

    public async Task<MembershipResult> CancelAsync(
        Guid membershipId,
        CancelMembershipRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var membership = await db.Memberships
            .FirstOrDefaultAsync(item => item.MembershipId == membershipId, cancellationToken);
        if (membership is null)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.MembershipNotFound,
                "The membership was not found.");
        }

        if (membership.Status is not ("Active" or "Suspended" or "Scheduled"))
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ValidationError,
                $"A membership with status {membership.Status} cannot be cancelled.");
        }

        var before = JsonSerializer.Serialize(ToResponse(membership), JsonOptions);
        membership.Status = "Cancelled";
        membership.CancelledAt = DateTime.UtcNow;
        membership.CancellationReason = request.Reason.Trim();

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ConcurrencyConflict,
                "The membership was changed by someone else. Reload it and try again.");
        }

        var response = ToResponse(membership);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "CancelMembership",
            "Membership",
            membership.MembershipId,
            request.Reason.Trim(),
            ipAddress,
            before,
            JsonSerializer.Serialize(response, JsonOptions),
            cancellationToken);

        return MembershipResult.Success(response);
    }

    public async Task<int> ExpireDueAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        var due = await db.Memberships
            .Where(item => item.Status == "Active" && item.EndAt <= now)
            .ToListAsync(cancellationToken);
        foreach (var membership in due)
        {
            membership.Status = "Expired";
        }

        if (due.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            await auditWriter.TryWriteAsync(
                null,
                "ExpireMemberships",
                "Membership",
                null,
                $"Expired {due.Count} membership(s).",
                null,
                null,
                JsonSerializer.Serialize(due.Select(item => item.MembershipId), JsonOptions),
                cancellationToken);
        }

        if (due.Count > 0)
        {
            var dueMemberIds = due.Select(item => item.MemberId).Distinct().ToList();
            var dueOwners = await db.Members
                .AsNoTracking()
                .Where(item => dueMemberIds.Contains(item.MemberId))
                .Select(item => new { item.MemberId, item.UserId })
                .ToListAsync(cancellationToken);

            foreach (var membership in due)
            {
                var ownerUserId = dueOwners
                    .FirstOrDefault(item => item.MemberId == membership.MemberId)?.UserId;

                await notifications.TryPublishAsync(
                    ownerUserId,
                    NotificationTypes.MembershipExpired,
                    "Membership expired",
                    $"Membership {membership.MembershipNumber} expired on {CentreTime.LocalDate(membership.EndAt):yyyy-MM-dd}.",
                    "Membership",
                    membership.MembershipId,
                    cancellationToken);
            }
        }

        // The same membership is only warned about once, because the notification writer
        // skips a duplicate related object.
        var warningLimit = now.AddDays(7);
        var expiring = await (from membership in db.Memberships.AsNoTracking()
                              join member in db.Members.AsNoTracking() on membership.MemberId equals member.MemberId
                              where membership.Status == "Active"
                                  && membership.EndAt > now
                                  && membership.EndAt <= warningLimit
                                  && member.UserId != null
                              select new
                              {
                                  membership.MembershipId,
                                  membership.MembershipNumber,
                                  membership.EndAt,
                                  member.UserId,
                              })
            .ToListAsync(cancellationToken);

        foreach (var membership in expiring)
        {
            await notifications.TryPublishAsync(
                membership.UserId,
                NotificationTypes.MembershipExpiring,
                "Membership expiring soon",
                $"Membership {membership.MembershipNumber} expires on {CentreTime.LocalDate(membership.EndAt):yyyy-MM-dd}.",
                "Membership",
                membership.MembershipId,
                cancellationToken);
        }

        var scheduled = await db.Memberships
            .Where(item => item.Status == "Scheduled" && item.StartAt <= now)
            .ToListAsync(cancellationToken);
        foreach (var membership in scheduled)
        {
            var hasCurrent = await db.Memberships.AnyAsync(
                item => item.MemberId == membership.MemberId
                    && item.MembershipId != membership.MembershipId
                    && (item.Status == "Active" || item.Status == "Suspended"),
                cancellationToken);
            if (hasCurrent)
            {
                continue;
            }

            membership.Status = "Active";
            await db.SaveChangesAsync(cancellationToken);
            await auditWriter.TryWriteAsync(
                null,
                "ActivateScheduledMembership",
                "Membership",
                membership.MembershipId,
                "Scheduled membership became active.",
                null,
                null,
                JsonSerializer.Serialize(ToResponse(membership), JsonOptions),
                cancellationToken);
        }

        return due.Count;
    }

    public async Task<bool> OwnsMemberAsync(
        Guid memberId,
        string? actorUserId,
        CancellationToken cancellationToken)
        => actorUserId is not null
            && await db.Members.AnyAsync(
                member => member.MemberId == memberId && member.UserId == actorUserId,
                cancellationToken);

    private static DateTime CalculateEndAt(DateTime startAt, int durationValue, string durationUnit)
        => durationUnit switch
        {
            "Month" => startAt.AddMonths(durationValue),
            "Year" => startAt.AddYears(durationValue),
            _ => startAt.AddDays(durationValue),
        };

    private static string CreateNumber(string prefix)
        => $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant();

    private static MembershipResponse ToResponse(Membership membership) => new()
    {
        MembershipId = membership.MembershipId,
        MembershipNumber = membership.MembershipNumber,
        MemberId = membership.MemberId,
        PlanId = membership.PlanId,
        PaymentId = membership.PaymentId,
        RenewedFromId = membership.RenewedFromId,
        PlanName = membership.PlanNameAtPurchase,
        PriceAtPurchase = membership.PriceAtPurchase,
        Benefits = PlanService.ParseBenefits(membership.BenefitsAtPurchaseJson),
        StartAt = membership.StartAt,
        EndAt = membership.EndAt,
        Status = membership.Status,
        PauseStartAt = membership.PauseStartAt,
        PauseEndAt = membership.PauseEndAt,
        CancelledAt = membership.CancelledAt,
        CancellationReason = membership.CancellationReason,
        CreatedAt = membership.CreatedAt,
    };
}
