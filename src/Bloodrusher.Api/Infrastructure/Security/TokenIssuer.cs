using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Bloodrusher.Api.Domain.Accounts;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Bloodrusher.Api.Infrastructure.Security;

public interface ITokenIssuer
{
    IssuedTokenPair Issue(Account account, DateTimeOffset now, string? refreshFamilyId = null);
    string HashRefreshToken(string token);
}

public sealed class TokenIssuer(IOptions<TokenOptions> options) : ITokenIssuer
{
    private readonly TokenOptions _options = options.Value;

    public IssuedTokenPair Issue(Account account, DateTimeOffset now, string? refreshFamilyId = null)
    {
        ArgumentNullException.ThrowIfNull(account);
        _options.Validate();
        if (!account.IsActive) throw new InvalidOperationException("Inactive accounts cannot receive tokens.");

        var accessExpires = now.AddMinutes(_options.AccessTokenLifetimeMinutes);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, account.Id.ToString("D")),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new Claim("account_status", "active")
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(_options.Issuer, _options.Audience, claims,
            notBefore: now.UtcDateTime, expires: accessExpires.UtcDateTime, signingCredentials: credentials);

        var refresh = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var refreshExpires = now.AddDays(_options.RefreshTokenLifetimeDays);
        return new IssuedTokenPair(
            new JwtSecurityTokenHandler().WriteToken(jwt),
            accessExpires,
            refresh,
            refreshExpires,
            HashRefreshToken(refresh),
            refreshFamilyId ?? Guid.NewGuid().ToString("N"));
    }

    public string HashRefreshToken(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
