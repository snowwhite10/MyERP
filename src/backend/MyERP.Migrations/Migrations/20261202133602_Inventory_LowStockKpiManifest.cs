using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Inventory_LowStockKpiManifest : Migration
    {
        private static readonly string[] CompanyExpiryColumns = ["company_id", "expires_at"];
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "inv_low_stock_manifest",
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
                    as_of_date = table.Column<DateOnly>(type: "date", nullable: false),
                    warehouse_id = table.Column<long>(type: "bigint", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    rows_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    rows_sha256 = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    threshold_count = table.Column<int>(type: "int", nullable: false),
                    movement_count = table.Column<int>(type: "int", nullable: false),
                    low_count = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inv_low_stock_manifest", x => x.id);
                    table.CheckConstraint("ck_inv_low_stock_manifest_audit", "[version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
                    table.CheckConstraint("ck_inv_low_stock_manifest_owner", "[company_id] > 0 AND [created_by] > 0");
                    table.CheckConstraint("ck_inv_low_stock_manifest_rows", "ISJSON([rows_json]) = 1 AND [threshold_count] >= 0 AND [movement_count] >= 0 AND [low_count] BETWEEN 0 AND [threshold_count]");
                    table.CheckConstraint("ck_inv_low_stock_manifest_warehouse", "[warehouse_id] IS NULL OR [warehouse_id] > 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_inv_low_stock_manifest_company_id_expires_at",
                table: "inv_low_stock_manifest",
                columns: CompanyExpiryColumns);

            migrationBuilder.Sql("""
                CREATE TRIGGER dbo.tr_inv_low_stock_manifest_immutable
                ON dbo.inv_low_stock_manifest AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    THROW 51043, 'Saved low-stock KPI source is immutable.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inv_low_stock_manifest");
        }
    }
}
