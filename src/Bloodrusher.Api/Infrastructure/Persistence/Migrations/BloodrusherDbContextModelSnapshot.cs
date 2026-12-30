using Bloodrusher.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Bloodrusher.Api.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BloodrusherDbContext))]
public sealed class BloodrusherDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("public");
        modelBuilder.HasAnnotation("ProductVersion", "10.0.16");
        modelBuilder.HasAnnotation("Relational:MaxIdentifierLength", 63);

        modelBuilder.Entity("Bloodrusher.Api.Domain.Accounts.Account", entity =>
        {
            entity.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            entity.Property<string>("PhoneE164").HasMaxLength(16).HasColumnType("character varying(16)").HasColumnName("phone_e164");
            entity.Property<DateTimeOffset?>("PhoneVerifiedAt").HasColumnType("timestamp with time zone").HasColumnName("phone_verified_at");
            entity.Property<string>("EmailNormalized").HasMaxLength(254).HasColumnType("character varying(254)").HasColumnName("email_normalized");
            entity.Property<DateTimeOffset?>("EmailVerifiedAt").HasColumnType("timestamp with time zone").HasColumnName("email_verified_at");
            entity.Property<string>("DisplayName").HasMaxLength(32).HasColumnType("character varying(32)").HasColumnName("display_name");
            entity.Property<string>("DisplayNameNormalized").HasMaxLength(32).HasColumnType("character varying(32)").HasColumnName("display_name_normalized");
            entity.Property<bool>("IsActive").HasColumnType("boolean").HasColumnName("is_active");
            entity.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at");
            entity.Property<DateTimeOffset>("UpdatedAt").IsConcurrencyToken().HasColumnType("timestamp with time zone").HasColumnName("updated_at");
            entity.HasKey("Id");
            entity.HasIndex("PhoneE164").IsUnique().HasDatabaseName("ix_accounts_phone_e164").HasFilter("\"phone_e164\" IS NOT NULL");
            entity.HasIndex("EmailNormalized").IsUnique().HasDatabaseName("ix_accounts_email_normalized").HasFilter("\"email_normalized\" IS NOT NULL");
            entity.HasIndex("DisplayNameNormalized").IsUnique().HasDatabaseName("ix_accounts_display_name_normalized").HasFilter("\"display_name_normalized\" IS NOT NULL");
            entity.ToTable("accounts", "public");
        });

        modelBuilder.Entity("Bloodrusher.Api.Domain.Accounts.PhoneVerificationSession", entity =>
        {
            entity.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            entity.Property<Guid?>("AccountId").HasColumnType("uuid").HasColumnName("account_id");
            entity.Property<string>("PhoneE164").IsRequired().HasMaxLength(16).HasColumnType("character varying(16)").HasColumnName("phone_e164");
            entity.Property<int>("Purpose").HasColumnType("integer").HasColumnName("purpose");
            entity.Property<int>("State").IsConcurrencyToken().HasColumnType("integer").HasColumnName("state");
            entity.Property<string>("ProviderVerificationId").HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("provider_verification_id");
            entity.Property<string>("ProviderCallTo").HasMaxLength(32).HasColumnType("character varying(32)").HasColumnName("provider_call_to");
            entity.Property<string>("SessionSecretHash").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("session_secret_hash");
            entity.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at");
            entity.Property<DateTimeOffset>("ExpiresAt").HasColumnType("timestamp with time zone").HasColumnName("expires_at");
            entity.Property<DateTimeOffset?>("ConfirmedAt").HasColumnType("timestamp with time zone").HasColumnName("confirmed_at");
            entity.Property<DateTimeOffset?>("LastPolledAt").IsConcurrencyToken().HasColumnType("timestamp with time zone").HasColumnName("last_polled_at");
            entity.HasKey("Id");
            entity.HasIndex("AccountId").HasDatabaseName("ix_phone_verification_sessions_account_id");
            entity.HasIndex("PhoneE164", "CreatedAt").HasDatabaseName("ix_phone_verification_sessions_phone_e164_created_at");
            entity.HasIndex("ProviderVerificationId").IsUnique().HasDatabaseName("ix_phone_verification_sessions_provider_verification_id").HasFilter("\"provider_verification_id\" IS NOT NULL");
            entity.HasOne("Bloodrusher.Api.Domain.Accounts.Account", null).WithMany().HasForeignKey("AccountId").OnDelete(DeleteBehavior.Restrict);
            entity.ToTable("phone_verification_sessions", "public");
        });

        modelBuilder.Entity("Bloodrusher.Api.Domain.Characters.Character", entity =>
        {
            entity.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            entity.Property<Guid>("AccountId").HasColumnType("uuid").HasColumnName("account_id");
            entity.Property<string>("Name").IsRequired().HasMaxLength(24).HasColumnType("character varying(24)").HasColumnName("name");
            entity.Property<string>("NameNormalized").IsRequired().HasMaxLength(24).HasColumnType("character varying(24)").HasColumnName("name_normalized");
            entity.Property<Guid?>("SkinId").HasColumnType("uuid").HasColumnName("skin_id");
            entity.Property<bool>("IsActive").HasColumnType("boolean").HasColumnName("is_active");
            entity.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at");
            entity.Property<DateTimeOffset>("UpdatedAt").IsConcurrencyToken().HasColumnType("timestamp with time zone").HasColumnName("updated_at");
            entity.HasKey("Id");
            entity.HasIndex("AccountId", "NameNormalized").IsUnique().HasDatabaseName("ix_characters_account_id_name_normalized");
            entity.HasIndex("AccountId").IsUnique().HasDatabaseName("ix_characters_one_active_per_account").HasFilter("\"is_active\" = TRUE");
            entity.HasOne("Bloodrusher.Api.Domain.Accounts.Account", null).WithMany().HasForeignKey("AccountId").OnDelete(DeleteBehavior.Cascade);
            entity.ToTable("characters", "public");
        });

        modelBuilder.Entity("Bloodrusher.Api.Domain.Accounts.RefreshSession", entity =>
        {
            entity.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            entity.Property<Guid>("AccountId").HasColumnType("uuid").HasColumnName("account_id");
            entity.Property<string>("TokenHash").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("token_hash");
            entity.Property<string>("FamilyId").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)").HasColumnName("family_id");
            entity.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at");
            entity.Property<DateTimeOffset>("ExpiresAt").HasColumnType("timestamp with time zone").HasColumnName("expires_at");
            entity.Property<DateTimeOffset?>("RevokedAt").IsConcurrencyToken().HasColumnType("timestamp with time zone").HasColumnName("revoked_at");
            entity.Property<Guid?>("ReplacedBySessionId").HasColumnType("uuid").HasColumnName("replaced_by_session_id");
            entity.HasKey("Id");
            entity.HasIndex("TokenHash").IsUnique().HasDatabaseName("ix_refresh_sessions_token_hash");
            entity.HasIndex("AccountId", "FamilyId").HasDatabaseName("ix_refresh_sessions_account_id_family_id");
            entity.HasOne("Bloodrusher.Api.Domain.Accounts.Account", null).WithMany().HasForeignKey("AccountId").OnDelete(DeleteBehavior.Cascade);
            entity.ToTable("refresh_sessions", "public");
        });
    }
}
