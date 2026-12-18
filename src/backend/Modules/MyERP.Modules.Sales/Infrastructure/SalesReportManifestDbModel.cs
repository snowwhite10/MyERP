using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Sales.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Sales.Infrastructure;

public sealed class SalesReportManifestDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SalesReportManifestRecord>(e =>
        {
            e.ToTable("sal_report_manifest", t =>
            {
                t.HasCheckConstraint("ck_sal_report_manifest_company", "[company_id] > 0");
                t.HasCheckConstraint("ck_sal_report_manifest_audit", "[created_by] > 0 AND [version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
                t.HasCheckConstraint("ck_sal_report_manifest_dates", "[through_date] >= [from_date] AND DATEDIFF(day, [from_date], [through_date]) < 366");
                t.HasCheckConstraint("ck_sal_report_manifest_kind", "[report_kind] IN ('SalesOrderTracking', 'SalesDetail', 'SalesByProduct', 'SalesByClient')");
                t.HasCheckConstraint("ck_sal_report_manifest_page", "[page_size] BETWEEN 1 AND 200");
                t.HasCheckConstraint("ck_sal_report_manifest_ids", "([partner_id] IS NULL OR [partner_id] > 0) AND ([item_id] IS NULL OR [item_id] > 0)");
                t.HasCheckConstraint("ck_sal_report_manifest_counts", "[total_count] >= 0 AND [open_count] BETWEEN 0 AND [total_count] AND [cancelled_count] BETWEEN 0 AND [total_count]");
                t.HasCheckConstraint("ck_sal_report_manifest_json", "ISJSON([rows_json]) = 1");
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

        modelBuilder.Entity<SalesReportMovementRowRecord>(e =>
        {
            e.ToTable("sal_report_movement_row", t =>
            {
                t.HasCheckConstraint("ck_sal_report_movement_row_audit",
                    "[created_by] > 0 AND [version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
                t.HasCheckConstraint("ck_sal_report_movement_row_identity",
                    "[company_id] > 0 AND [manifest_id] > 0 AND [ordinal] > 0 AND [source_line_id] > 0 AND [item_id] > 0 AND [customer_id] > 0");
                t.HasCheckConstraint("ck_sal_report_movement_row_kind",
                    "[source_type] IN ('Order', 'Delivery', 'Return', 'Invoice')");
                t.HasCheckConstraint("ck_sal_report_movement_row_amount",
                    "[quantity] >= 0 AND ([original_net] IS NULL OR [original_net] >= 0) AND ([original_tax] IS NULL OR [original_tax] >= 0) AND ([original_gross] IS NULL OR [original_gross] >= 0)");
                t.HasCheckConstraint("ck_sal_report_movement_row_json", "ISJSON([row_json]) = 1");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.CreatedAt).HasColumnType("datetime2(6)");
            e.Property(x => x.UpdatedAt).HasColumnType("datetime2(6)");
            e.Property(x => x.Version).IsConcurrencyToken();
            e.Property(x => x.SourceType).HasMaxLength(16).IsUnicode(false).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(19, 6);
            e.Property(x => x.OriginalNet).HasPrecision(19, 4);
            e.Property(x => x.OriginalTax).HasPrecision(19, 4);
            e.Property(x => x.OriginalGross).HasPrecision(19, 4);
            e.Property(x => x.RowJson).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.RowSha256).HasMaxLength(64).IsUnicode(false).IsRequired();
            e.HasOne<SalesReportManifestRecord>().WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.ManifestId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.CompanyId, x.ManifestId, x.Ordinal }).IsUnique()
                .HasDatabaseName("ux_sal_report_movement_row_company_manifest_ordinal");
            e.HasIndex(x => new { x.CompanyId, x.ManifestId, x.SourceType, x.SourceLineId }).IsUnique()
                .HasDatabaseName("ux_sal_report_movement_row_company_manifest_source");
            e.HasIndex(x => new { x.CompanyId, x.ManifestId, x.Currency });
            e.HasIndex(x => new { x.CompanyId, x.ManifestId, x.ItemId, x.Currency });
            e.HasIndex(x => new { x.CompanyId, x.ManifestId, x.CustomerId, x.Currency });
        });
    }
}
