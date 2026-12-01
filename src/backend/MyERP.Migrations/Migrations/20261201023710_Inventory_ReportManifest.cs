using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Inventory_ReportManifest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "inv_report_manifest",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    company_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(6)", nullable: false),
                    created_by = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    updated_by = table.Column<long>(type: "bigint", nullable: true),
                    version = table.Column<int>(type: "int", nullable: false),
                    actor_scope_digest = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    from_date = table.Column<DateOnly>(type: "date", nullable: false),
                    through_date = table.Column<DateOnly>(type: "date", nullable: false),
                    item_id = table.Column<long>(type: "bigint", nullable: true),
                    warehouse_id = table.Column<long>(type: "bigint", nullable: true),
                    location_id = table.Column<long>(type: "bigint", nullable: true),
                    page_size = table.Column<int>(type: "int", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    rows_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    rows_sha256 = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    total_count = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inv_report_manifest", x => x.id);
                    table.CheckConstraint("ck_inv_report_manifest_audit", "[version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
                    table.CheckConstraint("ck_inv_report_manifest_company", "[company_id] > 0 AND [created_by] > 0");
                    table.CheckConstraint("ck_inv_report_manifest_dates", "[through_date] >= [from_date] AND DATEDIFF(day, [from_date], [through_date]) < 366");
                    table.CheckConstraint("ck_inv_report_manifest_ids", "([item_id] IS NULL OR [item_id] > 0) AND ([warehouse_id] IS NULL OR [warehouse_id] > 0) AND ([location_id] IS NULL OR [location_id] > 0)");
                    table.CheckConstraint("ck_inv_report_manifest_page", "[page_size] BETWEEN 1 AND 200");
                    table.CheckConstraint("ck_inv_report_manifest_rows", "ISJSON([rows_json]) = 1 AND [total_count] >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_inv_report_manifest_company_id_expires_at",
                table: "inv_report_manifest",
                columns: ["company_id", "expires_at"]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inv_report_manifest");
        }
    }
}
