using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_CashBookManifestKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_ar_report_manifest_kind",
                table: "ar_report_manifest");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ar_report_manifest_kind",
                table: "ar_report_manifest",
                sql: "[report_kind] IN ('ArDetail', 'ApDetail', 'OtherIncomeExpense', 'CashBook')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_ar_report_manifest_kind",
                table: "ar_report_manifest");

            // ADR-285: saved manifests are immutable (trigger blocks DELETE), so CashBook rows may remain; re-add the
            // old rule WITH NOCHECK so rollback succeeds while new rows are again limited to the three older kinds.
            migrationBuilder.Sql("ALTER TABLE [ar_report_manifest] WITH NOCHECK ADD CONSTRAINT [ck_ar_report_manifest_kind] "
                + "CHECK ([report_kind] IN ('ArDetail', 'ApDetail', 'OtherIncomeExpense'));");
        }
    }
}
