using MyERP.Modules.Finance.Domain;

namespace MyERP.ArchitectureTests;

public sealed class FiOpenArKpiRulesTests
{
    private static readonly DateOnly AsOf = new(2026, 12, 2);

    private static FiOpenArPrincipal Principal(long id = 1, decimal amount = 100m,
        DateOnly? date = null, long company = 1, long journal = 11, bool posted = true) =>
        new(id, company, 42, id + 100, date ?? AsOf, 1, posted, journal, "TWD", amount);

    private static FiOpenArAllocation Allocation(long id, FiOpenArAllocationKind kind, decimal amount,
        long principal = 1, DateOnly? date = null, long company = 1, bool posted = true) =>
        new(id, company, principal, kind, date ?? AsOf, 1, posted, id + 200, "TWD", amount);

    [Fact]
    public void BI_FI_AR_001_UsesDatedCreditAndSettlementButNeverUnappliedCash()
    {
        var result = FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD", [Principal(amount: 123.4567m)],
            [Allocation(1, FiOpenArAllocationKind.Credit, 20.0001m),
             Allocation(2, FiOpenArAllocationKind.Settlement, 3.4566m),
             Allocation(3, FiOpenArAllocationKind.UnappliedReceipt, 50m)]);
        Assert.Equal(FiOpenArKpiStatus.Ready, result.Status);
        Assert.Equal(100m, result.Amount);
        Assert.Equal(1, result.PrincipalCount);
        Assert.Equal(2, result.AppliedCount);
    }

    [Fact]
    public void BI_FI_AR_002_EmptyAndPriorDayUseIndependentAsOfSet()
    {
        Assert.Equal(0m, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD", [], []).Amount);
        var principal = Principal(date: new DateOnly(2024, 2, 29));
        var credit = Allocation(1, FiOpenArAllocationKind.Credit, 25m, date: AsOf);
        Assert.Equal(100m, FiOpenArKpiRules.Calculate(1, AsOf.AddDays(-1), 1, "TWD",
            [principal], [credit]).Amount);
        Assert.Equal(75m, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [principal], [credit]).Amount);
    }

    [Fact]
    public void BI_FI_AR_003_DuplicateMissingAndOverAllocatedEvidenceFailsClosed()
    {
        var principal = Principal();
        Assert.Equal(FiOpenArKpiStatus.Incomplete, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [principal, principal], []).Status);
        Assert.Equal(FiOpenArKpiStatus.Incomplete, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [Principal(journal: 0)], []).Status);
        Assert.Equal(FiOpenArKpiStatus.Incomplete, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [principal], [Allocation(1, FiOpenArAllocationKind.Credit, 1m, principal: 999)]).Status);
        Assert.Equal(FiOpenArKpiStatus.Incomplete, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [principal], [Allocation(1, FiOpenArAllocationKind.Credit, 101m)]).Status);
        Assert.Equal(FiOpenArKpiStatus.Incomplete, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [principal], [Allocation(1, FiOpenArAllocationKind.Credit, 1m),
                Allocation(1, FiOpenArAllocationKind.Credit, 1m)]).Status);
        Assert.Equal(98m, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [principal], [Allocation(1, FiOpenArAllocationKind.Credit, 1m),
                Allocation(1, FiOpenArAllocationKind.Settlement, 1m)]).Amount);
    }

    [Fact]
    public void BI_FI_AR_004_StateCompanyCurrencyAndCutoffAreFailClosed()
    {
        Assert.Equal(0m, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [Principal(posted: false)], []).Amount);
        Assert.Equal(FiOpenArKpiStatus.Incomplete, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [Principal(company: 2)], []).Status);
        Assert.Equal(FiOpenArKpiStatus.Incomplete, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [Principal()], [Allocation(1, FiOpenArAllocationKind.Credit, 1m, company: 2)]).Status);
        Assert.Equal(FiOpenArKpiStatus.Incomplete, FiOpenArKpiRules.Calculate(1, AsOf, 1, "USD",
            [Principal()], []).Status);
        Assert.Equal(100m, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [Principal()], [Allocation(1, FiOpenArAllocationKind.Settlement, 1m, posted: false)]).Amount);
    }

    [Fact]
    public void BI_FI_AR_005_InvalidRequestAndSqlDecimalOverflowAreNamed()
    {
        Assert.Equal(FiOpenArKpiStatus.InvalidRequest, FiOpenArKpiRules.Calculate(1, default, 1,
            "TWD", [], []).Status);
        Assert.Equal(FiOpenArKpiStatus.InvalidRequest, FiOpenArKpiRules.Calculate(1, AsOf, 0,
            "TWD", [], []).Status);
        Assert.Equal(FiOpenArKpiStatus.Overflow, FiOpenArKpiRules.Calculate(1, AsOf, 1, "TWD",
            [Principal(1, 999999999999999.9999m), Principal(2, 1m)], []).Status);
    }
}
