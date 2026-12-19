using System;
using Microsoft.EntityFrameworkCore.Migrations;
#pragma warning disable CA1861 // EF Core generated index and foreign-key column arrays.

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_CashOpeningFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fi_cash_opening",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    fund_account_id = table.Column<long>(type: "bigint", nullable: false),
                    effective_date = table.Column<DateOnly>(type: "date", nullable: false),
                    base_currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    approval_instance_id = table.Column<long>(type: "bigint", nullable: true),
                    approval_instance_version = table.Column<int>(type: "int", nullable: true),
                    gl_source_key_id = table.Column<long>(type: "bigint", nullable: true),
                    gl_journal_id = table.Column<long>(type: "bigint", nullable: true),
                    company_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(6)", nullable: false),
                    created_by = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    updated_by = table.Column<long>(type: "bigint", nullable: true),
                    version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fi_cash_opening", x => x.id);
                    table.CheckConstraint("ck_fi_cash_opening_approval", "([status] = 'Draft' AND [approval_instance_id] IS NULL AND [approval_instance_version] IS NULL) OR ([status] <> 'Draft' AND [approval_instance_id] > 0 AND [approval_instance_version] > 0)");
                    table.CheckConstraint("ck_fi_cash_opening_currency", "[base_currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
                    table.CheckConstraint("ck_fi_cash_opening_posting", "([status] <> 'Posted' AND [gl_source_key_id] IS NULL AND [gl_journal_id] IS NULL) OR ([status] = 'Posted' AND (([amount] = 0 AND [gl_source_key_id] IS NULL AND [gl_journal_id] IS NULL) OR ([amount] <> 0 AND [gl_source_key_id] > 0 AND [gl_journal_id] > 0)))");
                    table.CheckConstraint("ck_fi_cash_opening_refs", "[company_id] > 0 AND [fund_account_id] > 0 AND [version] > 0");
                    table.CheckConstraint("ck_fi_cash_opening_status", "[status] IN ('Draft','Pending','Rejected','Posted')");
                    table.ForeignKey(
                        name: "fk_fi_cash_opening_gl_journal_company_id_gl_source_key_id_gl_journal_id",
                        columns: x => new { x.company_id, x.gl_source_key_id, x.gl_journal_id },
                        principalTable: "gl_journal",
                        principalColumns: new[] { "company_id", "source_key_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_fi_cash_opening_gl_source_key_company_id_gl_source_key_id",
                        columns: x => new { x.company_id, x.gl_source_key_id },
                        principalTable: "gl_source_key",
                        principalColumns: new[] { "company_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_fi_cash_opening_company_id_gl_source_key_id_gl_journal_id",
                table: "fi_cash_opening",
                columns: new[] { "company_id", "gl_source_key_id", "gl_journal_id" });

            migrationBuilder.CreateIndex(
                name: "ix_fi_cash_opening_company_status_date",
                table: "fi_cash_opening",
                columns: new[] { "company_id", "status", "effective_date" });

            migrationBuilder.CreateIndex(
                name: "ux_fi_cash_opening_company_approval",
                table: "fi_cash_opening",
                columns: new[] { "company_id", "approval_instance_id" },
                unique: true,
                filter: "[approval_instance_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_fi_cash_opening_company_fund",
                table: "fi_cash_opening",
                columns: new[] { "company_id", "fund_account_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fi_cash_opening");
        }
    }
}
