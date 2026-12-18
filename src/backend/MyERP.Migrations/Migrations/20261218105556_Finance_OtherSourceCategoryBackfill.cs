using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <summary>
    /// WU-FI-OTHER-SNAPSHOT-BACKFILL (ADR-277): fills the category label snapshot that 001a16 added as NULL on FI other
    /// collection／payment sources posted before it. A label is written only when it is uniquely derivable: the source's
    /// MD income／expense category (same company, matching direction, non-blank name) has never been edited since it was
    /// created (version 1, no updated_at) and was created no later than the source. Then the current name is exactly the
    /// name the posting service snapshotted. Any other NULL row stays NULL and the report keeps rejecting it with 422.
    /// Only the label column is written; posted documents, GL journals and every other source column are untouched.
    /// The immutability triggers are disabled only for this statement, inside the migration transaction.
    /// </summary>
    public partial class Finance_OtherSourceCategoryBackfill : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DISABLE TRIGGER dbo.tr_ar_other_collection_source_immutable ON dbo.ar_other_collection_source;
                UPDATE s SET s.income_category_label = c.name
                FROM dbo.ar_other_collection_source s
                JOIN dbo.md_income_expense_category c ON c.company_id = s.company_id AND c.id = s.income_category_id
                WHERE s.income_category_label IS NULL
                  AND c.direction = 'Income' AND c.version = 1 AND c.updated_at IS NULL
                  AND c.created_at <= s.created_at AND LEN(LTRIM(RTRIM(c.name))) > 0;
                ENABLE TRIGGER dbo.tr_ar_other_collection_source_immutable ON dbo.ar_other_collection_source;
                """);
            migrationBuilder.Sql("""
                DISABLE TRIGGER dbo.tr_ap_other_payment_source_immutable ON dbo.ap_other_payment_source;
                UPDATE s SET s.expense_category_label = c.name
                FROM dbo.ap_other_payment_source s
                JOIN dbo.md_income_expense_category c ON c.company_id = s.company_id AND c.id = s.expense_category_id
                WHERE s.expense_category_label IS NULL
                  AND c.direction = 'Expense' AND c.version = 1 AND c.updated_at IS NULL
                  AND c.created_at <= s.created_at AND LEN(LTRIM(RTRIM(c.name))) > 0;
                ENABLE TRIGGER dbo.tr_ap_other_payment_source_immutable ON dbo.ap_other_payment_source;
                """);
        }

        /// <inheritdoc />
        /// <remarks>
        /// Data-only migration: Down changes no data (ADR-277). A backfilled label equals what the posting service writes
        /// today and cannot be told apart from it; clearing labels would also wipe labels written by real postings after
        /// 001a16. The column itself is removed by 001a16's Down. Up only fills NULLs, so Up／Down／Up is idempotent.
        /// </remarks>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
