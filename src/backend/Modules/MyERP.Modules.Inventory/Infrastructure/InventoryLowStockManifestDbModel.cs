using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Inventory.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Inventory.Infrastructure;

public sealed class InventoryLowStockManifestDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder) => modelBuilder.Entity<InventoryLowStockManifestRecord>(e =>
    {
        e.ToTable("inv_low_stock_manifest", t =>
        {
            t.HasCheckConstraint("ck_inv_low_stock_manifest_owner", "[company_id] > 0 AND [created_by] > 0");
            t.HasCheckConstraint("ck_inv_low_stock_manifest_audit", "[version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
            t.HasCheckConstraint("ck_inv_low_stock_manifest_rows", "ISJSON([rows_json]) = 1 AND [threshold_count] >= 0 AND [movement_count] >= 0 AND [low_count] BETWEEN 0 AND [threshold_count]");
            t.HasCheckConstraint("ck_inv_low_stock_manifest_warehouse", "[warehouse_id] IS NULL OR [warehouse_id] > 0");
            t.HasTrigger("tr_inv_low_stock_manifest_immutable");
        });
        e.HasKey(x => x.Id);
        e.Property(x => x.Id).ValueGeneratedOnAdd();
        e.Property(x => x.CreatedAt).HasColumnType("datetime2(6)");
        e.Property(x => x.UpdatedAt).HasColumnType("datetime2(6)");
        e.Property(x => x.Version).IsConcurrencyToken();
        e.Property(x => x.ActorScopeDigest).HasMaxLength(64).IsUnicode(false).IsRequired();
        e.Property(x => x.RowsJson).HasColumnType("nvarchar(max)").IsRequired();
        e.Property(x => x.RowsSha256).HasMaxLength(64).IsUnicode(false).IsRequired();
        e.HasIndex(x => new { x.CompanyId, x.ExpiresAt });
    });
}
