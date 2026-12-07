using MyERP.Modules.Sales.Domain;

namespace MyERP.ArchitectureTests;

public sealed class SalesApprovedOrderKpiRulesTests
{
    private static readonly DateOnly From = new(2024, 2, 29);
    private static readonly DateOnly Through = new(2024, 3, 1);

    private static SalesApprovedOrderKpiSource Row(long id, SalesOrderStatus status = SalesOrderStatus.Approved,
        DateTime? first = null, long company = 1, bool deleted = false) =>
        new(id, company, status, first ?? new DateTime(2024, 2, 29, 23, 59, 59), deleted);

    [Fact]
    public void FirstApprovalDateCountsOneOrderAndIgnoresLaterApproval()
    {
        var result = SalesApprovedOrderKpiRules.Count(1, From, Through,
            [Row(1), Row(2, first: new DateTime(2024, 3, 1)), Row(3, first: new DateTime(2024, 3, 2))]);
        Assert.Equal(SalesApprovedOrderKpiStatus.Ready, result.Status);
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void EmptyLeapDayAndRangeLimitsAreExact()
    {
        Assert.Equal(0, SalesApprovedOrderKpiRules.Count(1, From, From, []).Count);
        Assert.Equal(1, SalesApprovedOrderKpiRules.Count(1, From, From, [Row(1)]).Count);
        Assert.Equal(SalesApprovedOrderKpiStatus.Ready,
            SalesApprovedOrderKpiRules.Count(1, new DateOnly(2024, 1, 1), new DateOnly(2024, 12, 31), []).Status);
        Assert.Equal(SalesApprovedOrderKpiStatus.InvalidRequest,
            SalesApprovedOrderKpiRules.Count(1, Through, From, []).Status);
        Assert.Equal(SalesApprovedOrderKpiStatus.InvalidRequest,
            SalesApprovedOrderKpiRules.Count(1, new DateOnly(2024, 1, 1), new DateOnly(2025, 1, 1), []).Status);
    }

    [Fact]
    public void DuplicateEligibleIdentityFailsClosed()
    {
        Assert.Equal(SalesApprovedOrderKpiStatus.Incomplete,
            SalesApprovedOrderKpiRules.Count(1, From, Through, [Row(1), Row(1, first: new DateTime(2024, 3, 1))]).Status);
    }

    [Fact]
    public void MissingEvidenceAndForeignCompanyFailClosed()
    {
        Assert.Equal(SalesApprovedOrderKpiStatus.Incomplete,
            SalesApprovedOrderKpiRules.Count(1, From, Through,
                [Row(1) with { FirstApprovedAt = null }]).Status);
        Assert.Equal(SalesApprovedOrderKpiStatus.Incomplete,
            SalesApprovedOrderKpiRules.Count(1, From, Through, [Row(1, company: 2)]).Status);
        Assert.Equal(SalesApprovedOrderKpiStatus.Incomplete,
            SalesApprovedOrderKpiRules.Count(1, From, Through, [Row(0)]).Status);
        Assert.Equal(SalesApprovedOrderKpiStatus.Incomplete,
            SalesApprovedOrderKpiRules.Count(1, From, Through, [Row(1, (SalesOrderStatus)999)]).Status);
    }

    [Fact]
    public void NonApprovedStatesAreExcludedButHistoricalSoftDeleteKeepsEvidence()
    {
        var result = SalesApprovedOrderKpiRules.Count(1, From, Through,
            [Row(1, deleted: true), Row(2, SalesOrderStatus.Draft), Row(3, SalesOrderStatus.Pending),
             Row(4, SalesOrderStatus.Rejected), Row(5, SalesOrderStatus.Cancelled)]);
        Assert.Equal(SalesApprovedOrderKpiStatus.Ready, result.Status);
        Assert.Equal(1, result.Count);
    }

    [Fact]
    public void InvalidCaptureInputsAreNamed()
    {
        Assert.Equal(SalesApprovedOrderKpiStatus.InvalidRequest,
            SalesApprovedOrderKpiRules.Count(0, From, Through, []).Status);
        Assert.Equal(SalesApprovedOrderKpiStatus.InvalidRequest,
            SalesApprovedOrderKpiRules.Count(1, From, Through, null).Status);
    }
}
