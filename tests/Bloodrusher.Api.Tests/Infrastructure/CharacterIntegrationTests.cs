using Bloodrusher.Api.Application.Characters;
using Bloodrusher.Api.Domain.Accounts;
using Bloodrusher.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Bloodrusher.Api.Tests.Infrastructure;

public sealed class CharacterIntegrationTests
{
    [Fact]
    public async Task CharacterLifecycle_MaintainsSingleActiveCharacterAndOwnership()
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

        CharacterResponse first;
        CharacterResponse second;
        await using (var create = new BloodrusherDbContext(options))
        {
            var service = new CharacterService(create, TimeProvider.System);
            first = await service.CreateAsync(accountId, "Main", CancellationToken.None);
            second = await service.CreateAsync(accountId, "Builder", CancellationToken.None);
        }

        Assert.True(first.IsActive);
        Assert.False(second.IsActive);

        await using (var activate = new BloodrusherDbContext(options))
            second = await new CharacterService(activate, TimeProvider.System)
                .SetActiveAsync(accountId, second.CharacterId, CancellationToken.None);

        Assert.True(second.IsActive);

        await using (var verify = new BloodrusherDbContext(options))
        {
            Assert.Equal(1, await verify.Characters.CountAsync(x => x.AccountId == accountId && x.IsActive));
            var service = new CharacterService(verify, TimeProvider.System);
            await Assert.ThrowsAsync<CharacterFlowException>(() =>
                service.RenameAsync(Guid.NewGuid(), second.CharacterId,
                    new RenameCharacterRequest("OtherOwner", second.UpdatedAt), CancellationToken.None));
        }

        await using (var delete = new BloodrusherDbContext(options))
            await new CharacterService(delete, TimeProvider.System)
                .DeleteAsync(accountId, second.CharacterId, CancellationToken.None);

        await using (var final = new BloodrusherDbContext(options))
        {
            var characters = await final.Characters.Where(x => x.AccountId == accountId).ToListAsync();
            Assert.Single(characters);
            Assert.Equal(first.CharacterId, characters[0].Id);
            Assert.True(characters[0].IsActive);
        }
    }

    [Fact]
    public async Task CharacterNames_AreUniqueWithoutRegardToCase()
    {
        var connectionString = Environment.GetEnvironmentVariable("BLOODRUSHER_TEST_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));
        var options = new DbContextOptionsBuilder<BloodrusherDbContext>().UseNpgsql(connectionString).Options;
        var accountId = Guid.NewGuid();

        await using (var setup = new BloodrusherDbContext(options))
        {
            await setup.Database.MigrateAsync();
            setup.Accounts.Add(new Account(accountId, DateTimeOffset.UtcNow));
            await setup.SaveChangesAsync();
        }

        await using (var context = new BloodrusherDbContext(options))
        {
            var service = new CharacterService(context, TimeProvider.System);
            await service.CreateAsync(accountId, "Explorer", CancellationToken.None);
        }

        await using (var context = new BloodrusherDbContext(options))
        {
            var service = new CharacterService(context, TimeProvider.System);
            await Assert.ThrowsAsync<CharacterFlowException>(() =>
                service.CreateAsync(accountId, "explorer", CancellationToken.None));
        }
    }
}
