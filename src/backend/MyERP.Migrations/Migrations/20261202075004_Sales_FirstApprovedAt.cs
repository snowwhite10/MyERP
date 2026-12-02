using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyERP.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class Sales_FirstApprovedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "first_approved_at",
                table: "sal_order",
                type: "datetime2(6)",
                nullable: true);
            migrationBuilder.Sql("UPDATE dbo.sal_order SET first_approved_at = approved_at WHERE approved_at IS NOT NULL;");
            migrationBuilder.Sql("""
                CREATE TRIGGER dbo.tr_sal_order_first_approval_immutable ON dbo.sal_order
                AFTER UPDATE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM inserted i JOIN deleted d ON d.id = i.id
                        WHERE d.first_approved_at IS NOT NULL
                          AND (i.first_approved_at IS NULL OR i.first_approved_at <> d.first_approved_at))
                        THROW 51043, 'First sales order approval timestamp is immutable.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER dbo.tr_sal_order_first_approval_immutable;");
            migrationBuilder.DropColumn(
                name: "first_approved_at",
                table: "sal_order");
        }
    }
}
