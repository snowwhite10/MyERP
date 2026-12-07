using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

public sealed class FiCashBookDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GlJournalLine>().HasAlternateKey(x =>
            new { x.CompanyId, x.JournalId, x.Id, x.AccountId });
        modelBuilder.Entity<GlJournal>().HasAlternateKey(x =>
            new { x.CompanyId, x.SourceKeyId, x.Id });
        modelBuilder.Entity<FiCashBookLine>(e =>
        {
            e.ToTable("fi_cash_book_line", t =>
            {
                t.HasCheckConstraint("ck_fi_cash_book_line_refs",
                    "[company_id] > 0 AND [fund_account_id] > 0 AND [gl_account_id] > 0 AND [journal_id] > 0 AND [journal_line_id] > 0 AND [source_key_id] > 0");
                t.HasCheckConstraint("ck_fi_cash_book_line_side",
                    "([debit] > 0 AND [credit] = 0) OR ([debit] = 0 AND [credit] > 0)");
                t.HasCheckConstraint("ck_fi_cash_book_line_currency",
                    "[base_currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.BaseCurrency).HasMaxLength(3).IsUnicode(false).IsFixedLength();
            e.Property(x => x.Debit).HasPrecision(19, 4);
            e.Property(x => x.Credit).HasPrecision(19, 4);
            e.Property(x => x.PostedAt).HasPrecision(6);
            e.HasIndex(x => new { x.CompanyId, x.JournalLineId }).IsUnique()
                .HasDatabaseName("ux_fi_cash_book_line_company_journal_line");
            e.HasIndex(x => new { x.CompanyId, x.FundAccountId, x.BusinessDate, x.PostedAt, x.JournalId, x.JournalLineId })
                .HasDatabaseName("ix_fi_cash_book_line_company_fund_date_posted");
            e.HasIndex(x => new { x.CompanyId, x.JournalId });
            e.HasIndex(x => new { x.CompanyId, x.SourceKeyId });
            e.HasOne<GlJournalLine>().WithMany().HasForeignKey(x =>
                    new { x.CompanyId, x.JournalId, x.JournalLineId, x.GlAccountId })
                .HasPrincipalKey(x => new { x.CompanyId, x.JournalId, x.Id, x.AccountId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<GlJournal>().WithMany().HasForeignKey(x =>
                    new { x.CompanyId, x.SourceKeyId, x.JournalId })
                .HasPrincipalKey(x => new { x.CompanyId, x.SourceKeyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<GlSourceKey>().WithMany().HasForeignKey(x => new { x.CompanyId, x.SourceKeyId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
