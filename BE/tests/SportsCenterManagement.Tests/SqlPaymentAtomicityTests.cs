using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Payments;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed partial class SqlServerSpecificationTests
{
    [Fact]
    public async Task CashConfirmationAuditFailureRollsBackPaymentOrderAndMembership()
    {
        var user=await TestApiFactory.CreateUserAsync(factory,"atomic.cashier@example.test",BusinessRoles.Receptionist);
        var member=Guid.NewGuid();var plan=Guid.NewGuid();var order=Guid.NewGuid();var payment=Guid.NewGuid();
        await using(var seed=Context())
        {
            seed.Employees.Add(new Employee{EmployeeId=Guid.NewGuid(),EmployeeNumber="ATOMIC-EMP",UserId=user.Id,FullName="Atomic Cashier",Email=user.Email!,PhoneNumber="0900000061",Position="Receptionist",Status="Active"});
            seed.Members.Add(Member(member,null,"Atomic Member","0900000062"));
            seed.Plans.Add(new Plan{PlanId=plan,Code="ATOMIC-PLAN",Name="Atomic plan",Price=100,DurationUnit="Month",DurationValue=1,BenefitsJson="[]"});
            seed.Orders.Add(new Order{OrderId=order,OrderNumber="ATOMIC-ORDER",MemberId=member,PlanId=plan,OrderType="Membership",Subtotal=100,Status="PendingPayment"});
            seed.Payments.Add(new Payment{PaymentId=payment,PaymentNumber="ATOMIC-PAYMENT",OrderId=order,MemberId=member,Amount=100,Status="Pending"});
            await seed.SaveChangesAsync();
        }
        await using var db=new SportsCenterDbContext(new DbContextOptionsBuilder<SportsCenterDbContext>().UseSqlServer(connectionString).AddInterceptors(new RejectAuditWrites()).Options);
        var service=new PaymentService(db,new AuditWriter(db,NullLogger<AuditWriter>.Instance),new IdempotencyStore(db),new NotificationPublisher(db,NullLogger<NotificationPublisher>.Instance));
        var result=await service.ConfirmCashAsync(payment,new CashConfirmationRequest{Amount=100},user.Id,true,null);
        Assert.False(result.Succeeded,"A cash confirmation must not succeed without its mandatory audit record.");
        await using var verify=Context();
        Assert.Equal("Pending",(await verify.Payments.SingleAsync(x=>x.PaymentId==payment)).Status);
        Assert.Equal("PendingPayment",(await verify.Orders.SingleAsync(x=>x.OrderId==order)).Status);
        Assert.Empty(await verify.Memberships.Where(x=>x.MemberId==member).ToListAsync());
    }

    private sealed class RejectAuditWrites : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,InterceptionResult<int> result,CancellationToken cancellationToken=default)
        {
            if(eventData.Context!.ChangeTracker.Entries<ChangeRecord>().Any(x=>x.State==EntityState.Added))
                throw new DbUpdateException("Injected mandatory audit persistence failure.");
            return ValueTask.FromResult(result);
        }
    }
}
