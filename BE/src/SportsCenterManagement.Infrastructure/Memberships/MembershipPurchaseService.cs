using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Infrastructure.Payments.SePay;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Payments;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Memberships;

public sealed class MembershipPurchaseService(SportsCenterDbContext db,IOrderService orders,IPaymentService payments,IOptions<SePayOptions>? sepay = null) : IMembershipPurchaseService
{
    public async Task<PaymentResult> StartAsync(StartMembershipPurchaseRequest request,string? userId,string? key,string? ipAddress,CancellationToken cancellationToken=default)
    {
        if (string.Equals(request.PaymentMethod, "BankTransfer", StringComparison.OrdinalIgnoreCase) && sepay?.Value.Enabled != true)
            return PaymentResult.Failure(PaymentErrorCodes.ProviderUnavailable, "SePay is not enabled for this centre.");
        await using var mutation=await SchedulingMutationLock.AcquireAsync(db,cancellationToken);
        await using var transaction=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(cancellationToken):null;
        var innerKey=string.IsNullOrWhiteSpace(key)?null:IdempotencyStore.Hash("membership-purchase:"+key);
        var order=await orders.CreateAsync(new CreateOrderRequest{PlanId=request.PlanId,OrderType="Membership"},userId,false,ipAddress,innerKey,cancellationToken);
        if(!order.Succeeded)return PaymentResult.Failure(order.ErrorCode!,order.Detail!);
        var payment=await payments.CreateAsync(new CreatePaymentRequest{OrderId=order.Order!.OrderId,Method=request.PaymentMethod},userId,false,ipAddress,innerKey,cancellationToken);
        if(!payment.Succeeded)return payment;
        if(transaction is not null)await transaction.CommitAsync(cancellationToken);
        return payment;
    }
}
