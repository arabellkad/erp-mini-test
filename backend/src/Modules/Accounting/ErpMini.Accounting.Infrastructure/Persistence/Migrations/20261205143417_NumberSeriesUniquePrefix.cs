using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ErpMini.Accounting.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Makes number series prefixes unique per fiscal year, then adds the unique index. Duplicates are
    /// renamed first: in each group the series that has numbered the most documents keeps the prefix.
    /// </summary>
    public partial class NumberSeriesUniquePrefix : Migration
    {
        /// <summary>
        /// Renames the other series of each duplicate group to "&lt;document type&gt;-&lt;prefix&gt;", cut
        /// to 20 characters. If that is taken in the year (prefixes are free-form, so an existing series
        /// may already use it), it tries "-2", "-3", … at the end until the name is free. Each rename is
        /// checked against the table as already renamed, so the unique index can always be created.
        /// </summary>
        public const string RenameDuplicatePrefixesSql = """
            DO $$
            DECLARE
                r record;
                base text;
                candidate text;
                n integer;
            BEGIN
                FOR r IN
                    SELECT id, fiscal_year_id, document_type, prefix
                    FROM (SELECT id, fiscal_year_id, document_type, prefix, row_number() OVER (
                              PARTITION BY fiscal_year_id, prefix ORDER BY last_number DESC, document_type) AS rank
                          FROM accounting.number_series) d
                    WHERE d.rank > 1
                    ORDER BY fiscal_year_id, prefix, document_type
                LOOP
                    base := left(r.document_type || '-' || r.prefix, 20);
                    candidate := base;
                    n := 1;
                    WHILE EXISTS (SELECT 1 FROM accounting.number_series
                                  WHERE fiscal_year_id = r.fiscal_year_id AND prefix = candidate) LOOP
                        n := n + 1;
                        candidate := left(base, 20 - length('-' || n)) || '-' || n;
                    END LOOP;
                    UPDATE accounting.number_series SET prefix = candidate WHERE id = r.id;
                END LOOP;
            END $$;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RenameDuplicatePrefixesSql);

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
