using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Payments.SePay;

public sealed class SePayPaymentExpiry(SportsCenterDbContext db)
{
    public async Task ExpirePaymentAsync(Guid paymentId, DateTime utcNow, CancellationToken cancellationToken)
    {
        await using var mutation = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var payment = await db.Payments.SingleOrDefaultAsync(x => x.PaymentId == paymentId, cancellationToken);
        if (payment is { Method: "BankTransfer", Status: "Pending" } && payment.ExpiresAt <= utcNow)
        {
            payment.Status = "Expired";
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<int> ExpireDueAsync(DateTime utcNow, CancellationToken cancellationToken)
    {
        await using var mutation = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var payments = await db.Payments.Where(x => x.Method == "BankTransfer" && x.Status == "Pending" && x.ExpiresAt <= utcNow)
            .OrderBy(x => x.ExpiresAt).Take(500).ToListAsync(cancellationToken);
        foreach (var payment in payments) payment.Status = "Expired";
        if (payments.Count > 0) await db.SaveChangesAsync(cancellationToken);
        return payments.Count;
    }
}
