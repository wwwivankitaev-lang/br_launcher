using System.Text.Json.Serialization;

namespace Bloodrusher.Api.Integrations.FlashCall;

public sealed record FlashCallCreateRequest(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("phone")] string Phone);

public sealed record FlashCallCreateResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("phone")] string CallTo,
    [property: JsonPropertyName("expiresIn")] int ExpiresIn);

public sealed record FlashCallStatusResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("callerPhone")] string? CallerPhone,
    [property: JsonPropertyName("expiresIn")] int ExpiresIn);

public enum PhoneVerificationStatus
{
    Pending,
    Confirmed,
    Expired
}

public sealed record PhoneVerificationStart(
    string ProviderVerificationId,
    string CallTo,
    int ExpiresIn);

public sealed record PhoneVerificationResult(
    PhoneVerificationStatus Status,
    int ExpiresIn);
