using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Payments.SePay;

public sealed class SePayPaymentService(SportsCenterDbContext db, IOptions<SePayOptions> options, NotificationPublisher notifications, PaymentStatusNotifier? statusNotifier = null) : ISePayPaymentService
{
    private static readonly TimeZoneInfo BankTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
    // SePay transactionDate has one-second precision and may precede checkout creation
    // by a small amount due to clock/processing skew between the bank and our API.
    private static readonly TimeSpan CheckoutClockSkew = TimeSpan.FromMinutes(2);

    public async Task<SePayWebhookResult> ProcessAsync(SePayWebhookRequest request, string payloadDigest, CancellationToken cancellationToken)
    {
        var config = options.Value;
        if (!config.Enabled) return new(false);
        if (!IsValid(request) || payloadDigest.Length != 64) throw new ArgumentException("Invalid SePay payload.", nameof(request));
        await using var mutation = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        var existing = await db.SePayPaymentEvents.SingleOrDefaultAsync(x => x.IsTest == config.TestMode && x.ProviderTransactionId == request.Id, cancellationToken);
        if (existing is not null)
        {
            if (!string.Equals(existing.PayloadDigest, payloadDigest, StringComparison.Ordinal))
            {
                existing.PayloadConflictCount++;
                existing.LastConflictAt = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            if (existing.Disposition == "Applied" && existing.PaymentId is { } prior)
            {
                statusNotifier?.Publish(prior);
                await NotifyAsync(prior, cancellationToken);
            }
            return new(true, existing.Disposition);
        }
        var local = DateTime.ParseExact(request.TransactionDate, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None);
        var bankAt = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), BankTimeZone);
        var now = DateTime.UtcNow;
        var journal = new SePayPaymentEvent
        {
            ProviderTransactionId = request.Id, IsTest = config.TestMode, Gateway = request.Gateway,
            AccountNumber = request.AccountNumber, SubAccount = request.SubAccount, TransactionAt = bankAt,
            ReceivedAt = now, Amount = request.TransferAmount, Direction = request.TransferType,
            ReferenceCode = request.ReferenceCode, PayloadDigest = payloadDigest,
        };
        var reference = ExtractReference(request);
        journal.TransferReference = reference;
        // Stored references are upper-case; the matcher normalises the webhook text.
        var payment = reference is null ? null : await db.Payments.FirstOrDefaultAsync(x => x.TransferReference == reference && x.IsTest == config.TestMode && x.Provider == "SePay", cancellationToken);
        journal.PaymentId = payment?.PaymentId;
        db.SePayPaymentEvents.Add(journal);
        var disposition = "Unmatched";
        var reason = "No unique payment reference was matched.";
        Membership? membership = null;
        Order? order = null;
        if (request.TransferType != "in") { disposition = "IgnoredOutgoing"; reason = "Outgoing transaction is not a payment."; }
        else if (payment is not null)
        {
            order = await db.Orders.SingleOrDefaultAsync(x => x.OrderId == payment.OrderId, cancellationToken);
            var member = await db.Members.AsNoTracking().SingleOrDefaultAsync(x => x.MemberId == payment.MemberId, cancellationToken);
            var createdSecond = new DateTime(payment.CreatedAt.Ticks - payment.CreatedAt.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
            if (payment.Method != "BankTransfer" || order is null || order.OrderType != "Membership")
                (disposition, reason) = ("OrderUnavailable", "The order is unavailable for SePay fulfillment.");
            else if (!SameBank(request.Gateway, payment.BankCode) || request.AccountNumber != payment.BankAccountNumber
                || !string.Equals(request.SubAccount ?? "", payment.BankSubAccount ?? "", StringComparison.Ordinal))
                (disposition, reason) = ("WrongAccount", "The destination does not match the checkout account snapshot.");
            else if (request.TransferAmount != payment.Amount)
                (disposition, reason) = ("AmountMismatch", "The transferred amount differs from the order amount.");
            else if (bankAt > now.AddMinutes(5) || bankAt < createdSecond - CheckoutClockSkew || bankAt > payment.ExpiresAt)
                (disposition, reason) = ("LatePayment", "The bank transaction timestamp falls outside the valid checkout window.");
            else if (payment.Status == "Succeeded" || order.Status == "Paid"
                || await db.Payments.AnyAsync(x => x.OrderId == payment.OrderId && x.Status == "Succeeded", cancellationToken))
                (disposition, reason) = ("AlreadySettled", "This order already has a successful payment.");
            else if (payment.Status is not ("Pending" or "Expired") || order.Status != "PendingPayment" || member?.Status != "Active")
                (disposition, reason) = ("OrderUnavailable", "The order or member cannot currently receive this membership.");
            else
            {
                var fulfillment = await MembershipPaymentFulfillment.StageAsync(db, order, payment, now, null, cancellationToken);
                if (fulfillment.ErrorCode is not null)
                    (disposition, reason) = ("FulfillmentConflict", fulfillment.Detail ?? "The membership cannot be fulfilled.");
                else
                {
                    membership = fulfillment.Membership;
                    if (membership is null) (disposition, reason) = ("FulfillmentConflict", "A membership already exists for this payment.");
                    else
                    {
                        disposition = "Applied";
                        reason = "Verified SePay transfer settled the order and activated membership.";
                        payment.Status = "Succeeded";
                        payment.PaidAt = bankAt;
                        payment.ProviderTransactionId = request.Id;
                        payment.ReceivedBy = null;
                        payment.ReceiptCode = "RC-" + RandomNumberGenerator.GetHexString(20);
                        payment.ReceiptTime = now;
                        order.Status = "Paid";
                        order.UpdatedAt = now;
                        db.Memberships.Add(membership);
                        var otherPayments = await db.Payments.Where(x => x.OrderId == payment.OrderId && x.PaymentId != payment.PaymentId && x.Status == "Pending").ToListAsync(cancellationToken);
                        foreach (var other in otherPayments) other.Status = "Cancelled";
                        db.ChangeHistory.Add(new ChangeRecord
                        {
                            ChangeId = Guid.NewGuid(), Action = "SettleSePayPayment", RecordType = "Payment", RecordId = payment.PaymentId,
                            Reason = reason, CreatedAt = now,
                            AfterJson = JsonSerializer.Serialize(new { Provider = "SePay", TransactionId = request.Id, payment.IsTest, payment.Amount, MembershipId = membership.MembershipId }),
                        });
                    }
                }
            }
        }
        journal.Disposition = disposition;
        journal.Reason = reason;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // A concurrent delivery inserted the same event first: acknowledge it
            // instead of asking SePay to retry a row that is already stored.
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            var stored = await db.SePayPaymentEvents.AsNoTracking().SingleOrDefaultAsync(
                x => x.IsTest == config.TestMode && x.ProviderTransactionId == request.Id,
                cancellationToken);
            return stored is null ? new(false) : new(true, stored.Disposition);
        }
        catch (DbUpdateException)
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return new(false);
        }
        if (disposition == "Applied" && payment is not null)
        {
            statusNotifier?.Publish(payment.PaymentId);
            await NotifyAsync(payment.PaymentId, cancellationToken);
        }
        return new(true, disposition);
    }

    public async Task<SePayEventPageResponse> ListEventsAsync(SePayEventQuery query, CancellationToken cancellationToken)
    {
        var rows = db.SePayPaymentEvents.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(query.Disposition)) rows = rows.Where(x => x.Disposition == query.Disposition);
        if (query.PaymentId is { } id) rows = rows.Where(x => x.PaymentId == id);
        var count = await rows.CountAsync(cancellationToken);
        var page = Math.Max(1, query.Page);
        var size = Math.Clamp(query.PageSize, 1, 100);
        var skip = (int)Math.Min((long)(page - 1) * size, int.MaxValue);
        var list = await rows.OrderByDescending(x => x.ReceivedAt).ThenBy(x => x.IsTest).ThenBy(x => x.ProviderTransactionId)
            .Skip(skip).Take(size).Select(x => new SePayEventResponse(x.ProviderTransactionId, x.IsTest, x.Gateway, x.AccountNumber,
                x.Amount, x.Direction, x.TransferReference, x.ReferenceCode, x.PaymentId, x.TransactionAt, x.ReceivedAt, x.Disposition, x.Reason, x.PayloadConflictCount)).ToListAsync(cancellationToken);
        return new(list, page, size, count);
    }

    public static bool IsValid(SePayWebhookRequest request)
        => request.Id > 0 && request.Gateway is { Length: > 0 and <= 50 } && request.AccountNumber is { Length: > 0 and <= 50 }
            && request.SubAccount?.Length is not > 50 && request.Code?.Length is not > 150
            && request.Content?.Length is not > 10000 && request.ReferenceCode?.Length is not > 150
            && request.TransferType is "in" or "out" && request.TransferAmount >= 0 && request.TransferAmount <= 9999999999999999.99m
            && decimal.Round(request.TransferAmount, 2) == request.TransferAmount
            && DateTime.TryParseExact(request.TransactionDate, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            && date.Year >= 2000 && date.Year <= 2100;

    private static string? ExtractReference(SePayWebhookRequest request)
    {
        var pattern = "(?<![A-Za-z0-9])[A-Z]{2,12}[A-F0-9]{32}(?![A-Za-z0-9])";
        var candidates = Regex.Matches((request.Code ?? "") + " " + (request.Content ?? ""), pattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))
            .Select(match => match.Value.ToUpperInvariant()).Distinct(StringComparer.Ordinal).ToArray();
        return candidates.Length == 1 ? candidates[0] : null;
    }

    private static bool SameBank(string value, string? expected)
        => SePayBanks.Normalize(value) == SePayBanks.Normalize(expected ?? "");

    private async Task NotifyAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.AsNoTracking().SingleAsync(x => x.PaymentId == paymentId, cancellationToken);
        var userId = await db.Members.Where(x => x.MemberId == payment.MemberId).Select(x => x.UserId).SingleAsync(cancellationToken);
        await notifications.TryPublishAsync(userId, NotificationTypes.PaymentSucceeded, "Payment received", "Your SePay bank transfer was verified.", "Payment", paymentId, cancellationToken);
        var membership = await db.Memberships.AsNoTracking().FirstOrDefaultAsync(x => x.PaymentId == paymentId, cancellationToken);
        if (membership is not null)
            await notifications.TryPublishAsync(userId, NotificationTypes.MembershipActivated, "Membership activated", "Your membership is active.", "Membership", membership.MembershipId, cancellationToken);
    }
}
