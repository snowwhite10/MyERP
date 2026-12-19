using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>Immutable saved FI report manifests (ADR-271); the trigger rejects every UPDATE and DELETE.</summary>
public sealed class FiReportManifestDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder) => modelBuilder.Entity<FiReportManifestRecord>(e =>
    {
        e.ToTable("ar_report_manifest", t =>
        {
            t.HasCheckConstraint("ck_ar_report_manifest_owner", "[company_id] > 0 AND [created_by] > 0");
            t.HasCheckConstraint("ck_ar_report_manifest_audit", "[version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
            t.HasCheckConstraint("ck_ar_report_manifest_kind", "[report_kind] IN ('ArDetail', 'ApDetail', 'OtherIncomeExpense', 'CashBook')");
            t.HasCheckConstraint("ck_ar_report_manifest_currency", "[currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
            t.HasCheckConstraint("ck_ar_report_manifest_size", "[page_size] BETWEEN 1 AND 200 AND [member_count] BETWEEN 0 AND 10000 AND [cutoff_sequence] > 0");
            t.HasCheckConstraint("ck_ar_report_manifest_payload", "ISJSON([manifest_json]) = 1 AND ISJSON([report_json]) = 1");
            t.HasTrigger("tr_ar_report_manifest_immutable");
        });
        e.HasKey(x => x.Id);
        e.Property(x => x.Id).ValueGeneratedOnAdd();
        e.Property(x => x.CreatedAt).HasColumnType("datetime2(6)");
        e.Property(x => x.UpdatedAt).HasColumnType("datetime2(6)");
        e.Property(x => x.Version).IsConcurrencyToken();
        e.Property(x => x.ReportKind).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
        e.Property(x => x.KindFilter).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
        e.Property(x => x.ActorScopeDigest).HasMaxLength(64).IsUnicode(false).IsRequired();
        e.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false).IsFixedLength();
        e.Property(x => x.ContentDigest).HasMaxLength(64).IsUnicode(false).IsRequired();
        e.Property(x => x.ManifestJson).HasColumnType("nvarchar(max)").IsRequired();
        e.Property(x => x.ReportJson).HasColumnType("nvarchar(max)").IsRequired();
        e.Property(x => x.PayloadSha256).HasMaxLength(64).IsUnicode(false).IsRequired();
        e.HasIndex(x => new { x.CompanyId, x.ExpiresAt });
    });
}
