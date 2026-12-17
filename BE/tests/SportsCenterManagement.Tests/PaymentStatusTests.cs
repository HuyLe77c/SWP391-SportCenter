using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Api.Controllers;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Payments;

namespace SportsCenterManagement.Tests;

public partial class SePayCheckoutTests
{
    [Fact]
    public async Task WaitingCheckoutRejectsAnotherOwnerAndHonorsCancellation()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        using var scope = factory.Services.CreateScope();
        var notifier = factory.Services.GetRequiredService<PaymentStatusNotifier>();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "test"))
        };
        var controller = new PaymentsController(scope.ServiceProvider.GetRequiredService<IPaymentService>())
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        var forbidden = await controller.WaitForChange(payment.PaymentId, notifier, CancellationToken.None);
        Assert.Equal(403, Assert.IsAssignableFrom<ObjectResult>(forbidden.Result).StatusCode);
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, seed.UserId)], "test"));
        using var cancellation = new CancellationTokenSource();
        var waiting = controller.WaitForChange(payment.PaymentId, notifier, cancellation.Token);
        Assert.False(waiting.IsCompleted);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
    }

    [Fact]
    public async Task WaitingCheckoutReturnsCommittedSuccessWhenWebhookArrives()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        using var scope = factory.Services.CreateScope();
        var notifier = factory.Services.GetRequiredService<PaymentStatusNotifier>();
        using var signal = notifier.Subscribe(payment.PaymentId);
        var controller = new PaymentsController(scope.ServiceProvider.GetRequiredService<IPaymentService>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, seed.UserId)], "test"))
            } }
        };
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var waiting = controller.WaitForChange(payment.PaymentId, notifier, deadline.Token);
        Assert.False(waiting.IsCompleted);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, Payload(payment))).StatusCode);
        Assert.True(signal.Changed.IsCompletedSuccessfully);
        var result = await waiting;
        var dto = Assert.IsType<PaymentResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal("Succeeded", dto.Status);
        Assert.NotNull(dto.ReceiptCode);
    }
}

public sealed class PaymentStatusNotifierTests
{
    [Fact]
    public void OnlyMatchingActiveSubscriptionsAreWoken()
    {
        var notifier = new PaymentStatusNotifier();
        var id = Guid.NewGuid();
        using var first = notifier.Subscribe(id);
        using var second = notifier.Subscribe(id);
        using var other = notifier.Subscribe(Guid.NewGuid());
        var disposed = notifier.Subscribe(id);
        disposed.Dispose();
        notifier.Publish(id);
        Assert.True(first.Changed.IsCompletedSuccessfully);
        Assert.True(second.Changed.IsCompletedSuccessfully);
        Assert.False(other.Changed.IsCompleted);
        Assert.False(disposed.Changed.IsCompleted);
        // A new subscriber always checks the database; old hints are not retained.
        using var next = notifier.Subscribe(id);
        Assert.False(next.Changed.IsCompleted);
    }
}
