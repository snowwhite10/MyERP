using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Finance_FixedAssetApprovalRound : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "approval_instance_id",
                table: "fa_asset",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_fa_asset_approval_instance",
                table: "fa_asset",
                sql: "[approval_instance_id] IS NULL OR [approval_instance_id] > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_fa_asset_approval_instance",
                table: "fa_asset");

            migrationBuilder.DropColumn(
                name: "approval_instance_id",
                table: "fa_asset");
        }
    }
}
