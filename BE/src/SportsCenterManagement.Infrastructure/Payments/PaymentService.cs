using Microsoft.Extensions.Options;
using SportsCenterManagement.Infrastructure.Payments.SePay;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Payments;

/// <summary>
/// PAY-001, PAY-002, PAY-005 and PAY-006. The payment is always created for the order total
/// computed by the backend, cash confirmation stamps the receiver and the moment, and the
/// successful payment is the only event that activates the related membership.
/// </summary>
public sealed class PaymentService(
    SportsCenterDbContext db,
    AuditWriter auditWriter,
    IdempotencyStore idempotency,
    NotificationPublisher notifications,
    IOptions<SePayOptions>? sePayOptions = null) : IPaymentService
{
    private const string PaymentsPath = "/api/v1/payments";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] KnownStatuses = ["Pending", "Succeeded", "Failed", "Expired", "Cancelled"];

    public async Task<PaymentResult> CreateAsync(
        CreatePaymentRequest request,
        string? actorUserId,
        bool isStaff,
        string? ipAddress,
        string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        await using var mutation = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var payload = JsonSerializer.Serialize(request, JsonOptions);
        var claim = await idempotency.ClaimAsync(
            actorUserId,
            PaymentsPath,
            idempotencyKey,
            IdempotencyStore.Hash(payload),
            cancellationToken);

        switch (claim.Outcome)
        {
            case IdempotencyOutcome.Replay:
                var replay = PaymentResult.Replay(claim.ResultJson!);
                if (replay.Payment is { Method: "BankTransfer" } cached)
                {
                    var fresh = await GetAsync(cached.PaymentId, actorUserId, isStaff, cancellationToken);
                    return fresh.Succeeded ? PaymentResult.Replay(JsonSerializer.Serialize(fresh.Payment, JsonOptions)) : fresh;
                }
                return replay;
            case IdempotencyOutcome.Conflict:
                return PaymentResult.Failure(
                    PaymentErrorCodes.IdempotencyKeyReused,
                    "The Idempotency-Key was already used with a different request.");
            case IdempotencyOutcome.InProgress:
                return PaymentResult.Failure(
                    PaymentErrorCodes.IdempotencyInProgress,
                    "A request with this Idempotency-Key is still being processed.");
        }

        if (request.OrderId == Guid.Empty)
        {
            return await FailAsync(claim, PaymentErrorCodes.ValidationError, "OrderId is required.", cancellationToken);
        }

        var order = await db.Orders.FirstOrDefaultAsync(item => item.OrderId == request.OrderId, cancellationToken);
        if (order is null)
        {
            return await FailAsync(claim, PaymentErrorCodes.OrderNotFound, "The order was not found.", cancellationToken);
        }

        var member = await db.Members.FirstOrDefaultAsync(item => item.MemberId == order.MemberId, cancellationToken);
        if (member is null)
        {
            return await FailAsync(claim, PaymentErrorCodes.MemberNotFound, "The member was not found.", cancellationToken);
        }

        if (!isStaff && (actorUserId is null || member.UserId != actorUserId))
        {
            return await FailAsync(claim, PaymentErrorCodes.Forbidden, "You can only pay for your own order.", cancellationToken);
        }

        if (member.Status != "Active")
        {
            return await FailAsync(
                claim,
                PaymentErrorCodes.MemberInactive,
                $"A member with status {member.Status} cannot pay.",
                cancellationToken);
        }

        if (order.Status == "Paid")
        {
            return await FailAsync(claim, PaymentErrorCodes.OrderAlreadyPaid, "The order is already paid.", cancellationToken);
        }

        if (order.Status == "Cancelled")
        {
            return await FailAsync(claim, PaymentErrorCodes.OrderCancelled, "A cancelled order cannot be paid.", cancellationToken);
        }

        var method = string.IsNullOrWhiteSpace(request.Method) ? "Cash"
            : string.Equals(request.Method.Trim(), "Cash", StringComparison.OrdinalIgnoreCase) ? "Cash"
            : string.Equals(request.Method.Trim(), "BankTransfer", StringComparison.OrdinalIgnoreCase) ? "BankTransfer" : "";
        if (method.Length == 0 || method == "Cash" && request.Provider is not null
            || method == "BankTransfer" && request.Provider is not null && !string.Equals(request.Provider, "SePay", StringComparison.OrdinalIgnoreCase))
            return await FailAsync(claim, PaymentErrorCodes.PaymentMethodUnsupported, "Use Cash or BankTransfer with provider SePay.", cancellationToken);
        var config = sePayOptions?.Value ?? new SePayOptions();
        if (method == "BankTransfer" && !config.Enabled)
            return await FailAsync(claim, PaymentErrorCodes.ProviderUnavailable, "SePay is not enabled for this centre.", cancellationToken);
        if (method == "BankTransfer" && order.OrderType != "Membership")
            return await FailAsync(claim, PaymentErrorCodes.OrderTypeUnsupported, "SePay supports new membership orders only.", cancellationToken);

        var total = order.Subtotal - order.DiscountAmount + order.TaxAmount;
        if (total < 0)
        {
            return await FailAsync(claim, PaymentErrorCodes.PaymentAmountInvalid, "The order total must be greater than zero.", cancellationToken);
        }

        if (method == "BankTransfer" && (total <= 0 || decimal.Truncate(total) != total))
            return await FailAsync(claim, PaymentErrorCodes.PaymentAmountInvalid, "Bank transfers require a positive whole VND amount.", cancellationToken);

        var succeeded = await db.Payments
            .AsNoTracking()
            .AnyAsync(item => item.OrderId == order.OrderId && item.Status == "Succeeded", cancellationToken);
        if (succeeded)
        {
            return await FailAsync(claim, PaymentErrorCodes.OrderAlreadyPaid, "The order is already paid.", cancellationToken);
        }

        // A retried request for the same order reuses its open cash payment instead of
        // creating a second one with a new reference.
        var pending = await db.Payments
            .FirstOrDefaultAsync(item => item.OrderId == order.OrderId && item.Status == "Pending", cancellationToken);
        if (pending is { Method: "BankTransfer", ExpiresAt: { } deadline } && deadline <= DateTime.UtcNow)
        {
            pending.Status = "Expired";
            await db.SaveChangesAsync(cancellationToken);
            pending = null;
        }
        if (pending is not null && (pending.Method != method || method == "BankTransfer" && pending.IsTest != config.TestMode))
            return await FailAsync(claim, PaymentErrorCodes.PendingMethodConflict, "An open payment already exists with a different method or environment.", cancellationToken);
        if (pending is not null)
        {
            var existing = await ToResponseAsync(pending, cancellationToken);
            await idempotency.CompleteAsync(claim, 200, JsonSerializer.Serialize(existing, JsonOptions), cancellationToken);
            return PaymentResult.Success(existing);
        }

        var now = DateTime.UtcNow;
        var payment = new Payment
        {
            PaymentId = Guid.NewGuid(),
            PaymentNumber = NewNumber("PAY"),
            OrderId = order.OrderId,
            MemberId = order.MemberId,
            Amount = total,
            Currency = "VND",
            Method = method,
            Status = "Pending",
            CreatedAt = now,
        };

        if (method == "BankTransfer")
        {
            var plan = await db.Plans.AsNoTracking().FirstOrDefaultAsync(x => x.PlanId == order.PlanId, cancellationToken);
            if (plan is null) return await FailAsync(claim, PaymentErrorCodes.PlanNotFound, "The order plan was not found.", cancellationToken);
            payment.Provider = "SePay";
            payment.TransferReference = config.TransferPrefix + RandomNumberGenerator.GetHexString(32).ToUpperInvariant();
            payment.ExpiresAt = now.AddMinutes(config.PaymentLifetimeMinutes);
            payment.BankCode = config.BankCode;
            payment.BankAccountNumber = config.BankAccountNumber;
            payment.BankSubAccount = string.IsNullOrWhiteSpace(config.BankSubAccount) ? null : config.BankSubAccount;
            payment.AccountHolder = config.AccountHolder;
            payment.IsTest = config.TestMode;
            payment.FulfillmentSnapshotJson = JsonSerializer.Serialize(new MembershipFulfillmentSnapshot(plan.PlanId, plan.Name, plan.DurationValue, plan.DurationUnit, plan.BenefitsJson, total, request.RenewedFromMembershipId, request.IsUpgrade));
        }

        db.Payments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);

        var response = await ToResponseAsync(payment, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "CreatePayment",
            "Payment",
            payment.PaymentId,
            "Pending payment created for an order.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response, JsonOptions),
            cancellationToken);

        await idempotency.CompleteAsync(claim, 201, JsonSerializer.Serialize(response, JsonOptions), cancellationToken);
        return PaymentResult.Success(response);
    }

    public async Task<PaymentResult> ConfirmCashAsync(
        Guid paymentId,
        CashConfirmationRequest request,
        string? actorUserId,
        bool isStaff,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var mutationLock = await SportsCenterManagement.Infrastructure.Scheduling.SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        if (!isStaff)
        {
            return PaymentResult.Failure(PaymentErrorCodes.Forbidden, "Only a receptionist or manager can receive a cash payment.");
        }

        var payment = await db.Payments.FirstOrDefaultAsync(item => item.PaymentId == paymentId, cancellationToken);
        if (payment is null)
        {
            return PaymentResult.Failure(PaymentErrorCodes.PaymentNotFound, "The payment was not found.");
        }

        var order = await db.Orders.FirstOrDefaultAsync(item => item.OrderId == payment.OrderId, cancellationToken);
        if (order is null)
        {
            return PaymentResult.Failure(PaymentErrorCodes.OrderNotFound, "The order was not found.");
        }

        if (payment.Method != "Cash")
            return PaymentResult.Failure(PaymentErrorCodes.PaymentMethodUnsupported, "Cash Confirmation cannot settle an online payment.");

        var resolution = await CashReceiver.ResolveAsync(db, request.ReceivedByEmployeeId, actorUserId, cancellationToken);
        if (resolution.Forbidden)
            return PaymentResult.Failure(PaymentErrorCodes.Forbidden, "Cash can only be recorded by the signed-in employee, without specifying another receiver.");
        if (resolution.Employee is not { } receiver)
            return PaymentResult.Failure(PaymentErrorCodes.ReceiverRequired, "The signed-in account must have an active employee profile to receive cash.");

        // Repeating the confirmation returns the original result; the money is never taken twice.
        if (payment.Status == "Succeeded")
        {
            return PaymentResult.Success(await ToResponseAsync(payment, cancellationToken));
        }

        if (payment.Status != "Pending")
        {
            return PaymentResult.Failure(
                PaymentErrorCodes.PaymentInvalidStatus,
                $"A payment with status {payment.Status} cannot be confirmed.");
        }

        if (order.Status == "Paid")
        {
            return PaymentResult.Failure(PaymentErrorCodes.OrderAlreadyPaid, "The order is already paid.");
        }

        if (order.Status == "Cancelled")
        {
            return PaymentResult.Failure(PaymentErrorCodes.OrderCancelled, "A cancelled order cannot be paid.");
        }

        var member = await db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.MemberId == order.MemberId, cancellationToken);
        if (member is null)
        {
            return PaymentResult.Failure(PaymentErrorCodes.MemberNotFound, "The member was not found.");
        }

        if (member.Status != "Active")
        {
            return PaymentResult.Failure(
                PaymentErrorCodes.MemberInactive,
                $"A member with status {member.Status} cannot activate a membership by payment.");
        }

        if (payment.Amount < 0)
        {
            return PaymentResult.Failure(PaymentErrorCodes.PaymentAmountInvalid, "A payment amount must be greater than zero.");
        }

        if (request.Amount is { } received && received != payment.Amount)
        {
            return PaymentResult.Failure(
                PaymentErrorCodes.PaymentAmountMismatch,
                $"The received amount must equal the payment amount of {payment.Amount} VND.");
        }

        var fulfillment = await MembershipPaymentFulfillment.StageAsync(db, order, payment, DateTime.UtcNow, actorUserId, cancellationToken);
        if (fulfillment.ErrorCode is not null)
            return PaymentResult.Failure(fulfillment.ErrorCode, fulfillment.Detail!);
        var membership = fulfillment.Membership;

        var before = JsonSerializer.Serialize(await ToResponseAsync(payment, cancellationToken), JsonOptions);
        var paidAt = DateTime.UtcNow;

        payment.Status = "Succeeded";
        payment.PaidAt = paidAt;
        payment.ReceivedBy = receiver.EmployeeId;
        payment.ReceiptCode = NewNumber("RC");
        payment.ReceiptTime = paidAt;
        order.Status = "Paid";
        order.UpdatedAt = paidAt;

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        if (membership is not null)
        {
            db.Memberships.Add(membership);
        }
        // The financial change and mandatory audit are one atomic write/transaction.
        db.ChangeHistory.Add(new ChangeRecord
        {
            ChangeId = Guid.NewGuid(), UserId = actorUserId, Action = "ConfirmCashPayment",
            RecordType = "Payment", RecordId = payment.PaymentId, IpAddress = ipAddress,
            Reason = "Cash payment confirmed with receipt and membership activation where applicable.",
            BeforeJson = before,
            AfterJson = JsonSerializer.Serialize(new { payment.PaymentId, payment.Status, payment.Amount, payment.ReceiptCode,
                OrderStatus = order.Status, MembershipId = membership?.MembershipId }, JsonOptions),
            CreatedAt = paidAt,
        });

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
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            // Another request confirmed the same payment first; answer with that result.
            var current = await db.Payments
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.PaymentId == payment.PaymentId, cancellationToken);
            if (current?.Status == "Succeeded")
            {
                return PaymentResult.Success(await ToResponseAsync(current, cancellationToken));
            }

            return PaymentResult.Failure(
                PaymentErrorCodes.ConcurrencyConflict,
                "The payment was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(payment, cancellationToken);

        var memberUserId = await db.Members
            .AsNoTracking()
            .Where(item => item.MemberId == order.MemberId)
            .Select(item => item.UserId)
            .FirstOrDefaultAsync(cancellationToken);

        await notifications.TryPublishAsync(
            memberUserId,
            NotificationTypes.PaymentSucceeded,
            "Payment received",
            $"Payment {payment.PaymentNumber} of {payment.Amount:N0} VND was received.",
            "Payment",
            payment.PaymentId,
            cancellationToken);

        // NOTI-011 also goes to the related staff member, here the employee who took the
        // cash. The dedupe key includes the recipient, so this is a second row, not a copy.
        if (!string.IsNullOrWhiteSpace(receiver.UserId) && receiver.UserId != memberUserId)
        {
            await notifications.TryPublishAsync(
                receiver.UserId,
                NotificationTypes.PaymentSucceeded,
                "Cash payment recorded",
                $"You recorded payment {payment.PaymentNumber} of {payment.Amount:N0} VND.",
                "Payment",
                payment.PaymentId,
                cancellationToken);
        }

        if (membership is not null)
        {
            await notifications.TryPublishAsync(
                memberUserId,
                NotificationTypes.MembershipActivated,
                "Membership activated",
                $"Membership {membership.MembershipNumber} is active until {CentreTime.LocalDate(membership.EndAt):yyyy-MM-dd}.",
                "Membership",
                membership.MembershipId,
                cancellationToken);
        }

        return PaymentResult.Success(response);
    }

    public async Task<PaymentResult> GetAsync(
        Guid paymentId,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default)
    {
        var payment = await db.Payments
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.PaymentId == paymentId, cancellationToken);
        if (payment is null)
        {
            return PaymentResult.Failure(PaymentErrorCodes.PaymentNotFound, "The payment was not found.");
        }

        var member = await db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.MemberId == payment.MemberId, cancellationToken);
        if (!isStaff && (actorUserId is null || member?.UserId != actorUserId))
        {
            return PaymentResult.Failure(PaymentErrorCodes.Forbidden, "You can only read your own payments.");
        }

        if (payment.Method == "BankTransfer" && payment.Status == "Pending" && payment.ExpiresAt <= DateTime.UtcNow)
        {
            await new SePayPaymentExpiry(db).ExpirePaymentAsync(paymentId, DateTime.UtcNow, cancellationToken);
            payment = await db.Payments.AsNoTracking().SingleAsync(x => x.PaymentId == paymentId, cancellationToken);
        }
        return PaymentResult.Success(await ToResponseAsync(payment, cancellationToken));
    }

    public async Task<PaymentPageResponse> ListAsync(
        PaymentQuery query,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        if (!isStaff && actorUserId is null)
        {
            return new PaymentPageResponse { Page = page, PageSize = pageSize };
        }

        var rows =
            from payment in db.Payments.AsNoTracking()
            join order in db.Orders.AsNoTracking() on payment.OrderId equals order.OrderId
            join member in db.Members.AsNoTracking() on payment.MemberId equals member.MemberId
            join employee in db.Employees.AsNoTracking() on payment.ReceivedBy equals employee.EmployeeId into receivers
            from receiver in receivers.DefaultIfEmpty()
            select new PaymentRow
            {
                Payment = payment,
                OrderNumber = order.OrderNumber,
                MemberName = member.FullName,
                MemberUserId = member.UserId,
                ReceiverName = receiver == null ? null : receiver.FullName,
            };

        if (!isStaff)
        {
            rows = rows.Where(row => row.MemberUserId == actorUserId);
        }

        if (query.CreatedFrom is { } createdFrom)
        {
            rows = rows.Where(row => row.Payment.CreatedAt >= createdFrom);
        }

        if (query.CreatedTo is { } createdTo)
        {
            rows = rows.Where(row => row.Payment.CreatedAt <= createdTo);
        }

        if (query.PaidFrom is { } paidFrom)
        {
            rows = rows.Where(row => row.Payment.PaidAt != null && row.Payment.PaidAt >= paidFrom);
        }

        if (query.PaidTo is { } paidTo)
        {
            rows = rows.Where(row => row.Payment.PaidAt != null && row.Payment.PaidAt <= paidTo);
        }

        if (!string.IsNullOrWhiteSpace(query.Method))
        {
            var method = query.Method.Trim();
            rows = rows.Where(row => row.Payment.Method == method);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = KnownStatuses.FirstOrDefault(item =>
                string.Equals(item, query.Status.Trim(), StringComparison.OrdinalIgnoreCase));
            if (status is null)
            {
                return new PaymentPageResponse { Page = page, PageSize = pageSize };
            }

            rows = rows.Where(row => row.Payment.Status == status);
        }

        if (query.ReceivedByEmployeeId is { } receiverId)
        {
            rows = rows.Where(row => row.Payment.ReceivedBy == receiverId);
        }

        if (query.MemberId is { } memberId)
        {
            rows = rows.Where(row => row.Payment.MemberId == memberId);
        }

        if (query.OrderId is { } orderId)
        {
            rows = rows.Where(row => row.Payment.OrderId == orderId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            rows = rows.Where(row =>
                row.Payment.PaymentNumber.Contains(search)
                || (row.Payment.ReceiptCode != null && row.Payment.ReceiptCode.Contains(search))
                || row.OrderNumber.Contains(search)
                || row.MemberName.Contains(search));
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var succeededCount = await rows.CountAsync(row => row.Payment.Status == "Succeeded", cancellationToken);
        var pendingCount = await rows.CountAsync(row => row.Payment.Status == "Pending", cancellationToken);
        var failedCount = await rows.CountAsync(row => row.Payment.Status == "Failed", cancellationToken);

        // Only Succeeded money is revenue; Pending and Failed rows stay visible for reconciliation.
        var collected = await rows
            .Where(row => row.Payment.Status == "Succeeded")
            .SumAsync(row => (decimal?)row.Payment.Amount, cancellationToken) ?? 0m;

        var ascending = string.Equals(query.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var sortBy = query.SortBy?.Trim().ToLowerInvariant();
        rows = sortBy switch
        {
            "paidat" => ascending
                ? rows.OrderBy(row => row.Payment.PaidAt)
                : rows.OrderByDescending(row => row.Payment.PaidAt),
            "amount" => ascending
                ? rows.OrderBy(row => row.Payment.Amount)
                : rows.OrderByDescending(row => row.Payment.Amount),
            _ => ascending
                ? rows.OrderBy(row => row.Payment.CreatedAt)
                : rows.OrderByDescending(row => row.Payment.CreatedAt),
        };

        var items = await rows
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PaymentPageResponse
        {
            Items = items.Select(row => ToResponse(row.Payment, row.OrderNumber, row.MemberName, row.ReceiverName)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
            TotalCollectedAmount = collected,
            SucceededCount = succeededCount,
            PendingCount = pendingCount,
            FailedCount = failedCount,
        };
    }

    public async Task<ReceiptResult> GetReceiptAsync(
        Guid paymentId,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default)
    {
        var payment = await db.Payments
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.PaymentId == paymentId, cancellationToken);
        if (payment is null)
        {
            return ReceiptResult.Failure(PaymentErrorCodes.PaymentNotFound, "The payment was not found.");
        }

        var member = await db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.MemberId == payment.MemberId, cancellationToken);
        if (!isStaff && (actorUserId is null || member?.UserId != actorUserId))
        {
            return ReceiptResult.Failure(PaymentErrorCodes.Forbidden, "You can only read your own receipts.");
        }

        if (payment.Status != "Succeeded" || payment.ReceiptCode is null || payment.ReceiptTime is null)
        {
            return ReceiptResult.Failure(
                PaymentErrorCodes.ReceiptNotAvailable,
                "A receipt exists only for a successful payment.");
        }

        var orderNumber = await db.Orders
            .AsNoTracking()
            .Where(item => item.OrderId == payment.OrderId)
            .Select(item => item.OrderNumber)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        string? receiverName = null;
        if (payment.ReceivedBy is { } receiverId)
        {
            receiverName = await db.Employees
                .AsNoTracking()
                .Where(item => item.EmployeeId == receiverId)
                .Select(item => item.FullName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return ReceiptResult.Success(new ReceiptResponse
        {
            ReceiptCode = payment.ReceiptCode,
            IssuedAt = payment.ReceiptTime.Value,
            PaymentId = payment.PaymentId,
            PaymentNumber = payment.PaymentNumber,
            OrderId = payment.OrderId,
            OrderNumber = orderNumber,
            MemberId = payment.MemberId,
            MemberName = member?.FullName ?? string.Empty,
            Amount = payment.Amount,
            Currency = payment.Currency,
            Provider = payment.Provider,
            ProviderTransactionId = payment.ProviderTransactionId,
            IsTest = payment.IsTest,
            ExpiresAt = payment.ExpiresAt,
            PaymentInstructions = payment.Method == "BankTransfer" && payment.Status == "Pending" && payment.ExpiresAt > DateTime.UtcNow ? SePayPaymentInstructions.Create(payment) : null,
            Method = payment.Method,
            PaidAt = payment.PaidAt,
            ReceivedByEmployeeId = payment.ReceivedBy,
            ReceivedByName = receiverName,
        });
    }

    private async Task<PaymentResponse> ToResponseAsync(Payment payment, CancellationToken cancellationToken)
    {
        var orderNumber = await db.Orders
            .AsNoTracking()
            .Where(item => item.OrderId == payment.OrderId)
            .Select(item => item.OrderNumber)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        var memberName = await db.Members
            .AsNoTracking()
            .Where(item => item.MemberId == payment.MemberId)
            .Select(item => item.FullName)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        string? receiverName = null;
        if (payment.ReceivedBy is { } receiverId)
        {
            receiverName = await db.Employees
                .AsNoTracking()
                .Where(item => item.EmployeeId == receiverId)
                .Select(item => item.FullName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return ToResponse(payment, orderNumber, memberName, receiverName);
    }

    private static PaymentResponse ToResponse(
        Payment payment,
        string orderNumber,
        string memberName,
        string? receiverName) => new()
    {
        PaymentId = payment.PaymentId,
        PaymentNumber = payment.PaymentNumber,
        OrderId = payment.OrderId,
        OrderNumber = orderNumber,
        MemberId = payment.MemberId,
        MemberName = memberName,
        Amount = payment.Amount,
        Currency = payment.Currency,
        Provider = payment.Provider,
        ProviderTransactionId = payment.ProviderTransactionId,
        IsTest = payment.IsTest,
        ExpiresAt = payment.ExpiresAt,
        PaymentInstructions = payment.Method == "BankTransfer" && payment.Status == "Pending" && payment.ExpiresAt > DateTime.UtcNow ? SePayPaymentInstructions.Create(payment) : null,
        Method = payment.Method,
        Status = payment.Status,
        PaidAt = payment.PaidAt,
        ReceivedByEmployeeId = payment.ReceivedBy,
        ReceivedByName = receiverName,
        ReceiptCode = payment.ReceiptCode,
        ReceiptTime = payment.ReceiptTime,
        CreatedAt = payment.CreatedAt,
    };

    private async Task<PaymentResult> FailAsync(
        IdempotencyClaim claim,
        string errorCode,
        string detail,
        CancellationToken cancellationToken)
    {
        await idempotency.ReleaseAsync(claim, cancellationToken);
        return PaymentResult.Failure(errorCode, detail);
    }

    private static string NewNumber(string prefix)
        => $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant();

    private sealed class PaymentRow
    {
        public Payment Payment { get; init; } = null!;
        public string OrderNumber { get; init; } = string.Empty;
        public string MemberName { get; init; } = string.Empty;
        public string? MemberUserId { get; init; }
        public string? ReceiverName { get; init; }
    }
}
