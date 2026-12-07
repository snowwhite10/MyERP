using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861 // EF migration uses one-time column arrays.

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_CashBookLineFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_gl_journal_company_id_source_key_id",
                table: "gl_journal");

            migrationBuilder.AddUniqueConstraint(
                name: "ak_gl_journal_line_company_id_journal_id_id_account_id",
                table: "gl_journal_line",
                columns: new[] { "company_id", "journal_id", "id", "account_id" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_gl_journal_company_id_source_key_id_id",
                table: "gl_journal",
                columns: new[] { "company_id", "source_key_id", "id" });

            migrationBuilder.CreateTable(
                name: "fi_cash_book_line",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    fund_account_id = table.Column<long>(type: "bigint", nullable: false),
                    gl_account_id = table.Column<long>(type: "bigint", nullable: false),
                    journal_id = table.Column<long>(type: "bigint", nullable: false),
                    journal_line_id = table.Column<long>(type: "bigint", nullable: false),
                    source_key_id = table.Column<long>(type: "bigint", nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    posted_at = table.Column<DateTime>(type: "datetime2(6)", precision: 6, nullable: false),
                    debit = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    credit = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    base_currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    company_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(6)", nullable: false),
                    created_by = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    updated_by = table.Column<long>(type: "bigint", nullable: true),
                    version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fi_cash_book_line", x => x.id);
                    table.CheckConstraint("ck_fi_cash_book_line_currency", "[base_currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
                    table.CheckConstraint("ck_fi_cash_book_line_refs", "[company_id] > 0 AND [fund_account_id] > 0 AND [gl_account_id] > 0 AND [journal_id] > 0 AND [journal_line_id] > 0 AND [source_key_id] > 0");
                    table.CheckConstraint("ck_fi_cash_book_line_side", "([debit] > 0 AND [credit] = 0) OR ([debit] = 0 AND [credit] > 0)");
                    table.ForeignKey(
                        name: "fk_fi_cash_book_line_gl_journal_company_id_source_key_id_journal_id",
                        columns: x => new { x.company_id, x.source_key_id, x.journal_id },
                        principalTable: "gl_journal",
                        principalColumns: new[] { "company_id", "source_key_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_fi_cash_book_line_gl_journal_line_company_id_journal_id_journal_line_id_gl_account_id",
                        columns: x => new { x.company_id, x.journal_id, x.journal_line_id, x.gl_account_id },
                        principalTable: "gl_journal_line",
                        principalColumns: new[] { "company_id", "journal_id", "id", "account_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_fi_cash_book_line_gl_source_key_company_id_source_key_id",
                        columns: x => new { x.company_id, x.source_key_id },
                        principalTable: "gl_source_key",
                        principalColumns: new[] { "company_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_fi_cash_book_line_company_fund_date_posted",
                table: "fi_cash_book_line",
                columns: new[] { "company_id", "fund_account_id", "business_date", "posted_at", "journal_id", "journal_line_id" });

            migrationBuilder.CreateIndex(
                name: "ix_fi_cash_book_line_company_id_journal_id",
                table: "fi_cash_book_line",
                columns: new[] { "company_id", "journal_id" });

            migrationBuilder.CreateIndex(
                name: "ix_fi_cash_book_line_company_id_journal_id_journal_line_id_gl_account_id",
                table: "fi_cash_book_line",
                columns: new[] { "company_id", "journal_id", "journal_line_id", "gl_account_id" });

            migrationBuilder.CreateIndex(
                name: "ix_fi_cash_book_line_company_id_source_key_id",
                table: "fi_cash_book_line",
                columns: new[] { "company_id", "source_key_id" });

            migrationBuilder.CreateIndex(
                name: "ix_fi_cash_book_line_company_id_source_key_id_journal_id",
                table: "fi_cash_book_line",
                columns: new[] { "company_id", "source_key_id", "journal_id" });

            migrationBuilder.CreateIndex(
                name: "ux_fi_cash_book_line_company_journal_line",
                table: "fi_cash_book_line",
                columns: new[] { "company_id", "journal_line_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fi_cash_book_line");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_gl_journal_line_company_id_journal_id_id_account_id",
                table: "gl_journal_line");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_gl_journal_company_id_source_key_id_id",
                table: "gl_journal");

            migrationBuilder.CreateIndex(
                name: "ix_gl_journal_company_id_source_key_id",
                table: "gl_journal",
                columns: new[] { "company_id", "source_key_id" });
        }
    }
}
