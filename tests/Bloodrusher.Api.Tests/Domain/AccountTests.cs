using Bloodrusher.Api.Domain.Accounts;

namespace Bloodrusher.Api.Tests.Domain;

public sealed class AccountTests
{
    [Fact]
    public void SetVerifiedPhone_StoresVerifiedNumberAndTimestamp()
    {
        var created = DateTimeOffset.UtcNow;
        var verified = created.AddMinutes(2);
        var account = new Account(Guid.NewGuid(), created);

        account.SetVerifiedPhone("+79161234567", verified);

        Assert.Equal("+79161234567", account.PhoneE164);
        Assert.Equal(verified, account.PhoneVerifiedAt);
        Assert.Equal(verified, account.UpdatedAt);
    }

    [Fact]
    public void SetDisplayName_TrimsWhitespace()
    {
        var now = DateTimeOffset.UtcNow;
        var account = new Account(Guid.NewGuid(), now);

        account.SetDisplayName("  Player One  ", now.AddSeconds(1));

        Assert.Equal("Player One", account.DisplayName);
    }

    [Fact]
    public void SetDisplayName_RejectsControlCharacters()
    {
        var now = DateTimeOffset.UtcNow;
        var account = new Account(Guid.NewGuid(), now);

        Assert.Throws<ArgumentException>(() =>
            account.SetDisplayName("Player\\nAdmin", now.AddSeconds(1)));
    }

    [Fact]
    public void SetDisplayName_RejectsMoreThan32Characters()
    {
        var now = DateTimeOffset.UtcNow;
        var account = new Account(Guid.NewGuid(), now);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            account.SetDisplayName(new string('x', 33), now.AddSeconds(1)));
    }
}
