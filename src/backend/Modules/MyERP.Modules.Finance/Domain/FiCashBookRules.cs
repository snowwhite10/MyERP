namespace MyERP.Modules.Finance.Domain;

/// <summary>One verified, committed cash-side GL line with its original fund identity.</summary>
public sealed record FiCashBookMovement(long JournalLineId, long CompanyId, long FundAccountId,
    string BaseCurrency, DateOnly BusinessDate, DateTime PostedAt, long JournalId,
    long SourceKeyId, long GlAccountId, decimal Debit, decimal Credit);

public enum FiCashBookStatus { Ready, InvalidRequest, Incomplete, Overflow, Expired }

public sealed record FiCashBookRunningLine(FiCashBookMovement Movement, decimal RunningBalance);

public sealed record FiCashBookResult(FiCashBookStatus Status, decimal? Opening, decimal? Debits,
    decimal? Credits, decimal? Closing, IReadOnlyList<FiCashBookRunningLine> Lines, int TotalCount);

/// <summary>Arithmetic only. The SQL owner must verify posting and opening completeness first.</summary>
public static class FiCashBookRules
{
    private const decimal SqlMaximum = 999999999999999.9999m;

    public static FiCashBookResult Calculate(long companyId, long fundAccountId, string? baseCurrency,
        DateOnly from, DateOnly through, bool openingVerified,
        IReadOnlyList<FiCashBookMovement>? movements)
    {
        if (companyId <= 0 || fundAccountId <= 0 || from == default || through == default
            || from > through || through.DayNumber - from.DayNumber >= 366
            || baseCurrency is null || baseCurrency.Length != 3
            || baseCurrency.Any(c => c is < 'A' or > 'Z') || movements is null)
            return Failure(FiCashBookStatus.InvalidRequest);
        if (!openingVerified) return Failure(FiCashBookStatus.Incomplete);

        var seen = new HashSet<long>();
        var eligible = new List<FiCashBookMovement>();
        foreach (var row in movements)
        {
            if (row is null) return Failure(FiCashBookStatus.Incomplete);
            if (row.BusinessDate > through) continue;
            if (row.JournalLineId <= 0 || row.CompanyId != companyId
                || row.FundAccountId != fundAccountId || row.BaseCurrency != baseCurrency
                || row.BusinessDate == default || row.PostedAt == default || row.JournalId <= 0
                || row.SourceKeyId <= 0 || row.GlAccountId <= 0
                || (row.Debit <= 0) == (row.Credit <= 0)
                || row.Debit < 0 || row.Credit < 0
                || decimal.Round(row.Debit, 4) != row.Debit
                || decimal.Round(row.Credit, 4) != row.Credit
                || row.Debit > SqlMaximum || row.Credit > SqlMaximum
                || !seen.Add(row.JournalLineId))
                return Failure(FiCashBookStatus.Incomplete);
            eligible.Add(row);
        }

        try
        {
            decimal opening = 0, debits = 0, credits = 0;
            var lines = new List<FiCashBookRunningLine>();
            var ordered = eligible.OrderBy(x => x.BusinessDate).ThenBy(x => x.PostedAt)
                .ThenBy(x => x.JournalId).ThenBy(x => x.JournalLineId);
            foreach (var row in ordered)
            {
                var delta = checked(row.Debit - row.Credit);
                if (row.BusinessDate < from)
                {
                    opening = CheckedSql(checked(opening + delta));
                    continue;
                }
                debits = CheckedSql(checked(debits + row.Debit));
                credits = CheckedSql(checked(credits + row.Credit));
                var prior = lines.Count == 0 ? opening : lines[^1].RunningBalance;
                lines.Add(new(row, CheckedSql(checked(prior + delta))));
            }
            return new(FiCashBookStatus.Ready, opening, debits, credits,
                lines.Count == 0 ? opening : lines[^1].RunningBalance, lines, lines.Count);
        }
        catch (OverflowException) { return Failure(FiCashBookStatus.Overflow); }
    }

    internal static FiCashBookResult Failure(FiCashBookStatus status) =>
        new(status, null, null, null, null, [], 0);

    private static decimal CheckedSql(decimal value) => value is > SqlMaximum or < -SqlMaximum
        ? throw new OverflowException() : value;
}
