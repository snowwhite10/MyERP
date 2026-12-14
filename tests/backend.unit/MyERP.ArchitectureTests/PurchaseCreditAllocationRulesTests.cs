using MyERP.Modules.Finance.Application;

namespace MyERP.ArchitectureTests;

public sealed class PurchaseCreditAllocationRulesTests
{
    private static readonly DateOnly Day = new(2026, 12, 14);

    private static PurchaseCreditPayable Payable(long id, decimal open = 100m, long supplier = 9,
        long company = 2, string currency = "TWD", DateOnly? posted = null) =>
        new(id, company, supplier, currency, posted ?? Day, 200m, open);

    [Fact]
    public void ValidAllocationCanUseExactRemainderAndOrdersTargets()
    {
        var result = PurchaseCreditAllocationRules.Check(2, 9, "TWD", Day, 150m,
            [new(7, 50m), new(3, 100m)], [Payable(3), Payable(7)]);
        Assert.Empty(result.Errors);
        Assert.Equal(new long[] { 3, 7 }, result.Lines.Select(x => x.PayableId));
    }

    [Theory]
    [InlineData(0, "total")]
    [InlineData(-1, "total")]
    [InlineData(100.00001, "total")]
    public void InvalidTotalIsNamed(decimal total, string field)
    {
        var result = PurchaseCreditAllocationRules.Check(2, 9, "TWD", Day, total,
            [new(3, 100m)], [Payable(3)]);
        Assert.Contains(result.Errors, x => x.Field == field);
    }

    [Fact]
    public void InvalidLinesAndTargetsAreAllNamedWithoutPartialSuccess()
    {
        var result = PurchaseCreditAllocationRules.Check(2, 9, "TWD", Day, 10m,
            [new(3, 0m), new(3, 10m), new(4, 10m), new(5, 10m), new(6, 10m), new(7, 10m)],
            [Payable(3), Payable(4, 5m), Payable(5, supplier: 8),
                Payable(6, company: 3), Payable(7, posted: Day.AddDays(1))]);
        Assert.Contains(result.Errors, x => x.Field == "lines[0].amount");
        Assert.Contains(result.Errors, x => x.Field == "lines[1].payableId");
        Assert.Contains(result.Errors, x => x.Field == "lines[2].amount");
        Assert.Contains(result.Errors, x => x.Field == "lines[3].payableId");
        Assert.Contains(result.Errors, x => x.Field == "lines[4].payableId");
        Assert.Contains(result.Errors, x => x.Field == "lines[5].payableId");
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void MissingPayableCurrencyMismatchAndAmountMismatchAreRefused()
    {
        var result = PurchaseCreditAllocationRules.Check(2, 9, "TWD", Day, 20m,
            [new(3, 10m), new(8, 10m)], [Payable(3, currency: "USD")]);
        Assert.Contains(result.Errors, x => x.Field == "lines[0].payableId");
        Assert.Contains(result.Errors, x => x.Field == "lines[1].payableId");
        Assert.Empty(result.Lines);

        var mismatch = PurchaseCreditAllocationRules.Check(2, 9, "TWD", Day, 20m,
            [new(3, 10m)], [Payable(3)]);
        Assert.Contains(mismatch.Errors, x => x.Field == "total");
    }

    [Fact]
    public void EmptyAndMalformedHeaderAreRejected()
    {
        var empty = PurchaseCreditAllocationRules.Check(2, 9, "TWD", Day, 10m, [], []);
        Assert.Contains(empty.Errors, x => x.Field == "lines");
        var malformed = PurchaseCreditAllocationRules.Check(0, 0, "usd", Day, 10m,
            [new(0, 10m)], []);
        Assert.Contains(malformed.Errors, x => x.Field == "companyId");
        Assert.Contains(malformed.Errors, x => x.Field == "supplierId");
        Assert.Contains(malformed.Errors, x => x.Field == "currency");
        Assert.Contains(malformed.Errors, x => x.Field == "lines[0].payableId");
    }

    [Fact]
    public void MaximumLineCountAndFourDecimalPrecisionAreAccepted()
    {
        var lines = Enumerable.Range(1, 1000)
            .Select(i => new PurchaseCreditAllocation(i, 0.0001m)).ToArray();
        var payables = Enumerable.Range(1, 1000)
            .Select(i => Payable(i, 0.0001m)).ToArray();
        Assert.Empty(PurchaseCreditAllocationRules.Check(2, 9, "TWD", Day, 0.1m, lines, payables).Errors);
        Assert.Contains(PurchaseCreditAllocationRules.Check(2, 9, "TWD", Day, 0.1001m,
            [.. lines, new PurchaseCreditAllocation(1001, 0.0001m)], [.. payables, Payable(1001)]).Errors,
            x => x.Field == "lines");
    }

    [Fact]
    public void ImpossibleSavedBalanceAndOverflowAmountAreRejected()
    {
        var result = PurchaseCreditAllocationRules.Check(2, 9, "TWD", Day,
            1_000_000_000_000_000m, [new(3, 1_000_000_000_000_000m)], [Payable(3, 250m)]);
        Assert.Contains(result.Errors, x => x.Field == "total");
        Assert.Contains(result.Errors, x => x.Field == "lines[0].amount");
        var impossible = PurchaseCreditAllocationRules.Check(2, 9, "TWD", Day, 10m,
            [new(3, 10m)], [Payable(3, 300m)]);
        Assert.Contains(impossible.Errors, x => x.Field == "lines[0].payableId");
    }
}
