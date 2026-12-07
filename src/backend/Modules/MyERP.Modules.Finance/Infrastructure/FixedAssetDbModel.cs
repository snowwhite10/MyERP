using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>FI acquisition Draft storage; MD class is a scalar public-contract reference.</summary>
public sealed class FixedAssetDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FixedAsset>(e =>
        {
            e.ToTable("fa_asset", t =>
            {
                t.HasCheckConstraint("ck_fa_asset_code", "LEN([asset_code]) BETWEEN 1 AND 30 AND [asset_code] COLLATE Latin1_General_BIN2 NOT LIKE '%[^A-Z0-9_-]%'");
                t.HasCheckConstraint("ck_fa_asset_description", "LEN(TRIM([description])) BETWEEN 1 AND 200");
                t.HasCheckConstraint("ck_fa_asset_class", "[asset_class_id] > 0");
                t.HasCheckConstraint("ck_fa_asset_dates", "[in_service_date] >= [acquisition_date]");
                t.HasCheckConstraint("ck_fa_asset_amounts", "[cost] > 0 AND [residual] >= 0 AND [residual] < [cost] AND ROUND([cost], [currency_decimals]) = [cost] AND ROUND([residual], [currency_decimals]) = [residual]");
                t.HasCheckConstraint("ck_fa_asset_life", "[useful_life_months] BETWEEN 1 AND 600");
                t.HasCheckConstraint("ck_fa_asset_currency", "[currency] COLLATE Latin1_General_BIN2 LIKE '[A-Z][A-Z][A-Z]' AND [currency_decimals] BETWEEN 0 AND 4");
                t.HasCheckConstraint("ck_fa_asset_status", "[status] IN ('Draft','Pending','Rejected','Approved','Posted','Disposed')");
                t.HasCheckConstraint("ck_fa_asset_deleted", "([is_deleted] = 0 AND [deleted_at] IS NULL) OR ([is_deleted] = 1 AND [deleted_at] IS NOT NULL AND [status] IN ('Draft','Rejected'))");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.AssetCode).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.Description).HasMaxLength(200);
            e.Property(x => x.Cost).HasPrecision(19, 4);
            e.Property(x => x.Residual).HasPrecision(19, 4);
            e.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false).IsFixedLength();
            e.Property(x => x.SourceReference).HasMaxLength(100);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
            e.HasIndex(x => new { x.CompanyId, x.AssetCode }).IsUnique()
                .HasDatabaseName("ux_fa_asset_company_id_asset_code");
            e.HasIndex(x => new { x.CompanyId, x.Status, x.InServiceDate, x.Id })
                .HasDatabaseName("ix_fa_asset_company_id_status_in_service_date_id");
            e.HasIndex(x => new { x.CompanyId, x.AssetClassId })
                .HasDatabaseName("ix_fa_asset_company_id_asset_class_id");
            e.HasAlternateKey(x => new { x.CompanyId, x.Id });
        });
    }
}
