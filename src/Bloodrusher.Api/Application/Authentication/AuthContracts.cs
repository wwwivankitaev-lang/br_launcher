namespace Bloodrusher.Api.Application.Authentication;

public sealed record StartPhoneVerificationRequest(string Phone);
public sealed record StartPhoneVerificationResponse(Guid VerificationId, string SessionSecret, string CallTo, DateTimeOffset ExpiresAt);
public sealed record PollPhoneVerificationRequest(Guid VerificationId, string SessionSecret);
public sealed record AuthTokenResponse(Guid AccountId, string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
public sealed record RefreshTokenRequest(string RefreshToken);
