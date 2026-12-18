using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Purchasing.Infrastructure;

public sealed class PurchaseReportManifestDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PurchaseReportManifestRecord>(e =>
        {
            e.ToTable("pur_report_manifest", t =>
            {
                t.HasCheckConstraint("ck_pur_report_manifest_company", "[company_id] > 0");
                t.HasCheckConstraint("ck_pur_report_manifest_audit", "[created_by] > 0 AND [version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
                t.HasCheckConstraint("ck_pur_report_manifest_dates", "[through_date] >= [from_date] AND DATEDIFF(day, [from_date], [through_date]) < 366");
                t.HasCheckConstraint("ck_pur_report_manifest_kind", "[report_kind] IN ('PurchaseOrderTracking', 'PurchaseDetail', 'PurchaseByProduct', 'PurchaseBySupplier')");
                t.HasCheckConstraint("ck_pur_report_manifest_page", "[page_size] BETWEEN 1 AND 200");
                t.HasCheckConstraint("ck_pur_report_manifest_ids", "([partner_id] IS NULL OR [partner_id] > 0) AND ([item_id] IS NULL OR [item_id] > 0)");
                t.HasCheckConstraint("ck_pur_report_manifest_counts", "[total_count] >= 0 AND [open_count] BETWEEN 0 AND [total_count] AND [cancelled_count] BETWEEN 0 AND [total_count]");
                t.HasCheckConstraint("ck_pur_report_manifest_json", "ISJSON([rows_json]) = 1");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.CreatedAt).HasColumnType("datetime2(6)");
            e.Property(x => x.UpdatedAt).HasColumnType("datetime2(6)");
            e.Property(x => x.Version).IsConcurrencyToken();
            e.Property(x => x.ActorScopeDigest).HasMaxLength(64).IsUnicode(false).IsRequired();
            e.Property(x => x.ReportKind).HasMaxLength(40).IsUnicode(false).IsRequired();
            e.Property(x => x.RowsJson).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.RowsSha256).HasMaxLength(64).IsUnicode(false).IsRequired();
            e.HasIndex(x => new { x.CompanyId, x.ExpiresAt });
        });
    }
}
