using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_CashOpeningOffsetAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "offset_account_id",
                table: "fi_cash_opening",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_fi_cash_opening_offset",
                table: "fi_cash_opening",
                sql: "([offset_account_id] IS NULL OR [offset_account_id] > 0) AND ([amount] = 0 OR [status] = 'Draft' OR [offset_account_id] IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_fi_cash_opening_offset",
                table: "fi_cash_opening");

            migrationBuilder.DropColumn(
                name: "offset_account_id",
                table: "fi_cash_opening");
        }
    }
}
