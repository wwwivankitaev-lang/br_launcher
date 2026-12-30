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
            entity.Property(x => x.PhoneE164).HasMaxLength(16);
            entity.Property(x => x.EmailNormalized).HasMaxLength(254);
            entity.Property(x => x.DisplayName).HasMaxLength(32);
            entity.HasIndex(x => x.PhoneE164).IsUnique().HasFilter("\"phone_e164\" IS NOT NULL");
            entity.HasIndex(x => x.EmailNormalized).IsUnique().HasFilter("\"email_normalized\" IS NOT NULL");
        });

        modelBuilder.Entity<PhoneVerificationSession>(entity =>
        {
            entity.ToTable("phone_verification_sessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PhoneE164).HasMaxLength(16).IsRequired();
            entity.Property(x => x.ProviderVerificationId).HasMaxLength(128);
            entity.Property(x => x.ProviderCallTo).HasMaxLength(32);
            entity.Property(x => x.RequesterFingerprint).HasMaxLength(128).IsRequired();
            entity.Property(x => x.State).IsConcurrencyToken();
            entity.Property(x => x.LastPolledAt).IsConcurrencyToken();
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
            entity.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            entity.Property(x => x.FamilyId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.RevokedAt).IsConcurrencyToken();
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => new { x.AccountId, x.FamilyId });
            entity.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
