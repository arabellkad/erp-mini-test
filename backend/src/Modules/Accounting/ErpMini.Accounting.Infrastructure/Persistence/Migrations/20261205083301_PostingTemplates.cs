using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ErpMini.Accounting.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PostingTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "posting_templates",
                schema: "accounting",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    names = table.Column<string>(type: "jsonb", nullable: false),
                    agenda = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    document_type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    vat_rate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_posting_templates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "posting_template_lines",
                schema: "accounting",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    posting_template_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_no = table.Column<int>(type: "integer", nullable: false),
                    account_number = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                    side = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    amount = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_posting_template_lines", x => x.id);
                    table.ForeignKey(
                        name: "fk_posting_template_lines_posting_templates_posting_template_id",
                        column: x => x.posting_template_id,
                        principalSchema: "accounting",
                        principalTable: "posting_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_posting_template_lines_company_id",
                schema: "accounting",
                table: "posting_template_lines",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_posting_template_lines_posting_template_id",
                schema: "accounting",
                table: "posting_template_lines",
                column: "posting_template_id");

            migrationBuilder.CreateIndex(
                name: "ix_posting_templates_company_id",
                schema: "accounting",
                table: "posting_templates",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_posting_templates_company_id_code",
                schema: "accounting",
                table: "posting_templates",
                columns: new[] { "company_id", "code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "posting_template_lines",
                schema: "accounting");

            migrationBuilder.DropTable(
                name: "posting_templates",
                schema: "accounting");
        }
    }
}
