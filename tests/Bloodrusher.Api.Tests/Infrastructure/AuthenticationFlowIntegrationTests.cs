using Bloodrusher.Api.Application.Authentication;
using Bloodrusher.Api.Infrastructure.Persistence;
using Bloodrusher.Api.Infrastructure.Security;
using Bloodrusher.Api.Integrations.FlashCall;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Bloodrusher.Api.Tests.Infrastructure;

public sealed class AuthenticationFlowIntegrationTests
{
    [Fact]
    public async Task ConfirmedPhone_CreatesAccount_RotatesRefresh_AndDetectsReplay()
    {
        var connectionString = Environment.GetEnvironmentVariable("BLOODRUSHER_TEST_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var options = new DbContextOptionsBuilder<BloodrusherDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        await using var db = new BloodrusherDbContext(options);
        await db.Database.MigrateAsync();

        var now = new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
        var provider = new StubPhoneProvider();
        var issuer = new TokenIssuer(Options.Create(new TokenOptions
        {
            Issuer = "Bloodrusher.Tests",
            Audience = "Bloodrusher.Launcher.Tests",
            SigningKey = new string('T', 64),
            AccessTokenLifetimeMinutes = 10,
            RefreshTokenLifetimeDays = 30
        }));
        var service = new AuthenticationService(db, provider, issuer, new FixedTimeProvider(now));

        var phone = "+1" + Random.Shared.Next(1000000000, 1999999999).ToString();
        var started = await service.StartAsync(phone, CancellationToken.None);
        Assert.NotEqual(Guid.Empty, started.VerificationId);
        Assert.False(string.IsNullOrWhiteSpace(started.SessionSecret));

        var authenticated = await service.PollAsync(started.VerificationId, started.SessionSecret, CancellationToken.None);
        Assert.NotNull(authenticated);
        Assert.NotEqual(Guid.Empty, authenticated!.AccountId);

        var rotated = await service.RefreshAsync(authenticated.RefreshToken, CancellationToken.None);
        Assert.Equal(authenticated.AccountId, rotated.AccountId);
        Assert.NotEqual(authenticated.RefreshToken, rotated.RefreshToken);

        await Assert.ThrowsAsync<AuthenticationFlowException>(() =>
            service.RefreshAsync(authenticated.RefreshToken, CancellationToken.None));

        await Assert.ThrowsAsync<AuthenticationFlowException>(() =>
            service.RefreshAsync(rotated.RefreshToken, CancellationToken.None));

        Assert.Equal(1, await db.Accounts.CountAsync(x => x.PhoneE164 == phone));
    }

    private sealed class StubPhoneProvider : IPhoneVerificationProvider
    {
        private readonly string _id = Guid.NewGuid().ToString("N");

        public Task<PhoneVerificationStart> StartAsync(string e164Phone, CancellationToken cancellationToken) =>
            Task.FromResult(new PhoneVerificationStart(_id, "+12025550100", 120));

        public Task<PhoneVerificationResult> GetStatusAsync(string providerVerificationId, CancellationToken cancellationToken) =>
            Task.FromResult(new PhoneVerificationResult(PhoneVerificationStatus.Confirmed, 0));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
