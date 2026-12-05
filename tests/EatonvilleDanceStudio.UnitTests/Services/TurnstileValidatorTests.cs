using System.Net;
using System.Text;
using EatonvilleDanceStudio.Services;
using EatonvilleDanceStudio.Settings;
using Microsoft.Extensions.Options;

namespace EatonvilleDanceStudio.Tests.Services;

public class TurnstileValidatorTests
{
    [Fact]
    public async Task ValidateAsync_MissingToken_FailsWithoutRequest()
    {
        int requestCount = 0;
        using HttpClient httpClient = new(new CallbackHandler((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }));
        TurnstileValidator validator = new(
            httpClient,
            Options.Create(new TurnstileSettings { SecretKey = "secret" }));

        bool result = await validator.ValidateAsync(null, "192.0.2.1");

        Assert.False(result);
        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task ValidateAsync_MissingSecret_FailsWithoutRequest()
    {
        int requestCount = 0;
        using HttpClient httpClient = new(new CallbackHandler((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }));
        TurnstileValidator validator = new(
            httpClient,
            Options.Create(new TurnstileSettings()));

        bool result = await validator.ValidateAsync("token", "192.0.2.1");

        Assert.False(result);
        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task ValidateAsync_SuccessfulSiteVerify_ReturnsTrue()
    {
        using HttpClient httpClient = new(new CallbackHandler(
            async (request, cancellationToken) =>
            {
                Assert.Equal(
                    "https://challenges.cloudflare.com/turnstile/v0/siteverify",
                    request.RequestUri?.ToString());
                string body = await request.Content!
                    .ReadAsStringAsync(cancellationToken);
                Assert.Contains("secret=secret-key", body);
                Assert.Contains("response=valid-token", body);
                Assert.Contains("remoteip=192.0.2.1", body);

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        "{\"success\":true}",
                        Encoding.UTF8,
                        "application/json")
                };
            }));
        TurnstileValidator validator = new(
            httpClient,
            Options.Create(new TurnstileSettings
            {
                SecretKey = "secret-key"
            }));

        bool result = await validator.ValidateAsync(
            "valid-token",
            "192.0.2.1");

        Assert.True(result);
    }

    [Fact]
    public async Task ValidateAsync_RejectedSiteVerify_ReturnsFalse()
    {
        using HttpClient httpClient = new(new CallbackHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"success\":false}")
            })));
        TurnstileValidator validator = new(
            httpClient,
            Options.Create(new TurnstileSettings { SecretKey = "secret-key" }));

        bool result = await validator.ValidateAsync("invalid-token", null);

        Assert.False(result);
    }

    private sealed class CallbackHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            callback(request, cancellationToken);
    }
}