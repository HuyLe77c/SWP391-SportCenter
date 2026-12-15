using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Payments;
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
        await using var mutationLock = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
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

        var resolution = await CashReceiver.ResolveAsync(db, request.ReceivedByEmployeeId, actorUserId, cancellationToken);
        if (resolution.Forbidden)
            return MembershipResult.Failure(MembershipErrorCodes.Forbidden, "Cash can only be recorded by the signed-in employee, without specifying another receiver.");
        if (resolution.Employee is not { } receiver)
            return MembershipResult.Failure(MembershipErrorCodes.ReceiverRequired, "The signed-in account must have an active employee profile to receive cash.");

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

        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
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

    public async Task<MembershipListResponse> ListAsync(
        MembershipQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        var memberships = db.Memberships.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = NormalizeMembershipStatus(query.Status);
            memberships = memberships.Where(item => item.Status == status);
        }

        if (query.MemberId is { } memberId)
        {
            memberships = memberships.Where(item => item.MemberId == memberId);
        }

        if (query.PlanId is { } planId)
        {
            memberships = memberships.Where(item => item.PlanId == planId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var matchingMemberIds = db.Members
                .AsNoTracking()
                .Where(member => member.FullName.Contains(term)
                    || member.MemberNumber.Contains(term)
                    || member.PhoneNumber.Contains(term))
                .Select(member => member.MemberId);

            memberships = memberships.Where(item =>
                item.MembershipNumber.Contains(term)
                || matchingMemberIds.Contains(item.MemberId));
        }

        var totalCount = await memberships.CountAsync(cancellationToken);
        var items = await memberships
            .OrderByDescending(item => item.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new MembershipListResponse
        {
            Items = items.Select(ToResponse).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
        };
    }

    public async Task<MembershipListResult> ListMineAsync(
        MembershipQuery query,
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId is null)
        {
            return MembershipListResult.Failure(
                MembershipErrorCodes.Forbidden,
                "The current account is not available.");
        }

        var memberId = await db.Members
            .AsNoTracking()
            .Where(item => item.UserId == actorUserId)
            .Select(item => (Guid?)item.MemberId)
            .FirstOrDefaultAsync(cancellationToken);

        if (memberId is null)
        {
            return MembershipListResult.Failure(
                MembershipErrorCodes.MemberNotFound,
                "The member profile was not found.");
        }

        var list = await ListAsync(
            new MembershipQuery
            {
                Page = query.Page,
                PageSize = query.PageSize,
                Status = query.Status,
                MemberId = memberId,
                PlanId = query.PlanId,
                Search = query.Search,
            },
            cancellationToken);

        return MembershipListResult.Success(list);
    }

    private static string NormalizeMembershipStatus(string status)
    {
        var trimmed = status.Trim();
        return char.ToUpperInvariant(trimmed[0]) + trimmed[1..].ToLowerInvariant();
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

        if (!benefit.IsUnlimited && (benefit.Value.HasValue || benefit.WeeklyLimit is null))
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

    public async Task<MembershipResult> RenewAsync(
        Guid membershipId,
        RenewMembershipRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var mutationLock = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var current = await db.Memberships
            .FirstOrDefaultAsync(item => item.MembershipId == membershipId, cancellationToken);
        if (current is null)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.MembershipNotFound,
                "The membership was not found.");
        }

        if (await db.Memberships.AnyAsync(item => item.RenewedFromId == membershipId
            && (item.Status == "Scheduled" || item.Status == "Active" || item.Status == "Suspended"), cancellationToken))
            return MembershipResult.Failure(MembershipErrorCodes.MembershipAlreadyActive,
                "This membership already has a current or scheduled renewal. Renew the latest membership instead.");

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

        var resolution = await CashReceiver.ResolveAsync(db, request.ReceivedByEmployeeId, actorUserId, cancellationToken);
        if (resolution.Forbidden)
            return MembershipResult.Failure(MembershipErrorCodes.Forbidden, "Cash can only be recorded by the signed-in employee, without specifying another receiver.");
        if (resolution.Employee is not { } receiver)
            return MembershipResult.Failure(MembershipErrorCodes.ReceiverRequired, "The signed-in account must have an active employee profile to receive cash.");

        var upgrade = request.UpgradePrice.HasValue;
        if (upgrade != MembershipUpgrade.RequiresConfirmation(current, plan) ||
            (upgrade && (request.UpgradePrice != plan.Price || request.ReceivedAmount != plan.Price)))
            return MembershipResult.Failure("UPGRADE_CONFIRMATION_REQUIRED", "Confirm the upgrade at the full current price.");

        var previous = JsonSerializer.Serialize(ToResponse(current), JsonOptions);
        var startAt = !upgrade && (current.Status is "Active" or "Suspended") ? current.EndAt : now;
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

        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        if (upgrade)
        {
            var reason = await MembershipUpgrade.PrepareAsync(db, current, plan.PlanId,
                plan.BenefitsJson, now, endAt, cancellationToken, membership);
            if (reason is not null)
                return MembershipResult.Failure("UPGRADE_UNAVAILABLE", reason);
        }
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
            upgrade ? "UpgradeMembership" : "RenewMembership",
            "Membership",
            membership.MembershipId,
            $"Membership {(upgrade ? "upgraded" : "renewed")} from {current.MembershipNumber}.",
            ipAddress,
            previous,
            JsonSerializer.Serialize(response, JsonOptions),
            cancellationToken);

        // A renewal records the cash payment immediately, so NOTI-011 and, when the term
        // starts right away, NOTI-002 are due; the background worker sends NOTI-002 later
        // for a renewal that only starts when the current term ends.
        await notifications.TryPublishAsync(
            member.UserId,
            NotificationTypes.PaymentSucceeded,
            "Payment received",
            $"Payment {payment.PaymentNumber} of {payment.Amount:N0} VND was received.",
            "Payment",
            payment.PaymentId,
            cancellationToken);

        if (!string.IsNullOrWhiteSpace(receiver.UserId) && receiver.UserId != member.UserId)
        {
            await notifications.TryPublishAsync(
                receiver.UserId,
                NotificationTypes.PaymentSucceeded,
                "Cash payment recorded",
                $"You recorded payment {payment.PaymentNumber} of {payment.Amount:N0} VND for membership {membership.MembershipNumber}.",
                "Payment",
                payment.PaymentId,
                cancellationToken);
        }

        if (membership.Status == "Active")
        {
            await notifications.TryPublishAsync(
                member.UserId,
                NotificationTypes.MembershipActivated,
                "Membership activated",
                $"Membership {membership.MembershipNumber} is active until {CentreTime.LocalDate(membership.EndAt):yyyy-MM-dd}.",
                "Membership",
                membership.MembershipId,
                cancellationToken);
        }

        return MembershipResult.Success(response);
    }

    public async Task<MembershipResult> PauseAsync(
        Guid membershipId,
        PauseMembershipRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var mutationLock = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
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

        var pausePolicy = await MembershipPausePolicy.ReadAsync(db, cancellationToken);
        if (pausePolicy.MaxPauseDays == 0 || request.PauseEndAt - request.PauseStartAt > TimeSpan.FromDays(pausePolicy.MaxPauseDays))
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ValidationError,
                $"A pause cannot be longer than {pausePolicy.MaxPauseDays} days.");
        }

        var priorPauses = await db.ChangeHistory.CountAsync(
            row => row.RecordType == "Membership" && row.RecordId == membershipId && row.Action == "PauseMembership",
            cancellationToken);
        if (priorPauses >= pausePolicy.MaxPausesPerMembership)
        {
            return MembershipResult.Failure(
                MembershipErrorCodes.ValidationError,
                "The membership has reached its configured pause limit.");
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
        var response = ToResponse(membership);
        db.ChangeHistory.Add(new ChangeRecord
        {
            UserId = actorUserId, Action = "PauseMembership", RecordType = "Membership", RecordId = membershipId,
            Reason = request.Reason.Trim(), IpAddress = ipAddress, BeforeJson = before,
            AfterJson = JsonSerializer.Serialize(response, JsonOptions), CreatedAt = DateTime.UtcNow,
        });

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

        return MembershipResult.Success(response);
    }

    public async Task<MembershipResult> ResumeAsync(
        Guid membershipId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var mutationLock = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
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
        var response = ToResponse(membership);
        db.ChangeHistory.Add(new ChangeRecord
        {
            UserId = actorUserId, Action = "ResumeMembership", RecordType = "Membership", RecordId = membershipId,
            Reason = "Membership resumed.", IpAddress = ipAddress, BeforeJson = before,
            AfterJson = JsonSerializer.Serialize(response, JsonOptions), CreatedAt = DateTime.UtcNow,
        });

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

        return MembershipResult.Success(response);
    }

    public async Task<MembershipResult> CancelAsync(
        Guid membershipId,
        CancelMembershipRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var mutationLock = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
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
        await using var mutationLock = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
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
        var scheduledMemberIds = scheduled.Select(item => item.MemberId).Distinct().ToList();
        var scheduledOwnerById = scheduledMemberIds.Count == 0
            ? new Dictionary<Guid, string?>()
            : (await db.Members
                    .AsNoTracking()
                    .Where(item => scheduledMemberIds.Contains(item.MemberId))
                    .Select(item => new { item.MemberId, item.UserId })
                    .ToListAsync(cancellationToken))
                .ToDictionary(item => item.MemberId, item => item.UserId);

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

            // NOTI-002 in Chapter 16.1: the member is told when a scheduled renewal
            // actually starts; the membership row is the dedupe key, so a repeated run
            // never sends it twice.
            await notifications.TryPublishAsync(
                scheduledOwnerById.GetValueOrDefault(membership.MemberId),
                NotificationTypes.MembershipActivated,
                "Membership activated",
                $"Membership {membership.MembershipNumber} is active until {CentreTime.LocalDate(membership.EndAt):yyyy-MM-dd}.",
                "Membership",
                membership.MembershipId,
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

    internal static DateTime CalculateEndAt(DateTime startAt, int durationValue, string durationUnit)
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
