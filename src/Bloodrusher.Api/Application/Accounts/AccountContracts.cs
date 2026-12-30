namespace Bloodrusher.Api.Application.Accounts;

public sealed record UpdateProfileRequest(string? DisplayName, DateTimeOffset ExpectedUpdatedAt);

public sealed record ProfileResponse(
    Guid AccountId,
    string? DisplayName,
    string? PhoneE164,
    DateTimeOffset? PhoneVerifiedAt,
    string? Email,
    DateTimeOffset? EmailVerifiedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
