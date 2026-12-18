using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861 // EF Core emits literal index column arrays.

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Sales_MovementReportRows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "ak_sal_report_manifest_company_id_id",
                table: "sal_report_manifest",
                columns: new[] { "company_id", "id" });

            migrationBuilder.CreateTable(
                name: "sal_report_movement_row",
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
                    manifest_id = table.Column<long>(type: "bigint", nullable: false),
                    ordinal = table.Column<int>(type: "int", nullable: false),
                    source_type = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    source_line_id = table.Column<long>(type: "bigint", nullable: false),
                    item_id = table.Column<long>(type: "bigint", nullable: false),
                    customer_id = table.Column<long>(type: "bigint", nullable: false),
                    currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    quantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    original_net = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    original_tax = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    original_gross = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    row_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    row_sha256 = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sal_report_movement_row", x => x.id);
                    table.CheckConstraint("ck_sal_report_movement_row_amount", "[quantity] >= 0 AND ([original_net] IS NULL OR [original_net] >= 0) AND ([original_tax] IS NULL OR [original_tax] >= 0) AND ([original_gross] IS NULL OR [original_gross] >= 0)");
                    table.CheckConstraint("ck_sal_report_movement_row_audit", "[created_by] > 0 AND [version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
                    table.CheckConstraint("ck_sal_report_movement_row_identity", "[company_id] > 0 AND [manifest_id] > 0 AND [ordinal] > 0 AND [source_line_id] > 0 AND [item_id] > 0 AND [customer_id] > 0");
                    table.CheckConstraint("ck_sal_report_movement_row_json", "ISJSON([row_json]) = 1");
                    table.CheckConstraint("ck_sal_report_movement_row_kind", "[source_type] IN ('Order', 'Delivery', 'Return', 'Invoice')");
                    table.ForeignKey(
                        name: "fk_sal_report_movement_row_sal_report_manifest_company_id_manifest_id",
                        columns: x => new { x.company_id, x.manifest_id },
                        principalTable: "sal_report_manifest",
                        principalColumns: new[] { "company_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sal_report_movement_row_company_id_manifest_id_currency",
                table: "sal_report_movement_row",
                columns: new[] { "company_id", "manifest_id", "currency" });

            migrationBuilder.CreateIndex(
                name: "ix_sal_report_movement_row_company_id_manifest_id_customer_id_currency",
                table: "sal_report_movement_row",
                columns: new[] { "company_id", "manifest_id", "customer_id", "currency" });

            migrationBuilder.CreateIndex(
                name: "ix_sal_report_movement_row_company_id_manifest_id_item_id_currency",
                table: "sal_report_movement_row",
                columns: new[] { "company_id", "manifest_id", "item_id", "currency" });

            migrationBuilder.CreateIndex(
                name: "ux_sal_report_movement_row_company_manifest_ordinal",
                table: "sal_report_movement_row",
                columns: new[] { "company_id", "manifest_id", "ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_sal_report_movement_row_company_manifest_source",
                table: "sal_report_movement_row",
                columns: new[] { "company_id", "manifest_id", "source_type", "source_line_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sal_report_movement_row");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_sal_report_manifest_company_id_id",
                table: "sal_report_manifest");
        }
    }
}
