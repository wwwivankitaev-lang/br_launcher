using Bloodrusher.Api.Application.Accounts;
using Bloodrusher.Api.Domain.Accounts;
using Bloodrusher.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Bloodrusher.Api.Tests.Infrastructure;

public sealed class AccountProfileIntegrationTests
{
    [Fact]
    public async Task Profile_UpdateRequiresCurrentVersion_AndRejectsStaleWrite()
    {
        var connectionString = Environment.GetEnvironmentVariable("BLOODRUSHER_TEST_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));
        var options = new DbContextOptionsBuilder<BloodrusherDbContext>().UseNpgsql(connectionString).Options;
        var now = DateTimeOffset.UtcNow;
        var accountId = Guid.NewGuid();

        await using (var setup = new BloodrusherDbContext(options))
        {
            await setup.Database.MigrateAsync();
            setup.Accounts.Add(new Account(accountId, now));
            await setup.SaveChangesAsync();
        }

        ProfileResponse initial;
        await using (var read = new BloodrusherDbContext(options))
            initial = await new AccountService(read, TimeProvider.System).GetProfileAsync(accountId, CancellationToken.None);

        ProfileResponse updated;
        await using (var update = new BloodrusherDbContext(options))
            updated = await new AccountService(update, TimeProvider.System)
                .UpdateProfileAsync(accountId, new UpdateProfileRequest("BloodrusherPlayer", initial.UpdatedAt), CancellationToken.None);

        Assert.Equal("BloodrusherPlayer", updated.DisplayName);
        Assert.True(updated.UpdatedAt >= initial.UpdatedAt);

        var secondAccountId = Guid.NewGuid();
        await using (var setupSecond = new BloodrusherDbContext(options))
        {
            setupSecond.Accounts.Add(new Account(secondAccountId, now));
            await setupSecond.SaveChangesAsync();
        }

        ProfileResponse secondProfile;
        await using (var readSecond = new BloodrusherDbContext(options))
            secondProfile = await new AccountService(readSecond, TimeProvider.System)
                .GetProfileAsync(secondAccountId, CancellationToken.None);

        await using (var duplicate = new BloodrusherDbContext(options))
        {
            var service = new AccountService(duplicate, TimeProvider.System);
            var error = await Assert.ThrowsAsync<AccountFlowException>(() =>
                service.UpdateProfileAsync(secondAccountId,
                    new UpdateProfileRequest("bloodrusherplayer", secondProfile.UpdatedAt), CancellationToken.None));
            Assert.Equal(409, error.StatusCode);
        }

        await using (var stale = new BloodrusherDbContext(options))
        {
            var service = new AccountService(stale, TimeProvider.System);
            var error = await Assert.ThrowsAsync<AccountFlowException>(() =>
                service.UpdateProfileAsync(accountId,
                    new UpdateProfileRequest("StaleUpdate", initial.UpdatedAt), CancellationToken.None));
            Assert.Equal(409, error.StatusCode);
        }
    }
}
