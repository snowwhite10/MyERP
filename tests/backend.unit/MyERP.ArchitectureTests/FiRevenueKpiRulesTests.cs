using MyERP.Modules.Finance.Domain;

namespace MyERP.ArchitectureTests;

public sealed class FiRevenueKpiRulesTests
{
    private static readonly DateOnly From = new(2026, 12, 1);
    private static readonly DateOnly Through = new(2026, 12, 31);

    private static FiRevenueKpiSource Source(long id, FiRevenueKpiSourceKind kind, decimal amount,
        DateOnly? date = null, long sequence = 1, long company = 1, bool posted = true,
        string currency = "TWD", long journal = 1) =>
        new(id, company, kind, date ?? From, sequence, posted, journal, currency, amount);

    [Fact]
    public void PostedInvoiceLessCreditUsesSavedBaseNetOnly()
    {
        var result = FiRevenueKpiRules.Calculate(1, From, Through, 10, "TWD",
        [Source(1, FiRevenueKpiSourceKind.SalesInvoice, 123.4567m),
         Source(2, FiRevenueKpiSourceKind.SalesCredit, 23.4567m),
         Source(3, FiRevenueKpiSourceKind.OtherJournal, 999m),
         Source(4, FiRevenueKpiSourceKind.CashReceipt, 999m),
         Source(5, FiRevenueKpiSourceKind.SalesInvoice, 999m, posted: false),
         Source(6, FiRevenueKpiSourceKind.SalesInvoice, 999m, sequence: 11),
         Source(7, FiRevenueKpiSourceKind.SalesInvoice, 999m, date: From.AddDays(-1))]);

        Assert.Equal(FiRevenueKpiStatus.Ready, result.Status);
        Assert.Equal(100m, result.Amount);
        Assert.Equal(2, result.SourceCount);
    }

    [Fact]
    public void EmptyAndNegativeRevenueRemainDistinct()
    {
        Assert.Equal(0m, FiRevenueKpiRules.Calculate(1, From, Through, 1, "TWD", []).Amount);
        var result = FiRevenueKpiRules.Calculate(1, From, Through, 1, "TWD",
            [Source(1, FiRevenueKpiSourceKind.SalesCredit, 10m)]);
        Assert.Equal(-10m, result.Amount);
    }

    [Fact]
    public void DuplicateEligibleIdentityAndMissingEvidenceFailClosed()
    {
        var duplicate = Source(1, FiRevenueKpiSourceKind.SalesInvoice, 10m);
        Assert.Equal(FiRevenueKpiStatus.Incomplete,
            FiRevenueKpiRules.Calculate(1, From, Through, 1, "TWD", [duplicate, duplicate]).Status);
        Assert.Equal(FiRevenueKpiStatus.Incomplete,
            FiRevenueKpiRules.Calculate(1, From, Through, 1, "TWD",
                [Source(1, FiRevenueKpiSourceKind.SalesInvoice, 10m, journal: 0)]).Status);
        Assert.Equal(FiRevenueKpiStatus.Incomplete,
            FiRevenueKpiRules.Calculate(1, From, Through, 1, "TWD",
                [Source(1, FiRevenueKpiSourceKind.SalesInvoice, 10m, currency: "USD")]).Status);
        Assert.Equal(FiRevenueKpiStatus.Incomplete,
            FiRevenueKpiRules.Calculate(1, From, Through, 1, "TWD",
                [Source(1, FiRevenueKpiSourceKind.SalesInvoice, 10m, company: 2)]).Status);
    }

    [Fact]
    public void InvalidRangeAndOverflowAreNamedFailures()
    {
        Assert.Equal(FiRevenueKpiStatus.InvalidRequest,
            FiRevenueKpiRules.Calculate(1, Through, From, 1, "TWD", []).Status);
        Assert.Equal(FiRevenueKpiStatus.InvalidRequest,
            FiRevenueKpiRules.Calculate(1, From, From.AddDays(366), 1, "TWD", []).Status);
        Assert.Equal(FiRevenueKpiStatus.Overflow,
            FiRevenueKpiRules.Calculate(1, From, Through, 1, "TWD",
                [Source(1, FiRevenueKpiSourceKind.SalesInvoice, decimal.MaxValue),
                 Source(2, FiRevenueKpiSourceKind.SalesInvoice, 1m)]).Status);
    }
}
