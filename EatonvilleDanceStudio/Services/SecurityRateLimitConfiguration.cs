using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace EatonvilleDanceStudio.Services;

public static class SecurityRateLimitConfiguration
{
    public static void Configure(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(
            context =>
            {
                string? policyName = GetPolicyName(context);
                if (policyName == null)
                {
                    return RateLimitPartition.GetNoLimiter("unlimited");
                }

                string partitionKey =
                    $"{policyName}:{GetClientIpAddress(context) ?? "unknown"}";
                int permitLimit = policyName == "authentication" ? 10 : 5;

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        PermitLimit = permitLimit,
                        QueueLimit = 0,
                        Window = TimeSpan.FromMinutes(1)
                    });
            });
    }

    private static string? GetPolicyName(HttpContext context)
    {
        string[] segments = context.Request.Path.Value?
            .Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];

        if (segments.Length >= 2 &&
            ((IsSegment(segments[0], "Identity") &&
              IsSegment(segments[1], "Account")) ||
             (IsSegment(segments[0], "Account") &&
              IsSegment(segments[1], "Register"))))
        {
            return "authentication";
        }

        if (!HttpMethods.IsPost(context.Request.Method) ||
            segments.Length == 0)
        {
            return null;
        }

        bool isPublicForm = IsSegment(segments[0], "StudioRentals") &&
                            (segments.Length == 1 ||
                             IsSegment(segments[1], "Index")) ||
                            IsSegment(segments[0], "PrivateLessons") &&
                            segments.Length >= 2 &&
                            IsSegment(segments[1], "SubmitRequest") ||
                            IsSegment(segments[0], "Contact") &&
                            segments.Length >= 2 &&
                            IsSegment(segments[1], "SendInquiry") ||
                            IsSegment(segments[0], "Yoga") &&
                            (segments.Length == 1 ||
                             IsSegment(segments[1], "Index"));

        return isPublicForm ? "public-form" : null;
    }

    public static string? GetClientIpAddress(HttpContext context)
    {
        string cloudflareIp =
            context.Request.Headers["CF-Connecting-IP"].ToString();
        if (IPAddress.TryParse(cloudflareIp, out IPAddress? parsedCloudflareIp))
        {
            return parsedCloudflareIp.ToString();
        }

        return context.Connection.RemoteIpAddress?.ToString();
    }

    private static bool IsSegment(string segment, string expected) =>
        string.Equals(segment, expected, StringComparison.OrdinalIgnoreCase);
}