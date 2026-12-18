namespace MyERP.Modules.Finance.Domain;

/// <summary>FI's saved source classification; only the two sales kinds contribute to revenue.</summary>
public enum FiRevenueKpiSourceKind { SalesInvoice, SalesCredit, CashReceipt, OtherJournal }

/// <summary>A row already selected by FI's committed source reader. BaseNetAmount excludes tax.</summary>
public sealed record FiRevenueKpiSource(long SourceId, long CompanyId, FiRevenueKpiSourceKind Kind,
    DateOnly BusinessDate, long CommitSequence, bool Posted, long JournalId, string BaseCurrency,
    decimal BaseNetAmount);

public enum FiRevenueKpiStatus { Ready, InvalidRequest, Incomplete, Overflow }

public sealed record FiRevenueKpiResult(FiRevenueKpiStatus Status, decimal? Amount, int SourceCount);

/// <summary>
/// Exact FI revenue calculation over a caller-supplied fixed committed set. The SQL owner reader must establish
/// completeness, permission, company scope and durability before calling this rule; this class never reads a table.
/// </summary>
public static class FiRevenueKpiRules
{
    public static FiRevenueKpiResult Calculate(long companyId, DateOnly from, DateOnly through,
        long cutoffSequence, string? baseCurrency, IReadOnlyList<FiRevenueKpiSource>? sources)
    {
        if (companyId <= 0 || cutoffSequence <= 0 || string.IsNullOrWhiteSpace(baseCurrency) || sources is null
            || through < from || through.DayNumber - from.DayNumber >= 366)
            return new(FiRevenueKpiStatus.InvalidRequest, null, 0);

        var seen = new HashSet<(FiRevenueKpiSourceKind Kind, long Id)>();
        decimal amount = 0m;
        var count = 0;
        foreach (var source in sources)
        {
            if (source.BusinessDate < from || source.BusinessDate > through ||
                source.CommitSequence > cutoffSequence || !source.Posted ||
                source.Kind is not (FiRevenueKpiSourceKind.SalesInvoice or FiRevenueKpiSourceKind.SalesCredit))
                continue;

            if (source.SourceId <= 0 || source.CommitSequence <= 0 || source.JournalId <= 0 ||
                source.CompanyId != companyId || source.BaseCurrency != baseCurrency ||
                source.BaseNetAmount < 0m || !seen.Add((source.Kind, source.SourceId)))
                return new(FiRevenueKpiStatus.Incomplete, null, 0);

            try
            {
                amount = checked(amount + (source.Kind == FiRevenueKpiSourceKind.SalesInvoice
                    ? source.BaseNetAmount : -source.BaseNetAmount));
                count = checked(count + 1);
            }
            catch (OverflowException)
            {
                return new(FiRevenueKpiStatus.Overflow, null, 0);
            }
        }
        return new(FiRevenueKpiStatus.Ready, amount, count);
    }
}
