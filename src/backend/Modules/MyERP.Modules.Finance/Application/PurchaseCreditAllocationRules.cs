namespace MyERP.Modules.Finance.Application;

/// <summary>FI-owned Posted payable evidence read under the supplier and payable locks before credit posting.</summary>
public sealed record PurchaseCreditPayable(long PayableId, long CompanyId, long SupplierId, string Currency,
    DateOnly PostingDate, decimal OriginalAmount, decimal OpenAmount);

public sealed record PurchaseCreditAllocation(long PayableId, decimal Amount);
public sealed record PurchaseCreditAllocationError(string Field, string Reason);
public sealed record PurchaseCreditAllocationDecision(IReadOnlyList<PurchaseCreditAllocation> Lines,
    IReadOnlyList<PurchaseCreditAllocationError> Errors);

/// <summary>
/// FI purchase credit preflight. The caller must reread every payable with ordered locks in its posting transaction;
/// this pure rule does not reserve balances or create a Posted credit. No invalid line may produce a partial plan.
/// Amounts are company base currency DECIMAL(19,4); document currency and FX policy need another work unit.
/// </summary>
public static class PurchaseCreditAllocationRules
{
    private const decimal MoneyLimit = 1_000_000_000_000_000m;

    public static PurchaseCreditAllocationDecision Check(long companyId, long supplierId, string? currency,
        DateOnly creditDate, decimal total, IReadOnlyList<PurchaseCreditAllocation>? lines,
        IReadOnlyList<PurchaseCreditPayable>? payables)
    {
        var errors = new List<PurchaseCreditAllocationError>();
        if (companyId <= 0) errors.Add(new("companyId", "Must be positive."));
        if (supplierId <= 0) errors.Add(new("supplierId", "Must be positive."));
        if (currency is null || currency.Length != 3 || currency.Any(c => c is < 'A' or > 'Z'))
            errors.Add(new("currency", "Use an upper-case three-letter base currency."));
        if (!ValidMoney(total)) errors.Add(new("total", "Must be positive DECIMAL(19,4)."));
        if (lines is null || lines.Count is < 1 or > 1000)
            errors.Add(new("lines", "Provide 1 to 1000 distinct payable allocations."));

        var targets = new Dictionary<long, PurchaseCreditPayable>();
        if (payables is not null)
            foreach (var target in payables)
                if (target is not null && target.PayableId > 0 && !targets.TryAdd(target.PayableId, target))
                    errors.Add(new("payables", "Duplicate payable evidence."));

        var seen = new HashSet<long>();
        decimal allocated = 0;
        if (lines is not null)
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line is null || line.PayableId <= 0)
                {
                    errors.Add(new($"lines[{i}].payableId", "Must identify a payable."));
                    continue;
                }
                if (!seen.Add(line.PayableId))
                    errors.Add(new($"lines[{i}].payableId", "Payable occurs more than once."));
                if (!ValidMoney(line.Amount))
                    errors.Add(new($"lines[{i}].amount", "Must be positive DECIMAL(19,4)."));
                if (!targets.TryGetValue(line.PayableId, out var target) ||
                    target.CompanyId != companyId || target.SupplierId != supplierId ||
                    target.Currency != currency || target.PostingDate > creditDate ||
                    !ValidMoney(target.OriginalAmount) || target.OpenAmount < 0 ||
                    target.OpenAmount > target.OriginalAmount)
                    errors.Add(new($"lines[{i}].payableId", "Posted payable is missing or incompatible."));
                else if (line.Amount > target.OpenAmount)
                    errors.Add(new($"lines[{i}].amount", "Exceeds current open payable."));
                try { allocated = checked(allocated + line.Amount); }
                catch (OverflowException) { errors.Add(new("total", "Allocation total overflows.")); }
            }

        if (errors.All(x => x.Field != "total") && allocated != total)
            errors.Add(new("total", "Must equal the sum of allocations."));
        return errors.Count > 0
            ? new([], errors)
            : new(lines!.OrderBy(x => x.PayableId).ToArray(), []);
    }

    private static bool ValidMoney(decimal value) => value > 0 && value < MoneyLimit &&
        decimal.Round(value, 4) == value;
}
