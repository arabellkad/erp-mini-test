using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ErpMini.Accounting.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VatRateKinds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "reverse_charge",
                schema: "accounting",
                table: "posting_templates",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "vat_kind",
                schema: "accounting",
                table: "posting_templates",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            // Templates so far stored a plain rate. Map the Slovak rates valid since 2025 onto their kinds;
            // any other rate stays as a custom rate.
            migrationBuilder.Sql("""
                UPDATE accounting.posting_templates SET vat_kind = CASE vat_rate
                    WHEN 23 THEN 'Standard' WHEN 19 THEN 'Reduced' WHEN 5 THEN 'SecondReduced' WHEN 0 THEN 'Zero'
                    ELSE 'Custom' END
                WHERE vat_rate IS NOT NULL;
                UPDATE accounting.posting_templates SET vat_rate = NULL WHERE vat_kind <> 'Custom';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE accounting.posting_templates SET vat_rate = CASE vat_kind
                    WHEN 'Standard' THEN 23 WHEN 'Reduced' THEN 19 WHEN 'SecondReduced' THEN 5 WHEN 'Zero' THEN 0
                    ELSE vat_rate END
                WHERE vat_kind IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "reverse_charge",
                schema: "accounting",
                table: "posting_templates");

            migrationBuilder.DropColumn(
                name: "vat_kind",
                schema: "accounting",
                table: "posting_templates");
        }
    }
}
