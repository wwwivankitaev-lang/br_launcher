using Bloodrusher.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Bloodrusher.Api.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BloodrusherDbContext))]
[Migration("20261230230000_AddCharacters")]
public sealed class AddCharacters : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "characters",
            schema: "public",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                name_normalized = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                skin_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_characters", x => x.id);
                table.ForeignKey("fk_characters_accounts_account_id", x => x.account_id,
                    "accounts", "id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_characters_account_id_name_normalized",
            schema: "public",
            table: "characters",
            columns: new[] { "account_id", "name_normalized" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_characters_one_active_per_account",
            schema: "public",
            table: "characters",
            column: "account_id",
            unique: true,
            filter: "\"is_active\" = TRUE");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "characters", schema: "public");
}
