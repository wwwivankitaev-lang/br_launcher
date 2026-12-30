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
            throw await CreateProviderExceptionAsync(response, cancellationToken);

        var payload = await response.Content.ReadFromJsonAsync<FlashCallCreateResponse>(
            cancellationToken: cancellationToken);

        if (payload is null || string.IsNullOrWhiteSpace(payload.Id) ||
            string.IsNullOrWhiteSpace(payload.CallTo) || payload.ExpiresIn is < 1 or > 180)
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

        // FlashCall currently accepts the project token in the query string.
        // Never log this URI or enable HTTP body/URL logging for this client.
        var uri = $"status?token={Uri.EscapeDataString(_options.Token!)}&id={Uri.EscapeDataString(providerVerificationId)}";
        using var response = await _httpClient.GetAsync(uri, cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw await CreateProviderExceptionAsync(response, cancellationToken);

        var payload = await response.Content.ReadFromJsonAsync<FlashCallStatusResponse>(
            cancellationToken: cancellationToken);

        if (payload is null)
            throw new FlashCallProviderException("FlashCall returned an empty status response.");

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
            throw new InvalidOperationException("FlashCall is not configured. Set the FLASHCALL_TOKEN environment variable.");
    }

    private static async Task<FlashCallProviderException> CreateProviderExceptionAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        // Do not include provider response bodies: they may contain sensitive data.
        var statusCode = (int)response.StatusCode;
        var message = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "FlashCall rejected the project credentials.",
            HttpStatusCode.TooManyRequests => "FlashCall rate limit was reached.",
            HttpStatusCode.BadRequest => "FlashCall rejected the verification request.",
            _ => $"FlashCall request failed with HTTP {statusCode}."
        };

        await Task.CompletedTask;
        return new FlashCallProviderException(message, statusCode);
    }
}
