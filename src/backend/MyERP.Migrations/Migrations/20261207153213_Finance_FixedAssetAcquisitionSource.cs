using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_FixedAssetAcquisitionSource : Migration
    {
        private static readonly string[] AssetKeyColumns = ["company_id", "asset_id"];
        private static readonly string[] AssetPrincipalColumns = ["company_id", "id"];
        private static readonly string[] JournalKeyColumns = ["company_id", "gl_journal_id"];
        private static readonly string[] SourceKeyColumns = ["company_id", "source_type", "source_id"];
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fa_acquisition_source",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    asset_id = table.Column<long>(type: "bigint", nullable: false),
                    source_type = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    source_id = table.Column<long>(type: "bigint", nullable: false),
                    source_version = table.Column<int>(type: "int", nullable: false),
                    fingerprint = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    gl_journal_id = table.Column<long>(type: "bigint", nullable: false),
                    company_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(6)", nullable: false),
                    created_by = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    updated_by = table.Column<long>(type: "bigint", nullable: true),
                    version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fa_acquisition_source", x => x.id);
                    table.CheckConstraint("ck_fa_acquisition_source_fingerprint", "LEN([fingerprint]) = 64 AND [fingerprint] COLLATE Latin1_General_BIN2 NOT LIKE '%[^0-9A-F]%' AND [fingerprint] COLLATE Latin1_General_BIN2 = UPPER([fingerprint]) COLLATE Latin1_General_BIN2");
                    table.CheckConstraint("ck_fa_acquisition_source_identity", "[company_id] > 0 AND [asset_id] > 0 AND [source_id] = [asset_id] AND [source_version] > 0 AND [gl_journal_id] > 0 AND [version] > 0");
                    table.CheckConstraint("ck_fa_acquisition_source_type", "[source_type] = 'FixedAssetAcquisition'");
                    table.ForeignKey(
                        name: "fk_fa_acquisition_source_fa_asset_company_id_asset_id",
                        columns: x => new { x.company_id, x.asset_id },
                        principalTable: "fa_asset",
                        principalColumns: AssetPrincipalColumns,
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_fa_acquisition_source_gl_journal_company_id_gl_journal_id",
                        columns: x => new { x.company_id, x.gl_journal_id },
                        principalTable: "gl_journal",
                        principalColumns: AssetPrincipalColumns,
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_fa_acquisition_source_company_id_gl_journal_id",
                table: "fa_acquisition_source",
                columns: JournalKeyColumns);

            migrationBuilder.CreateIndex(
                name: "ux_fa_acquisition_source_company_id_asset_id",
                table: "fa_acquisition_source",
                columns: AssetKeyColumns,
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_fa_acquisition_source_company_id_source_type_source_id",
                table: "fa_acquisition_source",
                columns: SourceKeyColumns,
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_fa_acquisition_source_gl_journal_id",
                table: "fa_acquisition_source",
                column: "gl_journal_id",
                unique: true);

            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.tr_fa_acquisition_source_immutable
                ON dbo.fa_acquisition_source
                AFTER UPDATE, DELETE
                AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM deleted)
                        THROW 51070, 'Posted fixed asset acquisition source is immutable.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fa_acquisition_source");
        }
    }
}
