using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861 // EF Core emits literal index column arrays.

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Sales_ReportManifest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sal_report_manifest",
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
                    report_kind = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                    from_date = table.Column<DateOnly>(type: "date", nullable: false),
                    through_date = table.Column<DateOnly>(type: "date", nullable: false),
                    partner_id = table.Column<long>(type: "bigint", nullable: true),
                    item_id = table.Column<long>(type: "bigint", nullable: true),
                    open_only = table.Column<bool>(type: "bit", nullable: false),
                    page_size = table.Column<int>(type: "int", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    rows_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    rows_sha256 = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    total_count = table.Column<int>(type: "int", nullable: false),
                    open_count = table.Column<int>(type: "int", nullable: false),
                    cancelled_count = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sal_report_manifest", x => x.id);
                    table.CheckConstraint("ck_sal_report_manifest_audit", "[created_by] > 0 AND [version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
                    table.CheckConstraint("ck_sal_report_manifest_company", "[company_id] > 0");
                    table.CheckConstraint("ck_sal_report_manifest_counts", "[total_count] >= 0 AND [open_count] BETWEEN 0 AND [total_count] AND [cancelled_count] BETWEEN 0 AND [total_count]");
                    table.CheckConstraint("ck_sal_report_manifest_dates", "[through_date] >= [from_date] AND DATEDIFF(day, [from_date], [through_date]) < 366");
                    table.CheckConstraint("ck_sal_report_manifest_ids", "([partner_id] IS NULL OR [partner_id] > 0) AND ([item_id] IS NULL OR [item_id] > 0)");
                    table.CheckConstraint("ck_sal_report_manifest_json", "ISJSON([rows_json]) = 1");
                    table.CheckConstraint("ck_sal_report_manifest_kind", "[report_kind] IN ('SalesOrderTracking', 'SalesDetail', 'SalesByProduct', 'SalesByClient')");
                    table.CheckConstraint("ck_sal_report_manifest_page", "[page_size] BETWEEN 1 AND 200");
                });

            migrationBuilder.CreateIndex(
                name: "ix_sal_report_manifest_company_id_expires_at",
                table: "sal_report_manifest",
                columns: new[] { "company_id", "expires_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sal_report_manifest");
        }
    }
}
