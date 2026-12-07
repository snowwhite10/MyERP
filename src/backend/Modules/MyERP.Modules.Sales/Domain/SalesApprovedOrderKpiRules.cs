namespace MyERP.Modules.Sales.Domain;

/// <summary>A row from the SD owner's fixed, committed order source set.</summary>
public sealed record SalesApprovedOrderKpiSource(long OrderId, long CompanyId, SalesOrderStatus Status,
    DateTime? FirstApprovedAt, bool IsDeleted);

public enum SalesApprovedOrderKpiStatus { Ready, InvalidRequest, Incomplete }

public sealed record SalesApprovedOrderKpiResult(SalesApprovedOrderKpiStatus Status, int? Count);

/// <summary>
/// Counts first-approved orders from a caller-supplied fixed set. The SD owner must establish SQL
/// completeness, authorization, scope and the committed cutoff before using this rule.
/// </summary>
public static class SalesApprovedOrderKpiRules
{
    public static SalesApprovedOrderKpiResult Count(long companyId, DateOnly from, DateOnly through,
        IReadOnlyList<SalesApprovedOrderKpiSource>? sources)
    {
        if (companyId <= 0 || sources is null || through < from ||
            through.DayNumber - from.DayNumber >= 366)
            return new(SalesApprovedOrderKpiStatus.InvalidRequest, null);

        var seen = new HashSet<long>();
        var count = 0;
        foreach (var source in sources)
        {
            if (source is null || source.OrderId <= 0 || source.CompanyId != companyId ||
                !Enum.IsDefined(source.Status))
                return new(SalesApprovedOrderKpiStatus.Incomplete, null);
            if (source.Status != SalesOrderStatus.Approved)
                continue;
            if (source.FirstApprovedAt is not { } firstApprovedAt)
                return new(SalesApprovedOrderKpiStatus.Incomplete, null);
            var firstDate = DateOnly.FromDateTime(firstApprovedAt);
            if (firstDate < from || firstDate > through)
                continue;
            if (!seen.Add(source.OrderId))
                return new(SalesApprovedOrderKpiStatus.Incomplete, null);
            count++;
        }
        return new(SalesApprovedOrderKpiStatus.Ready, count);
    }
}
