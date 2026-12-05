using System.Threading.RateLimiting;
using EatonvilleDanceStudio.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace EatonvilleDanceStudio.Tests.Services;

public class SecurityRateLimitConfigurationTests
{
    [Fact]
    public async Task Configure_PublicFormPost_RejectsRequestOverLimit()
    {
        RateLimiterOptions options = new();
        SecurityRateLimitConfiguration.Configure(options);
        using PartitionedRateLimiter<HttpContext> limiter =
            options.GlobalLimiter ??
            throw new InvalidOperationException(
                "Global limiter was not configured.");

        DefaultHttpContext context = new();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/StudioRentals";
        context.Connection.RemoteIpAddress =
            System.Net.IPAddress.Parse("192.0.2.10");

        for (int request = 0; request < 5; request++)
        {
            using RateLimitLease lease = await limiter.AcquireAsync(context, 1);
            Assert.True(lease.IsAcquired);
        }

        using RateLimitLease rejected = await limiter.AcquireAsync(context, 1);

        Assert.False(rejected.IsAcquired);
        DefaultHttpContext secondClient = new();
        secondClient.Request.Method = HttpMethods.Post;
        secondClient.Request.Path = "/StudioRentals";
        secondClient.Connection.RemoteIpAddress =
            System.Net.IPAddress.Parse("192.0.2.12");
        using RateLimitLease secondClientLease =
            await limiter.AcquireAsync(secondClient, 1);
        Assert.True(secondClientLease.IsAcquired);
        Assert.Equal(StatusCodes.Status429TooManyRequests,
            options.RejectionStatusCode);
    }

    [Fact]
    public async Task Configure_AuthenticationRoute_HasSeparatePerIpLimit()
    {
        RateLimiterOptions options = new();
        SecurityRateLimitConfiguration.Configure(options);
        using PartitionedRateLimiter<HttpContext> limiter =
            options.GlobalLimiter ??
            throw new InvalidOperationException(
                "Global limiter was not configured.");

        DefaultHttpContext context = new();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/Identity/Account/Login";
        context.Connection.RemoteIpAddress =
            System.Net.IPAddress.Parse("192.0.2.11");

        for (int request = 0; request < 10; request++)
        {
            using RateLimitLease lease = await limiter.AcquireAsync(context, 1);
            Assert.True(lease.IsAcquired);
        }

        using RateLimitLease rejected = await limiter.AcquireAsync(context, 1);

        Assert.False(rejected.IsAcquired);
    }
}