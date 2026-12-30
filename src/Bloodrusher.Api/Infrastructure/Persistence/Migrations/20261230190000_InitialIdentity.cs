using Bloodrusher.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Bloodrusher.Api.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BloodrusherDbContext))]
[Migration("20261230190000_InitialIdentity")]
public sealed class InitialIdentity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "accounts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                phone_e164 = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                phone_verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                email_normalized = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                email_verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                display_name = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("pk_accounts", x => x.id));

        migrationBuilder.CreateTable(
            name: "phone_verification_sessions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: true),
                phone_e164 = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                purpose = table.Column<int>(type: "integer", nullable: false),
                state = table.Column<int>(type: "integer", nullable: false),
                provider_verification_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                provider_call_to = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                requester_fingerprint = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_polled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_phone_verification_sessions", x => x.id);
                table.ForeignKey("fk_phone_verification_sessions_accounts_account_id", x => x.account_id,
                    "accounts", "id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "refresh_sessions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                family_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                replaced_by_session_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_refresh_sessions", x => x.id);
                table.ForeignKey("fk_refresh_sessions_accounts_account_id", x => x.account_id,
                    "accounts", "id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex("ix_accounts_phone_e164", "accounts", "phone_e164", unique: true,
            filter: "\"phone_e164\" IS NOT NULL");
        migrationBuilder.CreateIndex("ix_accounts_email_normalized", "accounts", "email_normalized", unique: true,
            filter: "\"email_normalized\" IS NOT NULL");
        migrationBuilder.CreateIndex("ix_phone_verification_sessions_phone_e164_created_at",
            "phone_verification_sessions", new[] { "phone_e164", "created_at" });
        migrationBuilder.CreateIndex("ix_phone_verification_sessions_provider_verification_id",
            "phone_verification_sessions", "provider_verification_id", unique: true,
            filter: "\"provider_verification_id\" IS NOT NULL");
        migrationBuilder.CreateIndex("ix_phone_verification_sessions_account_id",
            "phone_verification_sessions", "account_id");
        migrationBuilder.CreateIndex("ix_refresh_sessions_token_hash", "refresh_sessions", "token_hash", unique: true);
        migrationBuilder.CreateIndex("ix_refresh_sessions_account_id_family_id",
            "refresh_sessions", new[] { "account_id", "family_id" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "phone_verification_sessions");
        migrationBuilder.DropTable(name: "refresh_sessions");
        migrationBuilder.DropTable(name: "accounts");
    }
}
