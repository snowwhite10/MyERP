using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_ReportManifest : Migration
    {
        private static readonly string[] CompanyExpiryColumns = ["company_id", "expires_at"];
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ar_report_manifest",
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
                    report_kind = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    actor_scope_digest = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    partner_id = table.Column<long>(type: "bigint", nullable: true),
                    as_of_date = table.Column<DateOnly>(type: "date", nullable: true),
                    from_date = table.Column<DateOnly>(type: "date", nullable: true),
                    through_date = table.Column<DateOnly>(type: "date", nullable: true),
                    kind_filter = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    page_size = table.Column<int>(type: "int", nullable: false),
                    cutoff_sequence = table.Column<long>(type: "bigint", nullable: false),
                    content_digest = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    member_count = table.Column<int>(type: "int", nullable: false),
                    manifest_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    report_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    payload_sha256 = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ar_report_manifest", x => x.id);
                    table.CheckConstraint("ck_ar_report_manifest_audit", "[version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
                    table.CheckConstraint("ck_ar_report_manifest_currency", "[currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
                    table.CheckConstraint("ck_ar_report_manifest_kind", "[report_kind] IN ('ArDetail', 'ApDetail', 'OtherIncomeExpense')");
                    table.CheckConstraint("ck_ar_report_manifest_owner", "[company_id] > 0 AND [created_by] > 0");
                    table.CheckConstraint("ck_ar_report_manifest_payload", "ISJSON([manifest_json]) = 1 AND ISJSON([report_json]) = 1");
                    table.CheckConstraint("ck_ar_report_manifest_size", "[page_size] BETWEEN 1 AND 200 AND [member_count] BETWEEN 0 AND 10000 AND [cutoff_sequence] > 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_ar_report_manifest_company_id_expires_at",
                table: "ar_report_manifest",
                columns: CompanyExpiryColumns);
            migrationBuilder.Sql("""
                CREATE TRIGGER dbo.tr_ar_report_manifest_immutable ON dbo.ar_report_manifest
                AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    THROW 51000, 'FI report manifest is immutable.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ar_report_manifest");
        }
    }
}
