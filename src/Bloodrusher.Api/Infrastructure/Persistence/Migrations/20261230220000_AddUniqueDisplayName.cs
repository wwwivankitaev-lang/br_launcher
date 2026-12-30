using Bloodrusher.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Bloodrusher.Api.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BloodrusherDbContext))]
[Migration("20261230220000_AddUniqueDisplayName")]
public sealed class AddUniqueDisplayName : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "display_name_normalized",
            schema: "public",
            table: "accounts",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.Sql("""
            UPDATE public.accounts
            SET display_name_normalized = upper(display_name)
            WHERE display_name IS NOT NULL;
            """);

        migrationBuilder.CreateIndex(
            name: "ix_accounts_display_name_normalized",
            schema: "public",
            table: "accounts",
            column: "display_name_normalized",
            unique: true,
            filter: "\"display_name_normalized\" IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_accounts_display_name_normalized",
            schema: "public",
            table: "accounts");

        migrationBuilder.DropColumn(
            name: "display_name_normalized",
            schema: "public",
            table: "accounts");
    }
}
