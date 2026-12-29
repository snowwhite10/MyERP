using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Sales.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Sales.Infrastructure;

public sealed class SalesApprovedOrderManifestDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder) => modelBuilder.Entity<SalesApprovedOrderManifestRecord>(e =>
    {
        e.ToTable("sal_approved_order_manifest", t =>
        {
            t.HasCheckConstraint("ck_sal_approved_order_manifest_owner", "[company_id] > 0 AND [created_by] > 0");
            t.HasCheckConstraint("ck_sal_approved_order_manifest_audit", "[version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
            t.HasCheckConstraint("ck_sal_approved_order_manifest_rows", "ISJSON([rows_json]) = 1 AND [source_count] >= 0 AND [approved_count] BETWEEN 0 AND [source_count]");
            t.HasCheckConstraint("ck_sal_approved_order_manifest_dates", "[through_date] >= [from_date] AND DATEDIFF(day, [from_date], [through_date]) < 366");
            t.HasTrigger("tr_sal_approved_order_manifest_immutable");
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
