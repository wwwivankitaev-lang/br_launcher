using Bloodrusher.Api.Domain.Accounts;
using Bloodrusher.Api.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace Bloodrusher.Api.Tests;

public sealed class TokenIssuerTests
{
    private static TokenIssuer CreateIssuer() => new(Options.Create(new TokenOptions
    {
        Issuer = "Bloodrusher.Tests",
        Audience = "Bloodrusher.Launcher.Tests",
        SigningKey = new string('K', 64),
        AccessTokenLifetimeMinutes = 10,
        RefreshTokenLifetimeDays = 30
    }));

    [Fact]
    public void Issue_CreatesShortLivedAccessAndOpaqueRefreshToken()
    {
        var now = DateTimeOffset.UtcNow;
        var account = new Account(Guid.NewGuid(), now);
        account.SetVerifiedPhone("+79161234567", now);

        var pair = CreateIssuer().Issue(account, now);

        Assert.Equal(now.AddMinutes(10), pair.AccessTokenExpiresAt);
        Assert.Equal(now.AddDays(30), pair.RefreshTokenExpiresAt);
        Assert.NotEqual(pair.RefreshToken, pair.RefreshTokenHash);
        Assert.Equal(64, pair.RefreshTokenHash.Length);
        Assert.False(string.IsNullOrWhiteSpace(pair.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(pair.RefreshToken));
    }

    [Fact]
    public void Issue_RejectsInactiveAccount()
    {
        var now = DateTimeOffset.UtcNow;
        var account = new Account(Guid.NewGuid(), now);
        account.Deactivate(now);

        Assert.Throws<InvalidOperationException>(() => CreateIssuer().Issue(account, now));
    }

    [Fact]
    public void Validate_RejectsWeakSigningKey()
    {
        var options = Options.Create(new TokenOptions { SigningKey = "too-short" });
        var account = new Account(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => new TokenIssuer(options).Issue(account, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void HashRefreshToken_IsDeterministicAndOneWaySized()
    {
        var issuer = CreateIssuer();
        var first = issuer.HashRefreshToken("opaque-refresh-token");
        var second = issuer.HashRefreshToken("opaque-refresh-token");

        Assert.Equal(first, second);
        Assert.Equal(64, first.Length);
        Assert.NotEqual("opaque-refresh-token", first);
    }
}
