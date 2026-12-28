using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using GymManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Security;

public static class RateLimitPolicies
{
    public const string KioskActivation = "kiosk-activation";
    public const string KioskCheckIn = "kiosk-check-in";
    public const string MemberQr = "member-qr";

    public static IServiceCollection AddAttendanceRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        var activationsPerTenMinutes = configuration.GetValue("RateLimits:KioskActivationsPerTenMinutes", 10);
        var checkInsPerMinute = configuration.GetValue("RateLimits:KioskCheckInsPerMinute", 60);
        var qrChangesPerTenMinutes = configuration.GetValue("RateLimits:MemberQrChangesPerTenMinutes", 10);

        return services.AddRateLimiter(options =>
        {
            options.AddPolicy(KioskActivation, context =>
                Limit(context.Connection.RemoteIpAddress?.ToString(), activationsPerTenMinutes, TimeSpan.FromMinutes(10)));
            options.AddPolicy(KioskCheckIn, context =>
                Limit(context.User.FindFirstValue(KioskAuthenticationDefaults.KioskIdClaim), checkInsPerMinute, TimeSpan.FromMinutes(1)));
            options.AddPolicy(MemberQr, context =>
                Limit(context.User.FindFirstValue(MemberDeviceAuthenticationDefaults.MemberIdClaim), qrChangesPerTenMinutes, TimeSpan.FromMinutes(10)));

            options.OnRejected = async (context, cancellationToken) =>
            {
                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await response.WriteAsJsonAsync(
                    new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many attempts. Please wait a few minutes and try again."
                    },
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken);
            };
        });
    }

    private static RateLimitPartition<string> Limit(string? key, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            key ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0 });
}
