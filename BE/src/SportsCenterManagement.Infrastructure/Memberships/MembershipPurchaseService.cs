using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Payments;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Memberships;

public sealed class MembershipPurchaseService(SportsCenterDbContext db,IOrderService orders,IPaymentService payments) : IMembershipPurchaseService
{
    public async Task<PaymentResult> StartAsync(StartMembershipPurchaseRequest request,string? userId,string? key,string? ipAddress,CancellationToken cancellationToken=default)
    {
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
