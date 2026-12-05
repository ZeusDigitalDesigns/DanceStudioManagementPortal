namespace EatonvilleDanceStudio.Services;

public interface ITurnstileValidator
{
    Task<bool> ValidateAsync(
        string? token,
        string? remoteIp,
        CancellationToken cancellationToken = default);
}