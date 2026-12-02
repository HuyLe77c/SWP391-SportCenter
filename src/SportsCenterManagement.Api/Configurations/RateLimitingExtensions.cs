using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace SportsCenterManagement.Api.Configurations;

public static class RateLimitingExtensions
{
    public const string LoginPolicy = "auth-login";
    public const string RefreshPolicy = "auth-refresh";
    public const string RecoveryPolicy = "auth-recovery";
    public const string BusinessWritePolicy = "business-write";

    public static IServiceCollection AddApiRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var options = configuration.GetSection(RateLimitOptions.SectionName).Get<RateLimitOptions>()
            ?? new RateLimitOptions();

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(LoginPolicy, context =>
                FixedWindow(context, options.LoginPermitLimit, options.WindowSeconds));
            limiter.AddPolicy(RefreshPolicy, context =>
                FixedWindow(context, options.RefreshPermitLimit, options.WindowSeconds));
            limiter.AddPolicy(RecoveryPolicy, context =>
                FixedWindow(context, options.RecoveryPermitLimit, options.WindowSeconds));
            limiter.AddPolicy(BusinessWritePolicy, context =>
                FixedWindow(context, Math.Max(10, options.RecoveryPermitLimit), options.WindowSeconds));
        });

        return services;
    }

    private static RateLimitPartition<string> FixedWindow(
        HttpContext context,
        int permitLimit,
        int windowSeconds)
        => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromSeconds(windowSeconds),
                QueueLimit = 0,
                AutoReplenishment = true,
            });
}
