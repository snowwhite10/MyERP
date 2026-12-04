using MyERP.Modules.Finance.Domain;

namespace MyERP.ArchitectureTests;

public sealed class FiStatementRulesTests
{
    private static readonly DateOnly From = new(2024, 2, 29);
    private static readonly DateOnly Through = new(2024, 3, 1);
    private static readonly decimal[] ExpectedRunningBalances = [125.1234m, 115.1234m, 110m];
    private static readonly long[] ExpectedYearEndLineIds = [2, 3];
    private static readonly decimal[] ExpectedYearEndBalances = [125m, 120m];

    private static FiStatementMovement Row(long id, DateOnly date, decimal amount,
        FiStatementMovementKind kind = FiStatementMovementKind.Charge,
        long company = 1, long partner = 7, long sequence = 1,
        bool posted = true) => new(id, company, partner, "TWD", date,
            new DateTime(2024, 3, 1, 10, 0, 0, DateTimeKind.Unspecified), sequence,
            kind, amount, posted, "FI", id, id + 100);

    [Fact]
    public void FI_STMT_001_OpeningPeriodAndRunningBalancesUseSavedMovements()
    {
        var result = FiStatementRules.Calculate(1, 7, "TWD", From, Through,
            [Row(1, From.AddDays(-1), 100m), Row(2, From, 25.1234m),
             Row(3, Through, 10m, FiStatementMovementKind.Credit),
             Row(4, Through, 5.1234m, FiStatementMovementKind.Allocation)]);

        Assert.Equal(FiStatementStatus.Ready, result.Status);
        Assert.Equal(100m, result.Opening);
        Assert.Equal(25.1234m, result.Charges);
        Assert.Equal(10m, result.Credits);
        Assert.Equal(5.1234m, result.Allocations);
        Assert.Equal(110m, result.Closing);
        Assert.Equal(ExpectedRunningBalances, result.Lines.Select(x => x.RunningBalance));
    }

    [Fact]
    public void FI_STMT_004_EmptyPeriodRetainsOpeningAndZeroIsExplicit()
    {
        var result = FiStatementRules.Calculate(1, 7, "TWD", From, Through,
            [Row(1, From.AddDays(-1), 12m)]);
        Assert.Equal(FiStatementStatus.Ready, result.Status);
        Assert.Equal(12m, result.Opening);
        Assert.Equal(12m, result.Closing);
        Assert.Empty(result.Lines);
        Assert.Equal(0m, FiStatementRules.Calculate(1, 7, "TWD", From, Through, []).Closing);
    }

    [Fact]
    public void FI_STMT_005_SameDateOrderUsesPostingTimeTypeSourceAndLineId()
    {
        var rows = new[] { Row(3, From, 3m), Row(2, From, 2m), Row(1, From, 1m) };
        var result = FiStatementRules.Calculate(1, 7, "TWD", From, Through, rows);
        Assert.Equal(new long[] { 1, 2, 3 }, result.Lines.Select(x => x.Movement.LineId));
    }

    [Fact]
    public void FI_STMT_005_YearEndIncludesDecemberOpeningAndJanuaryThroughButExcludesNextDay()
    {
        var from = new DateOnly(2025, 1, 1);
        var through = new DateOnly(2025, 1, 31);
        var result = FiStatementRules.Calculate(1, 7, "TWD", from, through,
            [Row(4, new DateOnly(2025, 2, 1), 99m),
             Row(3, through, 5m, FiStatementMovementKind.Allocation),
             Row(2, from, 25m),
             Row(1, new DateOnly(2024, 12, 31), 100m)]);

        Assert.Equal(FiStatementStatus.Ready, result.Status);
        Assert.Equal(100m, result.Opening);
        Assert.Equal(25m, result.Charges);
        Assert.Equal(5m, result.Allocations);
        Assert.Equal(120m, result.Closing);
        Assert.Equal(ExpectedYearEndLineIds, result.Lines.Select(x => x.Movement.LineId));
        Assert.Equal(ExpectedYearEndBalances, result.Lines.Select(x => x.RunningBalance));
    }

    [Fact]
    public void FI_STMT_006_RejectsInvalidRangePrecisionAndOverflow()
    {
        Assert.Equal(FiStatementStatus.Ready,
            FiStatementRules.Calculate(1, 7, "TWD", From, From.AddDays(365), []).Status);
        Assert.Equal(FiStatementStatus.InvalidRequest,
            FiStatementRules.Calculate(1, 7, "TWD", Through, From, []).Status);
        Assert.Equal(FiStatementStatus.InvalidRequest,
            FiStatementRules.Calculate(1, 7, "TWD", From, From.AddDays(366), []).Status);
        Assert.Equal(FiStatementStatus.InvalidRequest,
            FiStatementRules.Calculate(1, 7, "twd", From, Through, []).Status);
        Assert.Equal(FiStatementStatus.Incomplete,
            FiStatementRules.Calculate(1, 7, "TWD", From, Through, [Row(1, From, 1.00001m)]).Status);
        Assert.Equal(FiStatementStatus.Overflow,
            FiStatementRules.Calculate(1, 7, "TWD", From, Through,
                [Row(1, From, 999999999999999.9999m), Row(2, From, 1m)]).Status);
    }

    [Fact]
    public void FI_STMT_007_DuplicateOrForeignEvidenceFailsWholeRead()
    {
        var row = Row(1, From, 1m);
        Assert.Equal(FiStatementStatus.Incomplete,
            FiStatementRules.Calculate(1, 7, "TWD", From, Through, [row, row]).Status);
        Assert.Equal(FiStatementStatus.Incomplete,
            FiStatementRules.Calculate(1, 7, "TWD", From, Through, [Row(1, From, 1m, company: 2)]).Status);
        Assert.Equal(FiStatementStatus.Incomplete,
            FiStatementRules.Calculate(1, 7, "TWD", From, Through, [Row(1, From, 1m, partner: 8)]).Status);
        Assert.Equal(FiStatementStatus.Incomplete,
            FiStatementRules.Calculate(1, 7, "TWD", From, Through, [Row(1, From, 1m, posted: false)]).Status);
    }
}
