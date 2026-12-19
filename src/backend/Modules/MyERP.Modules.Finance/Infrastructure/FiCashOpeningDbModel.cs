using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>FI-owned opening evidence; the MD fund account and SYS approval are scalar contract references.</summary>
public sealed class FiCashOpeningDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FiCashOpening>(e =>
        {
            e.ToTable("fi_cash_opening", t =>
            {
                t.HasCheckConstraint("ck_fi_cash_opening_refs", "[company_id] > 0 AND [fund_account_id] > 0 AND [version] > 0");
                t.HasCheckConstraint("ck_fi_cash_opening_currency", "[base_currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
                t.HasCheckConstraint("ck_fi_cash_opening_status", "[status] IN ('Draft','Pending','Rejected','Posted')");
                t.HasCheckConstraint("ck_fi_cash_opening_approval", "([status] = 'Draft' AND [approval_instance_id] IS NULL AND [approval_instance_version] IS NULL) OR ([status] <> 'Draft' AND [approval_instance_id] > 0 AND [approval_instance_version] > 0)");
                t.HasCheckConstraint("ck_fi_cash_opening_posting", "([status] <> 'Posted' AND [gl_source_key_id] IS NULL AND [gl_journal_id] IS NULL) OR ([status] = 'Posted' AND (([amount] = 0 AND [gl_source_key_id] IS NULL AND [gl_journal_id] IS NULL) OR ([amount] <> 0 AND [gl_source_key_id] > 0 AND [gl_journal_id] > 0)))");
                t.HasCheckConstraint("ck_fi_cash_opening_offset", "([offset_account_id] IS NULL OR [offset_account_id] > 0) AND ([amount] = 0 OR [status] = 'Draft' OR [offset_account_id] IS NOT NULL)");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.BaseCurrency).HasMaxLength(3).IsUnicode(false).IsFixedLength();
            e.Property(x => x.Amount).HasPrecision(19, 4);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
            e.HasIndex(x => new { x.CompanyId, x.FundAccountId }).IsUnique()
                .HasDatabaseName("ux_fi_cash_opening_company_fund");
            e.HasIndex(x => new { x.CompanyId, x.Status, x.EffectiveDate })
                .HasDatabaseName("ix_fi_cash_opening_company_status_date");
            e.HasIndex(x => new { x.CompanyId, x.ApprovalInstanceId }).IsUnique()
                .HasFilter("[approval_instance_id] IS NOT NULL")
                .HasDatabaseName("ux_fi_cash_opening_company_approval");
            e.HasOne<GlJournal>().WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.GlSourceKeyId, x.GlJournalId })
                .HasPrincipalKey(x => new { x.CompanyId, x.SourceKeyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<GlSourceKey>().WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.GlSourceKeyId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
