using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

public sealed class FiStatementManifestDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder) => modelBuilder.Entity<FiStatementManifestRecord>(e =>
    {
        e.ToTable("ar_statement_manifest", t =>
        {
            t.HasCheckConstraint("ck_ar_statement_manifest_owner", "[company_id] > 0 AND [created_by] > 0 AND [partner_id] > 0");
            t.HasCheckConstraint("ck_ar_statement_manifest_audit", "[version] = 1 AND [updated_at] IS NULL AND [updated_by] IS NULL");
            t.HasCheckConstraint("ck_ar_statement_manifest_currency", "[base_currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'");
            t.HasCheckConstraint("ck_ar_statement_manifest_range", "[from_date] <= [through_date] AND DATEDIFF(day, [from_date], [through_date]) < 366");
            t.HasCheckConstraint("ck_ar_statement_manifest_partner_kind", "[partner_kind] IN ('Customer', 'Supplier')");
            t.HasCheckConstraint("ck_ar_statement_manifest_rows", "ISJSON([rows_json]) = 1 AND [line_count] >= 0");
            t.HasTrigger("tr_ar_statement_manifest_immutable");
        });
        e.HasKey(x => x.Id);
        e.Property(x => x.Id).ValueGeneratedOnAdd();
        e.Property(x => x.CreatedAt).HasColumnType("datetime2(6)");
        e.Property(x => x.UpdatedAt).HasColumnType("datetime2(6)");
        e.Property(x => x.Version).IsConcurrencyToken();
        e.Property(x => x.PartnerKind).HasConversion<string>().HasMaxLength(10).IsUnicode(false)
            .HasDefaultValue(FiStatementPartnerKind.Customer).HasSentinel((FiStatementPartnerKind)(-1));
        e.Property(x => x.BaseCurrency).HasMaxLength(3).IsUnicode(false).IsFixedLength();
        e.Property(x => x.ActorScopeDigest).HasMaxLength(64).IsUnicode(false).IsRequired();
        e.Property(x => x.RowsJson).HasColumnType("nvarchar(max)").IsRequired();
        e.Property(x => x.RowsSha256).HasMaxLength(64).IsUnicode(false).IsRequired();
        e.HasIndex(x => new { x.CompanyId, x.PartnerKind, x.PartnerId, x.ExpiresAt });
    });
}
