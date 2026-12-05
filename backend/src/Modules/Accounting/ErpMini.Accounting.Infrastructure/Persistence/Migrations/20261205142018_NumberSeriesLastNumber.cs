using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ErpMini.Accounting.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NumberSeriesLastNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "last_number",
                schema: "accounting",
                table: "number_series",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // The highest number already given to a document of the series (under its current prefix);
            // a series whose next number was set at or below it continues after it.
            migrationBuilder.Sql("""
                UPDATE accounting.number_series s SET last_number = COALESCE((
                    SELECT max(substring(e.number FROM length(s.prefix) + 1)::integer)
                    FROM accounting.journal_entries e
                    WHERE e.fiscal_year_id = s.fiscal_year_id AND e.document_type = s.document_type
                      AND e.number IS NOT NULL AND left(e.number, length(s.prefix)) = s.prefix
                      AND substring(e.number FROM length(s.prefix) + 1) ~ '^[0-9]{1,9}$'), 0);
                UPDATE accounting.number_series SET next_number = last_number + 1 WHERE next_number <= last_number;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "last_number",
                schema: "accounting",
                table: "number_series");
        }
    }
}
