using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using EatonvilleDanceStudio.Settings;
using Microsoft.Extensions.Options;

namespace EatonvilleDanceStudio.Services;

public class TurnstileValidator(
    HttpClient httpClient,
    IOptions<TurnstileSettings> settings) : ITurnstileValidator
{
    private const string SiteVerifyEndpoint =
        "https://challenges.cloudflare.com/turnstile/v0/siteverify";

    public async Task<bool> ValidateAsync(
        string? token,
        string? remoteIp,
        CancellationToken cancellationToken = default)
    {
        string secretKey = settings.Value.SecretKey;
        if (string.IsNullOrWhiteSpace(secretKey) ||
            string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        Dictionary<string, string> formValues = new()
        {
            ["secret"] = secretKey,
            ["response"] = token
        };

        if (!string.IsNullOrWhiteSpace(remoteIp))
        {
            formValues["remoteip"] = remoteIp;
        }

        try
        {
            using FormUrlEncodedContent content =
                new FormUrlEncodedContent(formValues);
            using HttpResponseMessage response = await httpClient.PostAsync(
                SiteVerifyEndpoint,
                content,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            TurnstileVerificationResponse? result =
                await response.Content.ReadFromJsonAsync<TurnstileVerificationResponse>(
                    cancellationToken: cancellationToken);

            return result?.Success == true;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (OperationCanceledException) when
            (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private sealed class TurnstileVerificationResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }
    }
}