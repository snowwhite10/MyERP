using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861 // EF migration generator emits literal index column arrays.

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_SupplierStatementManifestKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_ar_statement_manifest_company_id_partner_id_expires_at",
                table: "ar_statement_manifest");

            migrationBuilder.AddColumn<string>(
                name: "partner_kind",
                table: "ar_statement_manifest",
                type: "varchar(10)",
                unicode: false,
                maxLength: 10,
                nullable: false,
                defaultValue: "Customer");

            migrationBuilder.CreateIndex(
                name: "ix_ar_statement_manifest_company_id_partner_kind_partner_id_expires_at",
                table: "ar_statement_manifest",
                columns: new[] { "company_id", "partner_kind", "partner_id", "expires_at" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_ar_statement_manifest_partner_kind",
                table: "ar_statement_manifest",
                sql: "[partner_kind] IN ('Customer', 'Supplier')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // ADR-260: a supplier capture must not survive as a customer capture; captures expire after ten minutes.
            migrationBuilder.Sql("""
                DISABLE TRIGGER dbo.tr_ar_statement_manifest_immutable ON dbo.ar_statement_manifest;
                DELETE FROM dbo.ar_statement_manifest WHERE partner_kind = 'Supplier';
                ENABLE TRIGGER dbo.tr_ar_statement_manifest_immutable ON dbo.ar_statement_manifest;
                """);

            migrationBuilder.DropIndex(
                name: "ix_ar_statement_manifest_company_id_partner_kind_partner_id_expires_at",
                table: "ar_statement_manifest");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ar_statement_manifest_partner_kind",
                table: "ar_statement_manifest");

            migrationBuilder.DropColumn(
                name: "partner_kind",
                table: "ar_statement_manifest");

            migrationBuilder.CreateIndex(
                name: "ix_ar_statement_manifest_company_id_partner_id_expires_at",
                table: "ar_statement_manifest",
                columns: new[] { "company_id", "partner_id", "expires_at" });
        }
    }
}
