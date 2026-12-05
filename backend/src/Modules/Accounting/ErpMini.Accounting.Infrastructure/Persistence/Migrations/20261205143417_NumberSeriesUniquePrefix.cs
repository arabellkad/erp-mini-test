using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ErpMini.Accounting.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NumberSeriesUniquePrefix : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Series of one year that share a prefix: the one that has numbered the most documents keeps
            // it; the others get "<document type>-<prefix>", unique because document types are unique per year.
            migrationBuilder.Sql("""
                UPDATE accounting.number_series s SET prefix = left(d.document_type || '-' || d.prefix, 20)
                FROM (
                    SELECT id, document_type, prefix, row_number() OVER (
                        PARTITION BY fiscal_year_id, prefix ORDER BY last_number DESC, document_type) AS rank
                    FROM accounting.number_series) d
                WHERE s.id = d.id AND d.rank > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_number_series_fiscal_year_id_prefix",
                schema: "accounting",
                table: "number_series",
                columns: new[] { "fiscal_year_id", "prefix" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_number_series_fiscal_year_id_prefix",
                schema: "accounting",
                table: "number_series");
        }
    }
}
