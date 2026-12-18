using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_CustomerStatementManifest : Migration
    {
        private static readonly string[] CompanyPartnerExpiryColumns = ["company_id", "partner_id", "expires_at"];
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ar_statement_manifest",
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
                    partner_id = table.Column<long>(type: "bigint", nullable: false),
                    from_date = table.Column<DateOnly>(type: "date", nullable: false),
                    through_date = table.Column<DateOnly>(type: "date", nullable: false),
                    base_currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    actor_scope_digest = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    rows_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    rows_sha256 = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    line_count = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ar_statement_manifest", x => x.id);
                    table.CheckConstraint("ck_ar_statement_manifest_audit", "[version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
                    table.CheckConstraint("ck_ar_statement_manifest_currency", "[base_currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
                    table.CheckConstraint("ck_ar_statement_manifest_owner", "[company_id] > 0 AND [created_by] > 0 AND [partner_id] > 0");
                    table.CheckConstraint("ck_ar_statement_manifest_range", "[from_date] <= [through_date] AND DATEDIFF(day, [from_date], [through_date]) < 366");
                    table.CheckConstraint("ck_ar_statement_manifest_rows", "ISJSON([rows_json]) = 1 AND [line_count] >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_ar_statement_manifest_company_id_partner_id_expires_at",
                table: "ar_statement_manifest",
                columns: CompanyPartnerExpiryColumns);
            migrationBuilder.Sql("""
                CREATE TRIGGER dbo.tr_ar_statement_manifest_immutable ON dbo.ar_statement_manifest
                AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    THROW 51000, 'FI customer statement manifest is immutable.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ar_statement_manifest");
        }
    }
}
