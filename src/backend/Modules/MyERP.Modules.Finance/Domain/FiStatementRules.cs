namespace MyERP.Modules.Finance.Domain;

/// <summary>Accounting direction of an already committed FI source line.</summary>
public enum FiStatementMovementKind { Charge, Credit, Allocation }

/// <summary>Saved FI evidence. The SQL owner verifies GL/source identity and freezes the committed set.</summary>
public sealed record FiStatementMovement(long LineId, long CompanyId, long PartnerId,
    string BaseCurrency, DateOnly BusinessDate, DateTime PostingTime, long PostingSequence,
    FiStatementMovementKind Kind, decimal BaseAmount, bool Posted,
    string SourceModule, long SourceId, long JournalId);

public enum FiStatementStatus { Ready, InvalidRequest, Incomplete, Overflow }

public sealed record FiStatementLine(FiStatementMovement Movement, decimal SignedAmount,
    decimal RunningBalance);

public sealed record FiStatementResult(FiStatementStatus Status, decimal? Opening,
    decimal? Charges, decimal? Credits, decimal? Allocations, decimal? Closing,
    IReadOnlyList<FiStatementLine> Lines);

/// <summary>Pure ledger arithmetic over one verified, immutable committed FI source set.</summary>
public static class FiStatementRules
{
    private const decimal SqlMaximum = 999999999999999.9999m;

    public static FiStatementResult Calculate(long companyId, long partnerId, string? baseCurrency,
        DateOnly from, DateOnly through, IReadOnlyList<FiStatementMovement>? movements)
    {
        if (companyId <= 0 || partnerId <= 0 || from == default || through == default
            || from > through || through.DayNumber - from.DayNumber >= 366
            || baseCurrency is null || baseCurrency.Length != 3
            || baseCurrency.Any(c => c is < 'A' or > 'Z') || movements is null)
            return Failure(FiStatementStatus.InvalidRequest);

        var seen = new HashSet<(FiStatementMovementKind Kind, long LineId)>();
        var eligible = new List<FiStatementMovement>();
        foreach (var row in movements)
        {
            if (row.BusinessDate > through) continue;
            if (row.LineId <= 0 || row.CompanyId != companyId || row.PartnerId != partnerId
                || row.BaseCurrency != baseCurrency || row.BusinessDate == default
                || row.PostingTime == default || row.PostingSequence <= 0
                || !Enum.IsDefined(row.Kind) || row.BaseAmount <= 0
                || decimal.Round(row.BaseAmount, 4) != row.BaseAmount
                || row.BaseAmount > SqlMaximum || !row.Posted
                || string.IsNullOrWhiteSpace(row.SourceModule) || row.SourceId <= 0
                || row.JournalId <= 0 || !seen.Add((row.Kind, row.LineId)))
                return Failure(FiStatementStatus.Incomplete);
            eligible.Add(row);
        }

        try
        {
            decimal opening = 0, charges = 0, credits = 0, allocations = 0;
            var lines = new List<FiStatementLine>();
            var ordered = eligible.OrderBy(x => x.BusinessDate).ThenBy(x => x.PostingTime)
                .ThenBy(x => x.Kind).ThenBy(x => x.SourceId).ThenBy(x => x.LineId);
            foreach (var row in ordered)
            {
                var signed = row.Kind == FiStatementMovementKind.Charge
                    ? row.BaseAmount : -row.BaseAmount;
                if (row.BusinessDate < from)
                {
                    opening = CheckedSql(checked(opening + signed));
                    continue;
                }
                switch (row.Kind)
                {
                    case FiStatementMovementKind.Charge:
                        charges = CheckedSql(checked(charges + row.BaseAmount)); break;
                    case FiStatementMovementKind.Credit:
                        credits = CheckedSql(checked(credits + row.BaseAmount)); break;
                    case FiStatementMovementKind.Allocation:
                        allocations = CheckedSql(checked(allocations + row.BaseAmount)); break;
                }
                var priorBalance = lines.Count == 0 ? opening : lines[^1].RunningBalance;
                lines.Add(new FiStatementLine(row, signed, CheckedSql(checked(priorBalance + signed))));
            }
            var closing = lines.Count == 0 ? opening : lines[^1].RunningBalance;
            return new(FiStatementStatus.Ready, opening, charges, credits, allocations, closing, lines);
        }
        catch (OverflowException) { return Failure(FiStatementStatus.Overflow); }
    }

    private static decimal CheckedSql(decimal value) => value is > SqlMaximum or < -SqlMaximum
        ? throw new OverflowException() : value;

    private static FiStatementResult Failure(FiStatementStatus status) =>
        new(status, null, null, null, null, null, []);
}
