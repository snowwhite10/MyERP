using System.Globalization;
using MyERP.Shared.Auditing;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Reporting.Application;

/// <summary>Audits a completed BI export before any response bytes are sent. Tokens and row contents are excluded.</summary>
public sealed class ReportingExportAudit(MyErpDbContext db, IAuditTrail audit, ICurrentUser user,
    ICurrentCompany company)
{
    public async Task RecordAsync(string report, int rowCount, DateOnly from, DateOnly through,
        CancellationToken token)
    {
        audit.AddSecurityEvent(new SecurityAuditEvent(AuditActions.Export, user.UserId, null, company.CompanyId,
            new Dictionary<string, object?> { ["report"] = report, ["rowCount"] = rowCount,
                ["from"] = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ["through"] = through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }));
        await db.SaveChangesAsync(token);
    }
}
