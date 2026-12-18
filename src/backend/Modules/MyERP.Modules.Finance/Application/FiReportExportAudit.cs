using MyERP.Shared.Auditing;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// Writes one <c>EXPORT</c> security audit row for a successful FI report export (WU-BI-001b, ADR-275). It runs after
/// the frozen export has been built and before any byte is sent, so a failed audit write returns 500 with no file.
/// The detail holds only the report code, filters and row count; never the continuation／export token.
/// </summary>
public sealed class FiReportExportAudit(MyErpDbContext db, IAuditTrail audit, ICurrentUser user,
    ICurrentCompany company)
{
    public async Task RecordAsync(string report, int rowCount, IReadOnlyDictionary<string, object?> filters,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(report);
        ArgumentNullException.ThrowIfNull(filters);
        var detail = new Dictionary<string, object?>(filters, StringComparer.Ordinal)
        {
            ["report"] = report,
            ["rowCount"] = rowCount
        };
        audit.AddSecurityEvent(new SecurityAuditEvent(AuditActions.Export, user.UserId, null, company.CompanyId,
            detail));
        await db.SaveChangesAsync(cancellationToken);
    }
}
