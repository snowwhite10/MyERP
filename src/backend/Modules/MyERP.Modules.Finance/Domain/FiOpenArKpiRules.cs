namespace MyERP.Modules.Finance.Domain;

/// <summary>FI AR movement kinds. Unapplied receipts are evidence of cash, never a deduction from AR.</summary>
public enum FiOpenArAllocationKind { Credit, Settlement, UnappliedReceipt }

/// <summary>One FI Posted receivable principal from a fixed committed source set.</summary>
public sealed record FiOpenArPrincipal(long ReceivableId, long CompanyId, long CustomerId,
    long SourceId, DateOnly BusinessDate, long CommitSequence, bool Posted, long JournalId,
    string BaseCurrency, decimal OriginalBaseGross);

/// <summary>One saved FI credit or collection allocation. Its business date comes from the Posted source.</summary>
public sealed record FiOpenArAllocation(long AllocationId, long CompanyId, long ReceivableId,
    FiOpenArAllocationKind Kind, DateOnly BusinessDate, long CommitSequence, bool Posted,
    long JournalId, string BaseCurrency, decimal BaseAmount);

public enum FiOpenArKpiStatus { Ready, InvalidRequest, Incomplete, Overflow }

public sealed record FiOpenArKpiResult(FiOpenArKpiStatus Status, decimal? Amount,
    int PrincipalCount, int AppliedCount);

/// <summary>
/// Pure as-of base-gross AR arithmetic. FI's SQL owner must first freeze and verify a complete committed set,
/// including GL/source identity and current authorisation. This rule cannot infer historical AR from today's
/// mutable open balance. A malformed eligible item invalidates the whole result.
/// </summary>
public static class FiOpenArKpiRules
{
    private const decimal SqlMaximum = 999999999999999.9999m;

    public static FiOpenArKpiResult Calculate(long companyId, DateOnly asOf, long cutoffSequence,
        string? baseCurrency, IReadOnlyList<FiOpenArPrincipal>? principals,
        IReadOnlyList<FiOpenArAllocation>? allocations)
    {
        if (companyId <= 0 || asOf == default || cutoffSequence <= 0 || baseCurrency is null
            || baseCurrency.Length != 3 || baseCurrency.Any(c => c is < 'A' or > 'Z')
            || principals is null || allocations is null)
            return new(FiOpenArKpiStatus.InvalidRequest, null, 0, 0);

        var byId = new Dictionary<long, FiOpenArPrincipal>();
        var sourceIds = new HashSet<long>();
        foreach (var principal in principals)
        {
            if (principal.CommitSequence > cutoffSequence || principal.BusinessDate > asOf || !principal.Posted)
                continue;
            if (principal.ReceivableId <= 0 || principal.CompanyId != companyId || principal.CustomerId <= 0
                || principal.SourceId <= 0 || principal.CommitSequence <= 0 || principal.JournalId <= 0
                || principal.BaseCurrency != baseCurrency || !ValidAmount(principal.OriginalBaseGross)
                || !byId.TryAdd(principal.ReceivableId, principal) || !sourceIds.Add(principal.SourceId))
                return Incomplete();
        }

        var deductions = byId.Keys.ToDictionary(x => x, _ => 0m);
        // Credit and settlement live in separate FI tables and may legitimately share a numeric ID.
        var allocationIds = new HashSet<(FiOpenArAllocationKind Kind, long Id)>();
        var appliedCount = 0;
        foreach (var allocation in allocations)
        {
            if (allocation.CommitSequence > cutoffSequence || allocation.BusinessDate > asOf
                || !allocation.Posted || allocation.Kind == FiOpenArAllocationKind.UnappliedReceipt)
                continue;
            if (allocation.AllocationId <= 0 || allocation.CompanyId != companyId || allocation.ReceivableId <= 0
                || allocation.CommitSequence <= 0 || allocation.JournalId <= 0
                || allocation.BaseCurrency != baseCurrency || !ValidAmount(allocation.BaseAmount)
                || !Enum.IsDefined(allocation.Kind) || !allocationIds.Add((allocation.Kind, allocation.AllocationId))
                || !byId.TryGetValue(allocation.ReceivableId, out var principal)
                || allocation.BusinessDate < principal.BusinessDate)
                return Incomplete();
            try
            {
                deductions[allocation.ReceivableId] = checked(deductions[allocation.ReceivableId] + allocation.BaseAmount);
                appliedCount = checked(appliedCount + 1);
            }
            catch (OverflowException) { return Overflow(); }
            if (deductions[allocation.ReceivableId] > principal.OriginalBaseGross) return Incomplete();
        }

        try
        {
            decimal open = 0m;
            foreach (var principal in byId.Values)
                open = checked(open + principal.OriginalBaseGross - deductions[principal.ReceivableId]);
            if (open > SqlMaximum) return Overflow();
            return new(FiOpenArKpiStatus.Ready, open, byId.Count, appliedCount);
        }
        catch (OverflowException) { return Overflow(); }
    }

    private static bool ValidAmount(decimal amount) => amount > 0m && amount <= SqlMaximum
        && decimal.Round(amount, 4) == amount;
    private static FiOpenArKpiResult Incomplete() => new(FiOpenArKpiStatus.Incomplete, null, 0, 0);
    private static FiOpenArKpiResult Overflow() => new(FiOpenArKpiStatus.Overflow, null, 0, 0);
}
