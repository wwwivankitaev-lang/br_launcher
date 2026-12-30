using Bloodrusher.Api.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Bloodrusher.Api.Infrastructure.Persistence;

public sealed class BloodrusherDbContext(DbContextOptions<BloodrusherDbContext> options)
    : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<PhoneVerificationSession> PhoneVerificationSessions => Set<PhoneVerificationSession>();
    public DbSet<RefreshSession> RefreshSessions => Set<RefreshSession>();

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
            entity.Property(x => x.IsActive).HasColumnName("is_active");
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
            entity.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            entity.Property(x => x.EmailNormalized).HasMaxLength(254);
            entity.Property(x => x.DisplayName).HasMaxLength(32);
            entity.HasIndex(x => x.PhoneE164).IsUnique().HasFilter("\"phone_e164\" IS NOT NULL");
            entity.HasIndex(x => x.EmailNormalized).IsUnique().HasFilter("\"email_normalized\" IS NOT NULL");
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
            entity.Property(x => x.RequesterFingerprint).HasColumnName("requester_fingerprint").HasMaxLength(128).IsRequired();
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
            entity.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            entity.Property(x => x.ConfirmedAt).HasColumnName("confirmed_at");
            entity.Property(x => x.LastPolledAt).HasColumnName("last_polled_at").IsConcurrencyToken();
            entity.HasIndex(x => new { x.PhoneE164, x.CreatedAt });
            entity.HasIndex(x => x.ProviderVerificationId).IsUnique()
                .HasFilter("\"provider_verification_id\" IS NOT NULL");
            entity.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RefreshSession>(entity =>
        {
            entity.ToTable("refresh_sessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AccountId).HasColumnName("account_id");
            entity.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
            entity.Property(x => x.FamilyId).HasColumnName("family_id").HasMaxLength(64).IsRequired();
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
            entity.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            entity.Property(x => x.RevokedAt).HasColumnName("revoked_at").IsConcurrencyToken();
            entity.Property(x => x.ReplacedBySessionId).HasColumnName("replaced_by_session_id");
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => new { x.AccountId, x.FamilyId });
            entity.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
