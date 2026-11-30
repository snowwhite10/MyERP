using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Purchasing_MovementReportManifest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_pur_report_manifest_kind",
                table: "pur_report_manifest");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pur_report_manifest_kind",
                table: "pur_report_manifest",
                sql: "[report_kind] IN ('PurchaseOrderTracking', 'PurchaseDetail', 'PurchaseByProduct', 'PurchaseBySupplier')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Movement manifests are short-lived read caches. Remove them before restoring the tracking-only CHECK.
            migrationBuilder.Sql("DELETE FROM [pur_report_manifest] WHERE [report_kind] <> 'PurchaseOrderTracking'");
            migrationBuilder.DropCheckConstraint(
                name: "ck_pur_report_manifest_kind",
                table: "pur_report_manifest");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pur_report_manifest_kind",
                table: "pur_report_manifest",
                sql: "[report_kind] = 'PurchaseOrderTracking'");
        }
    }
}
