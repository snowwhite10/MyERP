using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>Company-scoped Draft tables. Cross-module supplier reference is checked by the application.</summary>
public sealed class PurchaseCreditDocumentDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PurchaseCreditDocument>(e =>
        {
            e.ToTable("ap_purchase_credit_doc", t =>
            {
                t.HasCheckConstraint("ck_ap_purchase_credit_doc_status",
                    "[status] IN ('Draft','Pending','Rejected','Approved','Posted')");
                t.HasCheckConstraint("ck_ap_purchase_credit_doc_supplier", "[supplier_id] > 0 AND LEN(TRIM([document_no])) > 0");
                t.HasCheckConstraint("ck_ap_purchase_credit_doc_total", "[total_amount] > 0");
                t.HasCheckConstraint("ck_ap_purchase_credit_doc_currency",
                    "[currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
                t.HasCheckConstraint("ck_ap_purchase_credit_doc_deleted",
                    "([is_deleted] = 0 AND [deleted_at] IS NULL) OR ([is_deleted] = 1 AND [deleted_at] IS NOT NULL AND [status] IN ('Draft','Rejected'))");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.DocumentNo).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false).IsFixedLength();
            e.Property(x => x.TotalAmount).HasPrecision(19, 4);
            e.Property(x => x.Remark).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
            e.HasIndex(x => new { x.CompanyId, x.DocumentNo }).IsUnique()
                .HasDatabaseName("ux_ap_purchase_credit_doc_company_id_document_no");
            e.HasIndex(x => new { x.CompanyId, x.Status, x.BusinessDate, x.Id })
                .HasDatabaseName("ix_ap_purchase_credit_doc_company_id_status_business_date_id");
            e.HasIndex(x => new { x.CompanyId, x.SupplierId, x.BusinessDate })
                .HasDatabaseName("ix_ap_purchase_credit_doc_company_id_supplier_id_business_date");
            e.HasAlternateKey(x => new { x.CompanyId, x.Id });
        });
        modelBuilder.Entity<PurchaseCreditDocumentLine>(e =>
        {
            e.ToTable("ap_purchase_credit_doc_line", t =>
            {
                t.HasCheckConstraint("ck_ap_purchase_credit_doc_line_amount", "[amount] > 0");
                t.HasCheckConstraint("ck_ap_purchase_credit_doc_line_line_no", "[line_no] BETWEEN 1 AND 1000");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.Amount).HasPrecision(19, 4);
            e.HasIndex(x => new { x.CompanyId, x.CreditDocumentId, x.PayableId }).IsUnique()
                .HasDatabaseName("ux_ap_purchase_credit_doc_line_company_id_credit_doc_id_payable_id");
            e.HasIndex(x => new { x.CompanyId, x.CreditDocumentId, x.LineNo }).IsUnique()
                .HasDatabaseName("ux_ap_purchase_credit_doc_line_company_id_credit_doc_id_line_no");
            e.HasOne<PurchaseCreditDocument>().WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.CreditDocumentId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PostedPayable>().WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.PayableId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
