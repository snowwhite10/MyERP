using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861 // EF Core emits literal index and key column arrays.

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_PurchaseCreditPostedEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ap_purchase_credit_source",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    document_id = table.Column<long>(type: "bigint", nullable: false),
                    document_version = table.Column<int>(type: "int", nullable: false),
                    supplier_id = table.Column<long>(type: "bigint", nullable: false),
                    gl_journal_id = table.Column<long>(type: "bigint", nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    total_base_amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    fingerprint = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                    company_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(6)", nullable: false),
                    created_by = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    updated_by = table.Column<long>(type: "bigint", nullable: true),
                    version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ap_purchase_credit_source", x => x.id);
                    table.UniqueConstraint("ak_ap_purchase_credit_source_company_id_id", x => new { x.company_id, x.id });
                    table.CheckConstraint("ck_ap_purchase_credit_source_amount", "[total_base_amount] > 0");
                    table.CheckConstraint("ck_ap_purchase_credit_source_currency", "[currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
                    table.CheckConstraint("ck_ap_purchase_credit_source_refs", "[company_id] > 0 AND [document_id] > 0 AND [document_version] > 0 AND [supplier_id] > 0 AND [gl_journal_id] > 0 AND LEN(TRIM([fingerprint])) > 0");
                    table.ForeignKey(
                        name: "fk_ap_purchase_credit_source_ap_purchase_credit_doc_company_id_document_id",
                        columns: x => new { x.company_id, x.document_id },
                        principalTable: "ap_purchase_credit_doc",
                        principalColumns: new[] { "company_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ap_purchase_credit_source_gl_journal_company_id_gl_journal_id",
                        columns: x => new { x.company_id, x.gl_journal_id },
                        principalTable: "gl_journal",
                        principalColumns: new[] { "company_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ap_purchase_credit_allocation",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    source_id = table.Column<long>(type: "bigint", nullable: false),
                    payable_id = table.Column<long>(type: "bigint", nullable: false),
                    base_amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    company_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(6)", nullable: false),
                    created_by = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    updated_by = table.Column<long>(type: "bigint", nullable: true),
                    version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ap_purchase_credit_allocation", x => x.id);
                    table.CheckConstraint("ck_ap_purchase_credit_allocation_amount", "[base_amount] > 0");
                    table.CheckConstraint("ck_ap_purchase_credit_allocation_refs", "[company_id] > 0 AND [source_id] > 0 AND [payable_id] > 0");
                    table.ForeignKey(
                        name: "fk_ap_purchase_credit_allocation_ap_posted_payable_company_id_payable_id",
                        columns: x => new { x.company_id, x.payable_id },
                        principalTable: "ap_posted_payable",
                        principalColumns: new[] { "company_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ap_purchase_credit_allocation_ap_purchase_credit_source_company_id_source_id",
                        columns: x => new { x.company_id, x.source_id },
                        principalTable: "ap_purchase_credit_source",
                        principalColumns: new[] { "company_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ap_purchase_credit_allocation_company_id_payable_id",
                table: "ap_purchase_credit_allocation",
                columns: new[] { "company_id", "payable_id" });

            migrationBuilder.CreateIndex(
                name: "ux_ap_purchase_credit_allocation_company_id_source_id_payable_id",
                table: "ap_purchase_credit_allocation",
                columns: new[] { "company_id", "source_id", "payable_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_ap_purchase_credit_source_company_id_document_id",
                table: "ap_purchase_credit_source",
                columns: new[] { "company_id", "document_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_ap_purchase_credit_source_company_id_gl_journal_id",
                table: "ap_purchase_credit_source",
                columns: new[] { "company_id", "gl_journal_id" },
                unique: true);

            migrationBuilder.Sql("""
                CREATE TRIGGER dbo.tr_ap_purchase_credit_source_immutable ON dbo.ap_purchase_credit_source
                AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM deleted)
                        THROW 51026, 'Posted FI purchase credit sources are immutable.', 1;
                END
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER dbo.tr_ap_purchase_credit_allocation_immutable ON dbo.ap_purchase_credit_allocation
                AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM deleted)
                        THROW 51026, 'Posted FI purchase credit allocations are immutable.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER dbo.tr_ap_purchase_credit_allocation_immutable;");
            migrationBuilder.Sql("DROP TRIGGER dbo.tr_ap_purchase_credit_source_immutable;");
            migrationBuilder.DropTable(
                name: "ap_purchase_credit_allocation");

            migrationBuilder.DropTable(
                name: "ap_purchase_credit_source");
        }
    }
}
