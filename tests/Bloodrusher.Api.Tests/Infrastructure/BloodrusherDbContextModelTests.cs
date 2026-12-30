using Bloodrusher.Api.Domain.Accounts;
using Bloodrusher.Api.Domain.Characters;
using Bloodrusher.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Bloodrusher.Api.Tests.Infrastructure;

public sealed class BloodrusherDbContextModelTests
{
    [Fact]
    public void Model_UsesSnakeCaseColumnsMatchingInitialMigration()
    {
        var options = new DbContextOptionsBuilder<BloodrusherDbContext>()
            .UseNpgsql("Host=localhost;Database=bloodrusher_test;Username=test;Password=test")
            .Options;
        using var context = new BloodrusherDbContext(options);
        var model = context.Model;

        AssertColumn<Account>(model, "accounts", nameof(Account.Id), "id");
        AssertColumn<Account>(model, "accounts", nameof(Account.PhoneE164), "phone_e164");
        AssertColumn<Account>(model, "accounts", nameof(Account.CreatedAt), "created_at");
        AssertColumn<Account>(model, "accounts", nameof(Account.DisplayNameNormalized), "display_name_normalized");
        AssertColumn<PhoneVerificationSession>(model, "phone_verification_sessions",
            nameof(PhoneVerificationSession.SessionSecretHash), "session_secret_hash");
        AssertColumn<PhoneVerificationSession>(model, "phone_verification_sessions",
            nameof(PhoneVerificationSession.LastPolledAt), "last_polled_at");
        AssertColumn<RefreshSession>(model, "refresh_sessions", nameof(RefreshSession.TokenHash), "token_hash");
        AssertColumn<Character>(model, "characters", nameof(Character.NameNormalized), "name_normalized");
        AssertColumn<Character>(model, "characters", nameof(Character.IsActive), "is_active");
        AssertColumn<RefreshSession>(model, "refresh_sessions",
            nameof(RefreshSession.ReplacedBySessionId), "replaced_by_session_id");
    }

    private static void AssertColumn<TEntity>(
        IModel model, string tableName, string propertyName, string expectedColumn)
        where TEntity : class
    {
        var entity = model.FindEntityType(typeof(TEntity));
        Assert.NotNull(entity);
        var table = StoreObjectIdentifier.Table(tableName, "public");
        var property = entity!.FindProperty(propertyName);
        Assert.NotNull(property);
        Assert.Equal(expectedColumn, property!.GetColumnName(table));
    }
}
