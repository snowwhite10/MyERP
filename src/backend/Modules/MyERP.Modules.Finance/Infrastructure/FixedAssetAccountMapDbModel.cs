using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

public sealed class FixedAssetAccountMapDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FixedAssetAccountMapping>(e =>
        {
            e.ToTable("fa_asset_account_map", t =>
            {
                t.HasCheckConstraint("ck_fa_asset_account_map_ids",
                    "[company_id] > 0 AND [asset_class_id] > 0 AND [asset_account_id] > 0 AND [clearing_account_id] > 0 AND [asset_account_id] <> [clearing_account_id] AND [version] > 0");
                t.HasTrigger("tr_fa_asset_account_map_guard");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.HasIndex(x => new { x.CompanyId, x.AssetClassId }).IsUnique()
                .HasDatabaseName("ux_fa_asset_account_map_company_id_asset_class_id");
        });
    }
}
