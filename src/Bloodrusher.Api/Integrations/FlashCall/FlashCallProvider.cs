using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace Bloodrusher.Api.Integrations.FlashCall;

public sealed class FlashCallProvider : IPhoneVerificationProvider
{
    private readonly HttpClient _httpClient;
    private readonly FlashCallOptions _options;

    public FlashCallProvider(HttpClient httpClient, IOptions<FlashCallOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<PhoneVerificationStart> StartAsync(
        string e164Phone,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();

        using var response = await _httpClient.PostAsJsonAsync(
            "get-phone",
            new FlashCallCreateRequest(_options.Token!, e164Phone),
            cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw CreateProviderException(response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<FlashCallCreateResponse>(
            cancellationToken: cancellationToken);

        if (payload is null || string.IsNullOrWhiteSpace(payload.Id) ||
            string.IsNullOrWhiteSpace(payload.CallTo) || payload.ExpiresIn is < 60 or > 180)
            throw new FlashCallProviderException("FlashCall returned an invalid create-verification response.");

        return new PhoneVerificationStart(payload.Id, payload.CallTo, payload.ExpiresIn);
    }

    public async Task<PhoneVerificationResult> GetStatusAsync(
        string providerVerificationId,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();

        if (string.IsNullOrWhiteSpace(providerVerificationId) || providerVerificationId.Length > 128)
            throw new ArgumentException("Invalid provider verification ID.", nameof(providerVerificationId));

        // FlashCall requires the project token in the query string. HTTP URL logging
        // must be disabled/redacted for this client to prevent credential disclosure.
        var uri = $"status?token={Uri.EscapeDataString(_options.Token!)}&id={Uri.EscapeDataString(providerVerificationId)}";
        using var response = await _httpClient.GetAsync(uri, cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw CreateProviderException(response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<FlashCallStatusResponse>(
            cancellationToken: cancellationToken);

        if (payload is null || !string.Equals(payload.Id, providerVerificationId, StringComparison.Ordinal))
            throw new FlashCallProviderException("FlashCall returned an invalid status response.");

        var status = payload.Status switch
        {
            "PENDING" => PhoneVerificationStatus.Pending,
            "CONFIRMED" => PhoneVerificationStatus.Confirmed,
            "EXPIRED" => PhoneVerificationStatus.Expired,
            _ => throw new FlashCallProviderException("FlashCall returned an unknown verification status.")
        };

        return new PhoneVerificationResult(status, Math.Clamp(payload.ExpiresIn, 0, 180));
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.Token))
            throw new InvalidOperationException("FlashCall is not configured. Set FLASHCALL_TOKEN in the server environment.");
    }

    private static FlashCallProviderException CreateProviderException(HttpStatusCode statusCode)
    {
        var code = (int)statusCode;
        var message = statusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound =>
                "FlashCall rejected the project credentials or project is unavailable.",
            HttpStatusCode.TooManyRequests => "FlashCall rate limit was reached.",
            HttpStatusCode.BadRequest => "FlashCall rejected the verification request.",
            HttpStatusCode.ServiceUnavailable => "FlashCall has no available verification numbers.",
            _ => $"FlashCall request failed with HTTP {code}."
        };
        return new FlashCallProviderException(message, code);
    }
}
