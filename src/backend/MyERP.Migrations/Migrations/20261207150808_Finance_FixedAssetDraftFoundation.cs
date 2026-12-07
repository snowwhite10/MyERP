using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_FixedAssetDraftFoundation : Migration
    {
        private static readonly string[] ClassIndexColumns = ["company_id", "asset_class_id"];
        private static readonly string[] StatusIndexColumns = ["company_id", "status", "in_service_date", "id"];
        private static readonly string[] CodeIndexColumns = ["company_id", "asset_code"];
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fa_asset",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    asset_code = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    asset_class_id = table.Column<long>(type: "bigint", nullable: false),
                    acquisition_date = table.Column<DateOnly>(type: "date", nullable: false),
                    in_service_date = table.Column<DateOnly>(type: "date", nullable: false),
                    cost = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    residual = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    useful_life_months = table.Column<int>(type: "int", nullable: false),
                    currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    currency_decimals = table.Column<int>(type: "int", nullable: false),
                    source_reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    is_deleted = table.Column<bool>(type: "bit", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    company_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(6)", nullable: false),
                    created_by = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    updated_by = table.Column<long>(type: "bigint", nullable: true),
                    version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fa_asset", x => x.id);
                    table.UniqueConstraint("ak_fa_asset_company_id_id", x => new { x.company_id, x.id });
                    table.CheckConstraint("ck_fa_asset_amounts", "[cost] > 0 AND [residual] >= 0 AND [residual] < [cost] AND ROUND([cost], [currency_decimals]) = [cost] AND ROUND([residual], [currency_decimals]) = [residual]");
                    table.CheckConstraint("ck_fa_asset_class", "[asset_class_id] > 0");
                    table.CheckConstraint("ck_fa_asset_code", "LEN([asset_code]) BETWEEN 1 AND 30 AND [asset_code] COLLATE Latin1_General_BIN2 NOT LIKE '%[^A-Z0-9_-]%'");
                    table.CheckConstraint("ck_fa_asset_currency", "[currency] COLLATE Latin1_General_BIN2 LIKE '[A-Z][A-Z][A-Z]' AND [currency_decimals] BETWEEN 0 AND 4");
                    table.CheckConstraint("ck_fa_asset_dates", "[in_service_date] >= [acquisition_date]");
                    table.CheckConstraint("ck_fa_asset_deleted", "([is_deleted] = 0 AND [deleted_at] IS NULL) OR ([is_deleted] = 1 AND [deleted_at] IS NOT NULL AND [status] IN ('Draft','Rejected'))");
                    table.CheckConstraint("ck_fa_asset_description", "LEN(TRIM([description])) BETWEEN 1 AND 200");
                    table.CheckConstraint("ck_fa_asset_life", "[useful_life_months] BETWEEN 1 AND 600");
                    table.CheckConstraint("ck_fa_asset_status", "[status] IN ('Draft','Pending','Rejected','Approved','Posted','Disposed')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_fa_asset_company_id_asset_class_id",
                table: "fa_asset",
                columns: ClassIndexColumns);

            migrationBuilder.CreateIndex(
                name: "ix_fa_asset_company_id_status_in_service_date_id",
                table: "fa_asset",
                columns: StatusIndexColumns);

            migrationBuilder.CreateIndex(
                name: "ux_fa_asset_company_id_asset_code",
                table: "fa_asset",
                columns: CodeIndexColumns,
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fa_asset");
        }
    }
}
