using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>WU-FI-006a3: payment write-off Draft and allocation lines (REQ_DS43.239–240); no GL/AP balance changes.</summary>
public sealed class PurchasePaymentSettlementDocumentDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PurchasePaymentSettlementDocument>(e =>
        {
            e.ToTable("ap_payment_settlement_doc", t =>
            {
                t.HasCheckConstraint("ck_ap_payment_settlement_doc_status",
                    "[status] IN ('Draft','Pending','Rejected','Approved','Posted')");
                t.HasCheckConstraint("ck_ap_payment_settlement_doc_refs",
                    "[supplier_id] > 0 AND [payment_id] > 0 AND LEN(TRIM([document_no])) > 0");
                t.HasCheckConstraint("ck_ap_payment_settlement_doc_total", "[total_amount] > 0");
                t.HasCheckConstraint("ck_ap_payment_settlement_doc_currency",
                    "[currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
                t.HasCheckConstraint("ck_ap_payment_settlement_doc_deleted",
                    "([is_deleted] = 0 AND [deleted_at] IS NULL) OR ([is_deleted] = 1 AND [deleted_at] IS NOT NULL AND [status] IN ('Draft','Rejected'))");
                t.HasCheckConstraint("ck_ap_payment_settlement_doc_custom_fields_json",
                    "[custom_fields] IS NULL OR ISJSON([custom_fields]) = 1");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.DocumentNo).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false).IsFixedLength();
            e.Property(x => x.TotalAmount).HasPrecision(19, 4);
            e.Property(x => x.Remark).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
            e.HasIndex(x => new { x.CompanyId, x.DocumentNo }).IsUnique()
                .HasDatabaseName("ux_ap_payment_settlement_doc_company_id_document_no");
            e.HasIndex(x => new { x.CompanyId, x.Status, x.BusinessDate, x.Id })
                .HasDatabaseName("ix_ap_payment_settlement_doc_company_id_status_business_date_id");
            e.HasIndex(x => new { x.CompanyId, x.SupplierId, x.BusinessDate })
                .HasDatabaseName("ix_ap_payment_settlement_doc_company_id_supplier_id_business_date");
            e.HasIndex(x => new { x.CompanyId, x.PaymentId })
                .HasDatabaseName("ix_ap_payment_settlement_doc_company_id_payment_id");
            e.HasAlternateKey(x => new { x.CompanyId, x.Id });
        });

        modelBuilder.Entity<PurchasePaymentSettlementDocumentLine>(e =>
        {
            e.ToTable("ap_payment_settlement_doc_line", t =>
            {
                t.HasCheckConstraint("ck_ap_payment_settlement_doc_line_amount", "[amount] > 0");
                t.HasCheckConstraint("ck_ap_payment_settlement_doc_line_line_no", "[line_no] BETWEEN 1 AND 1000");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.SettlementDocumentId).HasColumnName("settlement_doc_id");
            e.Property(x => x.Amount).HasPrecision(19, 4);
            e.HasIndex(x => new { x.CompanyId, x.SettlementDocumentId, x.PayableId }).IsUnique()
                .HasDatabaseName("ux_ap_payment_settlement_doc_line_company_id_settlement_doc_id_payable_id");
            e.HasIndex(x => new { x.CompanyId, x.SettlementDocumentId, x.LineNo }).IsUnique()
                .HasDatabaseName("ux_ap_payment_settlement_doc_line_company_id_settlement_doc_id_line_no");
            e.HasIndex(x => new { x.CompanyId, x.PayableId })
                .HasDatabaseName("ix_ap_payment_settlement_doc_line_company_id_payable_id");
            e.HasOne<PurchasePaymentSettlementDocument>().WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.SettlementDocumentId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PostedPayable>().WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.PayableId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
