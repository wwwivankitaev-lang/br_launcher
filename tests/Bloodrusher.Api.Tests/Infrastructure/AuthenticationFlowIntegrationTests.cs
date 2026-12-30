using Bloodrusher.Api.Application.Authentication;
using Bloodrusher.Api.Domain.Accounts;
using Bloodrusher.Api.Infrastructure.Persistence;
using Bloodrusher.Api.Infrastructure.Security;
using Bloodrusher.Api.Integrations.FlashCall;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Bloodrusher.Api.Tests.Infrastructure;

public sealed class AuthenticationFlowIntegrationTests
{
    [Fact]
    public async Task ConfirmedPhone_CreatesAccount_RotatesRefresh_AndDetectsReplayAcrossRequests()
    {
        var connectionString = Environment.GetEnvironmentVariable("BLOODRUSHER_TEST_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var options = new DbContextOptionsBuilder<BloodrusherDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        await using (var migrationContext = new BloodrusherDbContext(options))
            await migrationContext.Database.MigrateAsync();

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

        var phone = "+1" + Random.Shared.Next(1000000000, 1999999999).ToString();
        StartPhoneVerificationResponse started;
        await using (var startContext = new BloodrusherDbContext(options))
            started = await CreateService(startContext, provider, issuer, now)
                .StartAsync(phone, CancellationToken.None);

        Assert.NotEqual(Guid.Empty, started.VerificationId);
        Assert.False(string.IsNullOrWhiteSpace(started.SessionSecret));

        await using (var wrongSecretContext = new BloodrusherDbContext(options))
        {
            var wrongSecretService = CreateService(wrongSecretContext, provider, issuer, now);
            await Assert.ThrowsAsync<AuthenticationFlowException>(() =>
                wrongSecretService.PollAsync(started.VerificationId, "wrong-secret", CancellationToken.None));
        }

        AuthTokenResponse authenticated;
        await using (var pollContext = new BloodrusherDbContext(options))
        {
            authenticated = (await CreateService(pollContext, provider, issuer, now)
                .PollAsync(started.VerificationId, started.SessionSecret, CancellationToken.None))!;
        }

        Assert.NotNull(authenticated);
        Assert.NotEqual(Guid.Empty, authenticated.AccountId);

        AuthTokenResponse rotated;
        await using (var refreshContext = new BloodrusherDbContext(options))
        {
            rotated = await CreateService(refreshContext, provider, issuer, now)
                .RefreshAsync(authenticated.RefreshToken, CancellationToken.None);
        }

        Assert.Equal(authenticated.AccountId, rotated.AccountId);
        Assert.NotEqual(authenticated.RefreshToken, rotated.RefreshToken);

        await using (var replayContext = new BloodrusherDbContext(options))
        {
            await Assert.ThrowsAsync<AuthenticationFlowException>(() =>
                CreateService(replayContext, provider, issuer, now)
                    .RefreshAsync(authenticated.RefreshToken, CancellationToken.None));
        }

        await using (var verificationContext = new BloodrusherDbContext(options))
        {
            var rotatedHash = issuer.HashRefreshToken(rotated.RefreshToken);
            var storedReplacement = await verificationContext.RefreshSessions.AsNoTracking()
                .SingleAsync(x => x.TokenHash == rotatedHash);
            Assert.NotNull(storedReplacement.RevokedAt);
        }

        await using (var revokedContext = new BloodrusherDbContext(options))
        {
            await Assert.ThrowsAsync<AuthenticationFlowException>(() =>
                CreateService(revokedContext, provider, issuer, now)
                    .RefreshAsync(rotated.RefreshToken, CancellationToken.None));
        }

        await using (var assertionContext = new BloodrusherDbContext(options))
            Assert.Equal(1, await assertionContext.Accounts.CountAsync(x => x.PhoneE164 == phone));
    }


    [Fact]
    public async Task RevokeAll_InvalidatesEveryRefreshSessionForAccount()
    {
        var connectionString = Environment.GetEnvironmentVariable("BLOODRUSHER_TEST_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));
        var options = new DbContextOptionsBuilder<BloodrusherDbContext>().UseNpgsql(connectionString).Options;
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
        var phone = "+1" + Random.Shared.Next(1000000000, 1999999999).ToString();

        AuthTokenResponse tokens;
        await using (var context = new BloodrusherDbContext(options))
        {
            await context.Database.MigrateAsync();
            var service = CreateService(context, provider, issuer, now);
            var started = await service.StartAsync(phone, CancellationToken.None);
            tokens = (await service.PollAsync(started.VerificationId, started.SessionSecret, CancellationToken.None))!;
        }

        await using (var context = new BloodrusherDbContext(options))
            await CreateService(context, provider, issuer, now).RevokeAllAsync(tokens.AccountId, CancellationToken.None);

        await using (var context = new BloodrusherDbContext(options))
            await Assert.ThrowsAsync<AuthenticationFlowException>(() =>
                CreateService(context, provider, issuer, now).RefreshAsync(tokens.RefreshToken, CancellationToken.None));
    }


    [Fact]
    public async Task ConcurrentRefreshReplay_RevokesEntireTokenFamily()
    {
        var connectionString = Environment.GetEnvironmentVariable("BLOODRUSHER_TEST_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));
        var options = new DbContextOptionsBuilder<BloodrusherDbContext>().UseNpgsql(connectionString).Options;
        var now = DateTimeOffset.UtcNow;
        var provider = new StubPhoneProvider();
        var issuer = new TokenIssuer(Options.Create(new TokenOptions
        {
            Issuer = "Bloodrusher.Tests",
            Audience = "Bloodrusher.Launcher.Tests",
            SigningKey = new string('T', 64),
            AccessTokenLifetimeMinutes = 10,
            RefreshTokenLifetimeDays = 30
        }));
        var phone = "+1" + Random.Shared.Next(1000000000, 1999999999).ToString();

        AuthTokenResponse tokens;
        await using (var context = new BloodrusherDbContext(options))
        {
            await context.Database.MigrateAsync();
            var service = CreateService(context, provider, issuer, now);
            var started = await service.StartAsync(phone, CancellationToken.None);
            tokens = (await service.PollAsync(started.VerificationId, started.SessionSecret, CancellationToken.None))!;
        }

        async Task<bool> AttemptRefreshAsync()
        {
            await using var context = new BloodrusherDbContext(options);
            try
            {
                await CreateService(context, provider, issuer, now)
                    .RefreshAsync(tokens.RefreshToken, CancellationToken.None);
                return true;
            }
            catch (AuthenticationFlowException)
            {
                return false;
            }
        }

        var results = await Task.WhenAll(AttemptRefreshAsync(), AttemptRefreshAsync());
        Assert.Contains(true, results);

        var initialHash = issuer.HashRefreshToken(tokens.RefreshToken);
        await using var verify = new BloodrusherDbContext(options);
        var original = await verify.RefreshSessions.AsNoTracking().SingleAsync(x => x.TokenHash == initialHash);
        var activeFamilySessions = await verify.RefreshSessions.AsNoTracking()
            .CountAsync(x => x.AccountId == original.AccountId && x.FamilyId == original.FamilyId && x.RevokedAt == null);
        Assert.Equal(0, activeFamilySessions);
    }


    [Fact]
    public async Task PhoneChange_RequiresVerificationAndUpdatesExistingAccount()
    {
        var connectionString = Environment.GetEnvironmentVariable("BLOODRUSHER_TEST_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));
        var options = new DbContextOptionsBuilder<BloodrusherDbContext>().UseNpgsql(connectionString).Options;
        var now = DateTimeOffset.UtcNow;
        var accountId = Guid.NewGuid();
        var oldPhone = "+1" + Random.Shared.Next(1000000000, 1999999999).ToString();
        var newPhone = "+1" + Random.Shared.Next(1000000000, 1999999999).ToString();

        await using (var setup = new BloodrusherDbContext(options))
        {
            await setup.Database.MigrateAsync();
            var account = new Account(accountId, now);
            account.SetVerifiedPhone(oldPhone, now);
            setup.Accounts.Add(account);
            await setup.SaveChangesAsync();
        }

        var provider = new StubPhoneProvider();
        var issuer = new TokenIssuer(Options.Create(new TokenOptions
        {
            Issuer = "Bloodrusher.Tests",
            Audience = "Bloodrusher.Launcher.Tests",
            SigningKey = new string('T', 64),
            AccessTokenLifetimeMinutes = 10,
            RefreshTokenLifetimeDays = 30
        }));

        AuthTokenResponse tokens;
        await using (var context = new BloodrusherDbContext(options))
        {
            var service = CreateService(context, provider, issuer, now);
            var started = await service.StartPhoneChangeAsync(accountId, newPhone, CancellationToken.None);
            tokens = (await service.PollAsync(started.VerificationId, started.SessionSecret, CancellationToken.None))!;
        }

        Assert.Equal(accountId, tokens.AccountId);
        await using var verify = new BloodrusherDbContext(options);
        var accountAfter = await verify.Accounts.AsNoTracking().SingleAsync(x => x.Id == accountId);
        Assert.Equal(newPhone, accountAfter.PhoneE164);
        Assert.NotEqual(oldPhone, accountAfter.PhoneE164);
    }

    private static AuthenticationService CreateService(
        BloodrusherDbContext db, IPhoneVerificationProvider provider, ITokenIssuer issuer, DateTimeOffset now) =>
        new(db, provider, issuer, new FixedTimeProvider(now));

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
