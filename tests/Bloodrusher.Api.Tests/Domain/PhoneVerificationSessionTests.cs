using Bloodrusher.Api.Domain.Accounts;

namespace Bloodrusher.Api.Tests.Domain;

public sealed class PhoneVerificationSessionTests
{
    private static readonly DateTimeOffset CreatedAt =
        new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Confirm_WithinExpiry_MarksSessionConfirmed()
    {
        var session = CreateSession();

        session.Confirm(CreatedAt.AddSeconds(30));

        Assert.Equal(PhoneVerificationState.Confirmed, session.State);
        Assert.Equal(CreatedAt.AddSeconds(30), session.ConfirmedAt);
    }

    [Fact]
    public void Confirm_AfterExpiry_ThrowsAndDoesNotConfirm()
    {
        var session = CreateSession();

        Assert.Throws<InvalidOperationException>(() => session.Confirm(CreatedAt.AddMinutes(2)));
        Assert.Equal(PhoneVerificationState.Pending, session.State);
    }

    [Fact]
    public void Expire_BeforeDeadline_Throws()
    {
        var session = CreateSession();

        Assert.Throws<InvalidOperationException>(() => session.Expire(CreatedAt.AddSeconds(30)));
        Assert.Equal(PhoneVerificationState.Pending, session.State);
    }

    [Fact]
    public void Expire_AtDeadline_MarksSessionExpired()
    {
        var session = CreateSession();

        session.Expire(CreatedAt.AddMinutes(1));

        Assert.Equal(PhoneVerificationState.Expired, session.State);
    }

    [Fact]
    public void ExpireFromProvider_BeforeLocalDeadline_MarksSessionExpired()
    {
        var session = CreateSession();

        session.ExpireFromProvider(CreatedAt.AddSeconds(10));

        Assert.Equal(PhoneVerificationState.Expired, session.State);
    }

    [Fact]
    public void AttachAccount_CannotRebindToAnotherAccount()
    {
        var session = CreateSession();
        var first = Guid.NewGuid();
        session.AttachAccount(first);

        Assert.Throws<InvalidOperationException>(() => session.AttachAccount(Guid.NewGuid()));
        Assert.Equal(first, session.AccountId);
    }

    [Fact]
    public void Polling_WithinOneSecond_IsRejected()
    {
        var session = CreateSession();
        session.MarkPolled(CreatedAt);

        Assert.Throws<InvalidOperationException>(() => session.MarkPolled(CreatedAt.AddMilliseconds(500)));
    }

    private static PhoneVerificationSession CreateSession() =>
        new(Guid.NewGuid(), "+79161234567", PhoneVerificationPurpose.Registration,
            CreatedAt, CreatedAt.AddMinutes(1), new string('A', 64));
}
