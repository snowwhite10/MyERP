using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_FixedAssetAccountMap : Migration
    {
        private static readonly string[] CompanyClassColumns = ["company_id", "asset_class_id"];
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fa_asset_account_map",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    asset_class_id = table.Column<long>(type: "bigint", nullable: false),
                    asset_account_id = table.Column<long>(type: "bigint", nullable: false),
                    clearing_account_id = table.Column<long>(type: "bigint", nullable: false),
                    company_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(6)", nullable: false),
                    created_by = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    updated_by = table.Column<long>(type: "bigint", nullable: true),
                    version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fa_asset_account_map", x => x.id);
                    table.CheckConstraint("ck_fa_asset_account_map_ids", "[company_id] > 0 AND [asset_class_id] > 0 AND [asset_account_id] > 0 AND [clearing_account_id] > 0 AND [asset_account_id] <> [clearing_account_id] AND [version] > 0");
                });

            migrationBuilder.CreateIndex(
                name: "ux_fa_asset_account_map_company_id_asset_class_id",
                table: "fa_asset_account_map",
                columns: CompanyClassColumns,
                unique: true);

            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.tr_fa_asset_account_map_guard
                ON dbo.fa_asset_account_map AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM deleted d WHERE NOT EXISTS (SELECT 1 FROM inserted i WHERE i.id = d.id))
                        THROW 51071, 'FI asset account mapping cannot be deleted.', 1;
                    IF EXISTS (SELECT 1 FROM deleted d JOIN inserted i ON i.id = d.id
                               WHERE i.company_id <> d.company_id OR i.asset_class_id <> d.asset_class_id
                                  OR i.version <= d.version)
                        THROW 51071, 'FI asset account mapping identity is permanent and version must increase.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fa_asset_account_map");
        }
    }
}
