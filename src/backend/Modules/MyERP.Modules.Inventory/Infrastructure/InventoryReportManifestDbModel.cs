using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Inventory.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Inventory.Infrastructure;

public sealed class InventoryReportManifestDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder) => modelBuilder.Entity<InventoryReportManifestRecord>(e =>
    {
        e.ToTable("inv_report_manifest", t =>
        {
            t.HasCheckConstraint("ck_inv_report_manifest_company", "[company_id] > 0 AND [created_by] > 0");
            t.HasCheckConstraint("ck_inv_report_manifest_audit", "[version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
            t.HasCheckConstraint("ck_inv_report_manifest_dates", "[through_date] >= [from_date] AND DATEDIFF(day, [from_date], [through_date]) < 366");
            t.HasCheckConstraint("ck_inv_report_manifest_page", "[page_size] BETWEEN 1 AND 200");
            t.HasCheckConstraint("ck_inv_report_manifest_ids", "([item_id] IS NULL OR [item_id] > 0) AND ([warehouse_id] IS NULL OR [warehouse_id] > 0) AND ([location_id] IS NULL OR [location_id] > 0)");
            t.HasCheckConstraint("ck_inv_report_manifest_rows", "ISJSON([rows_json]) = 1 AND [total_count] >= 0");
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
