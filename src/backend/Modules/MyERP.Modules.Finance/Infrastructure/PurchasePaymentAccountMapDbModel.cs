using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>採購付款與付款核銷科目映射（WU-FI-006a4a；REQ_DS43.241；ADR-251）。</summary>
public sealed class PurchasePaymentAccountMapDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PurchasePaymentAccountMapping>(e =>
        {
            e.ToTable("gl_purchase_payment_account_map", t =>
            {
                t.HasCheckConstraint("ck_gl_purchase_payment_account_map_identity", "[company_id] > 0 AND [version] > 0");
                t.HasCheckConstraint("ck_gl_purchase_payment_account_map_codes",
                    "LEN(TRIM([unapplied_payment_account_code])) > 0 AND LEN(TRIM([payable_account_code])) > 0");
                // 暫付與應付控制相同時，核銷分錄借貸同一科目、暫付餘額永不清除；忽略大小寫與前後空白比較。
                t.HasCheckConstraint("ck_gl_purchase_payment_account_map_distinct",
                    "UPPER(TRIM([unapplied_payment_account_code])) <> UPPER(TRIM([payable_account_code]))");
                t.HasTrigger("tr_gl_purchase_payment_account_map_guard");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.UnappliedPaymentAccountCode).HasMaxLength(PurchasePaymentAccountMapping.CodeMaxLength).IsUnicode(false);
            e.Property(x => x.PayableAccountCode).HasMaxLength(PurchasePaymentAccountMapping.CodeMaxLength).IsUnicode(false);
            e.HasIndex(x => x.CompanyId).IsUnique().HasDatabaseName("ux_gl_purchase_payment_account_map_company_id");
        });
    }
}
