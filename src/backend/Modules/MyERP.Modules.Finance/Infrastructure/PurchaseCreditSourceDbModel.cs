using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>Company-keyed committed credit evidence; the posting service writes both tables in one transaction.</summary>
public sealed class PurchaseCreditSourceDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PurchaseCreditSource>(e =>
        {
            e.ToTable("ap_purchase_credit_source", t =>
            {
                t.HasCheckConstraint("ck_ap_purchase_credit_source_refs",
                    "[company_id] > 0 AND [document_id] > 0 AND [document_version] > 0 AND [supplier_id] > 0 AND [gl_journal_id] > 0 AND LEN(TRIM([fingerprint])) > 0");
                t.HasCheckConstraint("ck_ap_purchase_credit_source_amount", "[total_base_amount] > 0");
                t.HasCheckConstraint("ck_ap_purchase_credit_source_currency",
                    "[currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
                t.HasTrigger("tr_ap_purchase_credit_source_immutable");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false).IsFixedLength();
            e.Property(x => x.TotalBaseAmount).HasPrecision(19, 4);
            e.Property(x => x.Fingerprint).HasMaxLength(128).IsUnicode(false);
            e.HasIndex(x => new { x.CompanyId, x.DocumentId }).IsUnique()
                .HasDatabaseName("ux_ap_purchase_credit_source_company_id_document_id");
            e.HasIndex(x => new { x.CompanyId, x.GlJournalId }).IsUnique()
                .HasDatabaseName("ux_ap_purchase_credit_source_company_id_gl_journal_id");
            e.HasAlternateKey(x => new { x.CompanyId, x.Id });
            e.HasOne<PurchaseCreditDocument>().WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.DocumentId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<GlJournal>().WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.GlJournalId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseCreditAllocationSource>(e =>
        {
            e.ToTable("ap_purchase_credit_allocation", t =>
            {
                t.HasCheckConstraint("ck_ap_purchase_credit_allocation_refs",
                    "[company_id] > 0 AND [source_id] > 0 AND [payable_id] > 0");
                t.HasCheckConstraint("ck_ap_purchase_credit_allocation_amount", "[base_amount] > 0");
                t.HasTrigger("tr_ap_purchase_credit_allocation_immutable");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.BaseAmount).HasPrecision(19, 4);
            e.HasIndex(x => new { x.CompanyId, x.SourceId, x.PayableId }).IsUnique()
                .HasDatabaseName("ux_ap_purchase_credit_allocation_company_id_source_id_payable_id");
            e.HasOne<PurchaseCreditSource>().WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.SourceId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PostedPayable>().WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.PayableId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
