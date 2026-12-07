using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SportsCenterManagement.Infrastructure.Payments.SePay;

public sealed partial class SePayPaymentExpiryWorker(IServiceScopeFactory scopes, IOptions<SePayOptions> options, ILogger<SePayPaymentExpiryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<SePayPaymentExpiry>().ExpireDueAsync(DateTime.UtcNow, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogExpiryFailure(logger);
            }
        }
    }
    [LoggerMessage(EventId = 7201, Level = LogLevel.Error, Message = "SePay expiry failed; the next interval will retry.")]
    private static partial void LogExpiryFailure(ILogger logger);
}
