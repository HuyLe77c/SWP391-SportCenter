using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Contracts.Support;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class SupportRequestsEndpointsTests
{
    [Fact]
    public async Task MemberRequestIsAssignedAnsweredAndClosed()
    {
        using var factory = TestApiFactory.Create();
        var memberUser = await TestApiFactory.CreateUserAsync(factory, "support-member@example.test", "Member");
        var otherUser = await TestApiFactory.CreateUserAsync(factory, "support-other@example.test", "Member");
        var managerUser = await TestApiFactory.CreateUserAsync(factory, "support-manager@example.test", "CenterManager");
        var receptionUser = await TestApiFactory.CreateUserAsync(factory, "support-reception@example.test", "Receptionist");
        var memberId = await TestApiFactory.CreateMemberAsync(factory, memberUser.Id, "Tran Thi B");
        var relatedPaymentId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var orderId = Guid.NewGuid();
            db.Orders.Add(new Order
            {
                OrderId = orderId,
                OrderNumber = "ORD-SUPPORT-TEST",
                MemberId = memberId,
                OrderType = "Membership",
                Subtotal = 100000m,
                Status = "PendingPayment",
                CreatedAt = DateTime.UtcNow,
            });
            db.Payments.Add(new Payment
            {
                PaymentId = relatedPaymentId,
                PaymentNumber = "PAY-SUPPORT-TEST",
                OrderId = orderId,
                MemberId = memberId,
                Amount = 100000m,
                Status = "Pending",
                CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        // The same account also holds an employee profile: its own replies still read as Member.
        await AddEmployeeAsync(factory, memberUser.Id, "Tran Thi B", "Coach");
        await TestApiFactory.CreateMemberAsync(factory, otherUser.Id, "Le Van C");
        await AddEmployeeAsync(factory, managerUser.Id, "Manager One", "Manager");
        var receptionEmployeeId = await AddEmployeeAsync(factory, receptionUser.Id, "Reception One", "Receptionist");

        using var member = await TestApiFactory.ClientForAsync(factory, "support-member@example.test", TestApiFactory.Password);
        using var other = await TestApiFactory.ClientForAsync(factory, "support-other@example.test", TestApiFactory.Password);
        using var manager = await TestApiFactory.ClientForAsync(factory, "support-manager@example.test", TestApiFactory.Password);
        using var reception = await TestApiFactory.ClientForAsync(factory, "support-reception@example.test", TestApiFactory.Password);

        var createResponse = await member.PostAsJsonAsync("/api/v1/support-requests", new
        {
            category = "Payment",
            subject = "I was charged twice",
            description = "Please check payment PAY-20261201-C02719 for my membership order.",
            relatedType = "Payment",
            relatedId = relatedPaymentId,
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<SupportRequestResponse>();
        Assert.NotNull(created);
        Assert.StartsWith("SUP-", created.RequestCode);
        Assert.Equal(SupportStatuses.Open, created.Status);
        Assert.Equal("Tran Thi B", created.MemberName);
        Assert.Empty(created.Replies);

        // A request that names a payment must point at the business record, not only describe it.
        var missingLink = await member.PostAsJsonAsync("/api/v1/support-requests", new
        {
            category = "Payment",
            subject = "Payment not found",
            description = "My payment does not show in the app.",
            relatedType = "Payment",
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingLink.StatusCode);

        var badPaymentId = await member.PostAsJsonAsync("/api/v1/support-requests", new
        {
            category = "Payment",
            subject = "Payment not found",
            description = "My payment does not show in the app.",
            relatedType = "Payment",
            relatedId = Guid.NewGuid(),
        });
        Assert.Equal(HttpStatusCode.BadRequest, badPaymentId.StatusCode);

        var shortSubject = await member.PostAsJsonAsync("/api/v1/support-requests", new
        {
            category = "Other",
            subject = "Help",
            description = "This subject is too short for the rule.",
        });
        Assert.Equal(HttpStatusCode.BadRequest, shortSubject.StatusCode);

        var otherGet = await other.GetAsync($"/api/v1/support-requests/{created.SupportRequestId}");
        Assert.Equal(HttpStatusCode.Forbidden, otherGet.StatusCode);

        var otherList = await other.GetFromJsonAsync<SupportRequestPageResponse>("/api/v1/support-requests");
        Assert.Equal(0, otherList!.TotalCount);

        var staffList = await manager.GetFromJsonAsync<SupportRequestPageResponse>("/api/v1/support-requests");
        Assert.Equal(1, staffList!.TotalCount);

        // Reception is notified about the new request (NOTI-012).
        var handlerNotifications = await reception.GetFromJsonAsync<NotificationPageResponse>(
            "/api/v1/notifications?type=NOTI-012");
        Assert.Equal(1, handlerNotifications!.TotalCount);

        var assignResponse = await reception.PostAsJsonAsync(
            $"/api/v1/support-requests/{created.SupportRequestId}/assign",
            new { employeeId = receptionEmployeeId });
        Assert.Equal(HttpStatusCode.OK, assignResponse.StatusCode);

        var assigned = await assignResponse.Content.ReadFromJsonAsync<SupportRequestResponse>();
        Assert.Equal(SupportStatuses.InProgress, assigned!.Status);
        Assert.Equal(receptionUser.Id, assigned.AssignedToUserId);
        Assert.Equal("Reception One", assigned.AssignedToName);

        var staffReply = await reception.PostAsJsonAsync(
            $"/api/v1/support-requests/{created.SupportRequestId}/replies",
            new { body = "We are checking the payment with the cashier." });
        Assert.Equal(HttpStatusCode.OK, staffReply.StatusCode);

        var memberReply = await member.PostAsJsonAsync(
            $"/api/v1/support-requests/{created.SupportRequestId}/replies",
            new { body = "Thank you, the receipt code is RC-20261201-F50D0E." });
        Assert.Equal(HttpStatusCode.OK, memberReply.StatusCode);

        var repliesForOwner = await member.GetFromJsonAsync<NotificationPageResponse>(
            "/api/v1/notifications?type=NOTI-015");
        Assert.Equal(1, repliesForOwner!.TotalCount);
        var repliesForStaff = await reception.GetFromJsonAsync<NotificationPageResponse>(
            "/api/v1/notifications?type=NOTI-015");
        Assert.Equal(0, repliesForStaff!.TotalCount);

        var withReplies = await memberReply.Content.ReadFromJsonAsync<SupportRequestResponse>();
        Assert.Equal(2, withReplies!.ReplyCount);
        Assert.Equal(2, withReplies.Replies.Count);
        Assert.Equal("Member", withReplies.Replies[1].SenderKind);
        Assert.Equal(SupportStatuses.InProgress, withReplies.Status);

        var resolveResponse = await reception.PostAsJsonAsync(
            $"/api/v1/support-requests/{created.SupportRequestId}/status",
            new { status = "Resolved" });
        var resolved = await resolveResponse.Content.ReadFromJsonAsync<SupportRequestResponse>();
        Assert.Equal(SupportStatuses.Resolved, resolved!.Status);
        Assert.NotNull(resolved.ResolvedAt);

        // Step 9: a member reply after resolution asks for more work and reopens the request.
        var reopenResponse = await member.PostAsJsonAsync(
            $"/api/v1/support-requests/{created.SupportRequestId}/replies",
            new { body = "It happened again on the second payment." });
        var reopened = await reopenResponse.Content.ReadFromJsonAsync<SupportRequestResponse>();
        Assert.Equal(SupportStatuses.InProgress, reopened!.Status);
        Assert.Null(reopened.ResolvedAt);

        var closeResponse = await manager.PostAsJsonAsync(
            $"/api/v1/support-requests/{created.SupportRequestId}/status",
            new { status = "Closed" });
        var closed = await closeResponse.Content.ReadFromJsonAsync<SupportRequestResponse>();
        Assert.Equal(SupportStatuses.Closed, closed!.Status);

        var replyAfterClose = await member.PostAsJsonAsync(
            $"/api/v1/support-requests/{created.SupportRequestId}/replies",
            new { body = "One more question." });
        Assert.Equal(HttpStatusCode.BadRequest, replyAfterClose.StatusCode);

        var reopenAfterClose = await manager.PostAsJsonAsync(
            $"/api/v1/support-requests/{created.SupportRequestId}/status",
            new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.BadRequest, reopenAfterClose.StatusCode);

        var unassignedResolve = await member.PostAsJsonAsync(
            $"/api/v1/support-requests/{created.SupportRequestId}/status",
            new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.BadRequest, unassignedResolve.StatusCode);
    }

    private static async Task<Guid> AddEmployeeAsync(
        WebApplicationFactory<Program> factory,
        string userId,
        string fullName,
        string position)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var employee = new Employee
        {
            EmployeeId = Guid.NewGuid(),
            EmployeeNumber = $"EMP-{Guid.NewGuid():N}"[..15].ToUpperInvariant(),
            UserId = userId,
            FullName = fullName,
            PhoneNumber = "0909999999",
            Email = $"{Guid.NewGuid():N}@example.test",
            Position = position,
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
        return employee.EmployeeId;
    }
}
