namespace Bloodrusher.Api.Infrastructure.Security;

public sealed class TokenOptions
{
    public const string SectionName = "Authentication:Tokens";

    public string Issuer { get; init; } = "Bloodrusher";
    public string Audience { get; init; } = "Bloodrusher.Launcher";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenLifetimeMinutes { get; init; } = 10;
    public int RefreshTokenLifetimeDays { get; init; } = 30;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Issuer) || string.IsNullOrWhiteSpace(Audience))
            throw new InvalidOperationException("Token issuer and audience must be configured.");
        if (SigningKey.Length < 64)
            throw new InvalidOperationException("JWT signing key must contain at least 64 characters.");
        if (AccessTokenLifetimeMinutes is < 1 or > 30)
            throw new InvalidOperationException("Access token lifetime must be between 1 and 30 minutes.");
        if (RefreshTokenLifetimeDays is < 1 or > 90)
            throw new InvalidOperationException("Refresh token lifetime must be between 1 and 90 days.");
    }
}
