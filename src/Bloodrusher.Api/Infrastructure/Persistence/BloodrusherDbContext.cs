using Bloodrusher.Api.Domain.Accounts;
using Bloodrusher.Api.Domain.Characters;
using Microsoft.EntityFrameworkCore;

namespace Bloodrusher.Api.Infrastructure.Persistence;

public sealed class BloodrusherDbContext(DbContextOptions<BloodrusherDbContext> options)
    : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<PhoneVerificationSession> PhoneVerificationSessions => Set<PhoneVerificationSession>();
    public DbSet<RefreshSession> RefreshSessions => Set<RefreshSession>();
    public DbSet<Character> Characters => Set<Character>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("public");

        modelBuilder.Entity<Account>(entity =>
        {
            entity.ToTable("accounts");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.PhoneE164).HasColumnName("phone_e164").HasMaxLength(16);
            entity.Property(x => x.PhoneVerifiedAt).HasColumnName("phone_verified_at");
            entity.Property(x => x.EmailNormalized).HasColumnName("email_normalized").HasMaxLength(254);
            entity.Property(x => x.EmailVerifiedAt).HasColumnName("email_verified_at");
            entity.Property(x => x.DisplayName).HasColumnName("display_name").HasMaxLength(32);
            entity.Property(x => x.DisplayNameNormalized).HasColumnName("display_name_normalized").HasMaxLength(32);
            entity.HasIndex(x => x.DisplayNameNormalized).HasDatabaseName("ix_accounts_display_name_normalized").IsUnique()
                .HasFilter("\"display_name_normalized\" IS NOT NULL");
            entity.Property(x => x.IsActive).HasColumnName("is_active");
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
            entity.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsConcurrencyToken();
            entity.HasIndex(x => x.PhoneE164).HasDatabaseName("ix_accounts_phone_e164").IsUnique().HasFilter("\"phone_e164\" IS NOT NULL");
            entity.HasIndex(x => x.EmailNormalized).HasDatabaseName("ix_accounts_email_normalized").IsUnique().HasFilter("\"email_normalized\" IS NOT NULL");
        });

        modelBuilder.Entity<PhoneVerificationSession>(entity =>
        {
            entity.ToTable("phone_verification_sessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.AccountId).HasColumnName("account_id");
            entity.Property(x => x.PhoneE164).HasColumnName("phone_e164").HasMaxLength(16).IsRequired();
            entity.Property(x => x.Purpose).HasColumnName("purpose");
            entity.Property(x => x.State).HasColumnName("state").IsConcurrencyToken();
            entity.Property(x => x.ProviderVerificationId).HasColumnName("provider_verification_id").HasMaxLength(128);
            entity.Property(x => x.ProviderCallTo).HasColumnName("provider_call_to").HasMaxLength(32);
            entity.Property(x => x.SessionSecretHash).HasColumnName("session_secret_hash").HasMaxLength(128).IsRequired();
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
            entity.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            entity.Property(x => x.ConfirmedAt).HasColumnName("confirmed_at");
            entity.Property(x => x.LastPolledAt).HasColumnName("last_polled_at").IsConcurrencyToken();
            entity.HasIndex(x => new { x.PhoneE164, x.CreatedAt }).HasDatabaseName("ix_phone_verification_sessions_phone_e164_created_at");
            entity.HasIndex(x => x.ProviderVerificationId).HasDatabaseName("ix_phone_verification_sessions_provider_verification_id").IsUnique()
                .HasFilter("\"provider_verification_id\" IS NOT NULL");
            entity.HasIndex(x => x.AccountId).HasDatabaseName("ix_phone_verification_sessions_account_id");
            entity.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Character>(entity =>
        {
            entity.ToTable("characters");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.AccountId).HasColumnName("account_id");
            entity.Property(x => x.Name).HasColumnName("name").HasMaxLength(24).IsRequired();
            entity.Property(x => x.NameNormalized).HasColumnName("name_normalized").HasMaxLength(24).IsRequired();
            entity.Property(x => x.SkinId).HasColumnName("skin_id");
            entity.Property(x => x.IsActive).HasColumnName("is_active");
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
            entity.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsConcurrencyToken();
            entity.HasIndex(x => new { x.AccountId, x.NameNormalized })
                .HasDatabaseName("ix_characters_account_id_name_normalized").IsUnique();
            entity.HasIndex(x => x.AccountId)
                .HasDatabaseName("ix_characters_one_active_per_account").IsUnique()
                .HasFilter("\"is_active\" = TRUE");
            entity.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RefreshSession>(entity =>
        {
            entity.ToTable("refresh_sessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.AccountId).HasColumnName("account_id");
            entity.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
            entity.Property(x => x.FamilyId).HasColumnName("family_id").HasMaxLength(64).IsRequired();
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
            entity.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            entity.Property(x => x.RevokedAt).HasColumnName("revoked_at").IsConcurrencyToken();
            entity.Property(x => x.ReplacedBySessionId).HasColumnName("replaced_by_session_id");
            entity.HasIndex(x => x.TokenHash).HasDatabaseName("ix_refresh_sessions_token_hash").IsUnique();
            entity.HasIndex(x => new { x.AccountId, x.FamilyId }).HasDatabaseName("ix_refresh_sessions_account_id_family_id");
            entity.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
