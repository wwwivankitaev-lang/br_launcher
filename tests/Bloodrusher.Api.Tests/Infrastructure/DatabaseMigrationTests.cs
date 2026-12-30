using Bloodrusher.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Bloodrusher.Api.Tests.Infrastructure;

public sealed class DatabaseMigrationTests
{
    [Fact]
    public async Task Migrate_CreatesIdentitySchemaAndRecordsMigration()
    {
        var connectionString = Environment.GetEnvironmentVariable("BLOODRUSHER_TEST_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString),
            "BLOODRUSHER_TEST_CONNECTION_STRING must be configured by the integration-test job.");

        var options = new DbContextOptionsBuilder<BloodrusherDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        await using var context = new BloodrusherDbContext(options);
        await context.Database.MigrateAsync();

        var applied = await context.Database.GetAppliedMigrationsAsync();
        Assert.Contains("20261230190000_InitialIdentity", applied);
        Assert.Contains("20261230220000_AddUniqueDisplayName", applied);
        Assert.Contains("20261230230000_AddCharacters", applied);

        Assert.True(await context.Database.CanConnectAsync());
        Assert.NotNull(context.Model.FindEntityType("Bloodrusher.Api.Domain.Accounts.Account"));
        Assert.NotNull(context.Model.FindEntityType("Bloodrusher.Api.Domain.Accounts.PhoneVerificationSession"));
        Assert.NotNull(context.Model.FindEntityType("Bloodrusher.Api.Domain.Accounts.RefreshSession"));
        Assert.NotNull(context.Model.FindEntityType("Bloodrusher.Api.Domain.Characters.Character"));
    }
}
