using System.Text.Json.Serialization;

namespace BloodrusherLauncher;

public sealed record FlashCallChallenge(
    [property: JsonPropertyName("verification_id")] string VerificationId,
    [property: JsonPropertyName("call_number")] string CallNumber,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("resumed")] bool Resumed = false);

public sealed record FlashCallStatus(
    [property: JsonPropertyName("verification_id")] string VerificationId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("expires_in")] int? ExpiresIn = null,
    [property: JsonPropertyName("call_number")] string? CallNumber = null);

public sealed record RegisterRequest(
    [property: JsonPropertyName("phone")] string Phone,
    [property: JsonPropertyName("username")] string Username,
    [property: JsonPropertyName("password")] string Password,
    [property: JsonPropertyName("verification_id")] string VerificationId,
    [property: JsonPropertyName("recovery_phone")] string? RecoveryPhone = null,
    [property: JsonPropertyName("recovery_phone_verification_id")] string? RecoveryPhoneVerificationId = null);

public sealed record LoginRequest(
    [property: JsonPropertyName("login")] string Login,
    [property: JsonPropertyName("password")] string Password);

public sealed record TokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("refresh_token")] string RefreshToken,
    [property: JsonPropertyName("token_type")] string TokenType,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("recovery_key")] string? RecoveryKey = null,
    [property: JsonPropertyName("recovery_key_ack_required")] bool RecoveryKeyAckRequired = false,
    [property: JsonPropertyName("recovery_key_min_display_seconds")] int? RecoveryKeyMinDisplaySeconds = null);

public sealed record RegistrationResponse
{
    [JsonPropertyName("access_token")] public string AccessToken { get; init; } = "";
    [JsonPropertyName("refresh_token")] public string RefreshToken { get; init; } = "";
    [JsonPropertyName("token_type")] public string TokenType { get; init; } = "bearer";
    [JsonPropertyName("expires_in")] public int ExpiresIn { get; init; }
    [JsonPropertyName("recovery_key")] public string? RecoveryKey { get; init; }
    [JsonPropertyName("recovery_key_ack_required")] public bool RecoveryKeyAckRequired { get; init; }
    [JsonPropertyName("recovery_key_min_display_seconds")] public int? RecoveryKeyMinDisplaySeconds { get; init; }
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("phone")] public string? Phone { get; init; }
    [JsonPropertyName("username")] public string Username { get; init; } = "";
    [JsonPropertyName("is_active")] public bool IsActive { get; init; }
    [JsonPropertyName("phone_verified")] public bool PhoneVerified { get; init; }
}

public sealed record ApiError(string Message, int? StatusCode = null);
