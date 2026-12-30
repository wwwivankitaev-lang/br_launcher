using Bloodrusher.Api.Domain.Accounts;

namespace Bloodrusher.Api.Tests.Domain;

public sealed class RefreshSessionTests
{
    [Fact]
    public void Revoke_MakesSessionInactive()
    {
        var now = DateTimeOffset.UtcNow;
        var session = new RefreshSession(Guid.NewGuid(), Guid.NewGuid(), "sha256-hash",
            Guid.NewGuid().ToString("N"), now, now.AddDays(30));

        Assert.True(session.IsActive(now));
        session.Revoke(now.AddMinutes(1));

        Assert.False(session.IsActive(now.AddMinutes(1)));
        Assert.NotNull(session.RevokedAt);
    }

    [Fact]
    public void ExpiredSession_IsInactive()
    {
        var now = DateTimeOffset.UtcNow;
        var session = new RefreshSession(Guid.NewGuid(), Guid.NewGuid(), "sha256-hash",
            Guid.NewGuid().ToString("N"), now.AddDays(-31), now.AddDays(-1));

        Assert.False(session.IsActive(now));
    }
}
