using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ErpMini.Accounting.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Repairs the backfill of <see cref="NumberSeriesLastNumber"/>, which read suffixes of at most 9
    /// digits and so missed series with padding 10. Recomputes the highest used number with up to 10
    /// digits, keeps the higher of the old and new values, and moves the next number past it.
    /// Safe to run on any database (also one where the first backfill was right).
    /// </summary>
    public partial class NumberSeriesLastNumberTenDigits : Migration
    {
        /// <summary>
        /// The repair statement. Numbers come from an <c>int</c> counter, so a suffix has at most 10
        /// digits; anything above the <c>int</c> range is capped so the next number still fits. The cap is applied
        /// after COALESCE: PostgreSQL's LEAST ignores NULL, so LEAST(NULL, cap) would give the cap to
        /// every series without documents.
        /// </summary>
        public const string BackfillSql = """
            UPDATE accounting.number_series s SET last_number = GREATEST(s.last_number, LEAST(COALESCE((
                SELECT max(substring(e.number FROM length(s.prefix) + 1)::bigint)
                FROM accounting.journal_entries e
                WHERE e.fiscal_year_id = s.fiscal_year_id AND e.document_type = s.document_type
                  AND e.number IS NOT NULL AND left(e.number, length(s.prefix)) = s.prefix
                  AND substring(e.number FROM length(s.prefix) + 1) ~ '^[0-9]{1,10}$'), 0), 2147483646)::integer);
            UPDATE accounting.number_series SET next_number = last_number + 1 WHERE next_number <= last_number;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(BackfillSql);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: the values are correct for the previous schema as well.
        }
    }
}
