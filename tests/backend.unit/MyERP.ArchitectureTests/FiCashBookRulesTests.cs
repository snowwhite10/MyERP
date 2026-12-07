using MyERP.Modules.Finance.Domain;

namespace MyERP.ArchitectureTests;

public sealed class FiCashBookRulesTests
{
    private static readonly DateOnly From = new(2024, 2, 29);
    private static readonly DateOnly Through = new(2024, 3, 1);
    private static readonly DateTime Captured = new(2024, 3, 2, 1, 0, 0, DateTimeKind.Utc);
    private static readonly long[] ExpectedLineIds = [2, 3];
    private static readonly decimal[] ExpectedRunning = [120.1234m, 115m];

    private static FiCashBookMovement Row(long id, DateOnly date, decimal debit, decimal credit,
        DateTime? posted = null, long company = 1, long fund = 7, string currency = "TWD") =>
        new(id, company, fund, currency, date, posted ?? Captured, id + 100,
            id + 200, id + 300, debit, credit);

    [Fact]
    public void FI_CASH_004_006_ExactOpeningRunningAndLeapDayOrder()
    {
        var rows = new[] { Row(4, Through.AddDays(1), 99m, 0m), Row(3, Through, 0m, 5.1234m),
            Row(2, From, 20.1234m, 0m), Row(1, From.AddDays(-1), 100m, 0m) };
        var result = FiCashBookRules.Calculate(1, 7, "TWD", From, Through, true, rows);
        Assert.Equal(FiCashBookStatus.Ready, result.Status);
        Assert.Equal(100m, result.Opening);
        Assert.Equal(20.1234m, result.Debits);
        Assert.Equal(5.1234m, result.Credits);
        Assert.Equal(115m, result.Closing);
        Assert.Equal(ExpectedLineIds, result.Lines.Select(x => x.Movement.JournalLineId));
        Assert.Equal(ExpectedRunning, result.Lines.Select(x => x.RunningBalance));
    }

    [Fact]
    public void FI_CASH_005_007_EmptyUnknownOpeningAndInvalidRange()
    {
        var empty = FiCashBookRules.Calculate(1, 7, "TWD", From, Through, true, []);
        Assert.Equal(FiCashBookStatus.Ready, empty.Status);
        Assert.Equal(0m, empty.Opening);
        Assert.Equal(0m, empty.Closing);
        Assert.Empty(empty.Lines);
        Assert.Equal(FiCashBookStatus.Incomplete,
            FiCashBookRules.Calculate(1, 7, "TWD", From, Through, false, []).Status);
        Assert.Equal(FiCashBookStatus.InvalidRequest,
            FiCashBookRules.Calculate(1, 7, "TWD", Through, From, true, []).Status);
        Assert.Equal(FiCashBookStatus.InvalidRequest,
            FiCashBookRules.Calculate(1, 7, "TWD", From, From.AddDays(366), true, []).Status);
    }

    [Fact]
    public void FI_CASH_007_008_RejectsForeignDuplicateBadEvidenceAndOverflow()
    {
        var row = Row(1, From, 1m, 0m);
        Assert.Equal(FiCashBookStatus.Incomplete,
            FiCashBookRules.Calculate(1, 7, "TWD", From, Through, true, [row, row]).Status);
        Assert.Equal(FiCashBookStatus.Incomplete,
            FiCashBookRules.Calculate(1, 7, "TWD", From, Through, true, [Row(1, From, 1m, 0m, company: 2)]).Status);
        Assert.Equal(FiCashBookStatus.Incomplete,
            FiCashBookRules.Calculate(1, 7, "TWD", From, Through, true, [Row(1, From, 1m, 1m)]).Status);
        Assert.Equal(FiCashBookStatus.Incomplete,
            FiCashBookRules.Calculate(1, 7, "TWD", From, Through, true, [Row(1, From, 1.00001m, 0m)]).Status);
        Assert.Equal(FiCashBookStatus.Overflow,
            FiCashBookRules.Calculate(1, 7, "TWD", From, Through, true,
                [Row(1, From, 999999999999999.9999m, 0m), Row(2, From, 1m, 0m)]).Status);
    }

    [Fact]
    public void FI_CASH_009_010_SavedPagesRecalculateAndRejectTamperOrFilterChange()
    {
        var capture = FiCashBookManifestCodec.Create(1, 7, "TWD", From, Through, true,
            [Row(1, From.AddDays(-1), 100m, 0m), Row(2, From, 20m, 0m), Row(3, Through, 0m, 5m)],
            Captured);
        var first = FiCashBookManifestCodec.ReadPage(capture, 1, 7, "TWD", From, Through, 1, 1,
            Captured.AddMinutes(1));
        var second = FiCashBookManifestCodec.ReadPage(capture, 1, 7, "TWD", From, Through, 2, 1,
            Captured.AddMinutes(1));
        Assert.Equal(FiCashBookStatus.Ready, first.Status);
        Assert.Equal(100m, first.Opening);
        Assert.Equal(115m, second.Closing);
        Assert.Equal(120m, first.Lines[0].RunningBalance);
        Assert.Equal(115m, second.Lines[0].RunningBalance);
        Assert.Equal(FiCashBookStatus.InvalidRequest,
            FiCashBookManifestCodec.ReadPage(capture, 1, 8, "TWD", From, Through, 1, 1, Captured).Status);
        Assert.Equal(FiCashBookStatus.Expired,
            FiCashBookManifestCodec.ReadPage(capture, 1, 7, "TWD", From, Through, 1, 1, Captured.AddMinutes(11)).Status);
        capture.RowsJson = "[]";
        Assert.Equal(FiCashBookStatus.Incomplete,
            FiCashBookManifestCodec.ReadPage(capture, 1, 7, "TWD", From, Through, 1, 1, Captured).Status);
    }

    [Fact]
    public void FI_CASH_006_009_SameDateSortTupleAndOutOfRangePageAreStable()
    {
        var earlier = Row(2, From, 2m, 0m, Captured.AddMinutes(-1));
        var later = Row(1, From, 1m, 0m, Captured);
        var capture = FiCashBookManifestCodec.Create(1, 7, "TWD", From, Through, true,
            [later, earlier], Captured);
        var first = FiCashBookManifestCodec.ReadPage(capture, 1, 7, "TWD", From, Through,
            1, 1, Captured);
        var last = FiCashBookManifestCodec.ReadPage(capture, 1, 7, "TWD", From, Through,
            int.MaxValue, 1, Captured);
        Assert.Equal(2, first.Lines[0].Movement.JournalLineId);
        Assert.Equal(2m, first.Lines[0].RunningBalance);
        Assert.Equal(FiCashBookStatus.Ready, last.Status);
        Assert.Empty(last.Lines);
        Assert.Equal(2, last.TotalCount);
        Assert.Equal(3m, last.Closing);
    }

    [Fact]
    public void FI_CASH_007_010_CaptureAndReadRejectIncompleteEvidence()
    {
        Assert.Throws<InvalidOperationException>(() => FiCashBookManifestCodec.Create(
            1, 7, "TWD", From, Through, true, [], DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc)));
        Assert.Throws<InvalidOperationException>(() => FiCashBookManifestCodec.Create(
            1, 7, "TWD", From, Through, false, [], Captured));
        Assert.Throws<InvalidOperationException>(() => FiCashBookManifestCodec.Create(
            1, 7, "TWD", From, Through, true,
            [Row(1, Through.AddDays(1), 1m, 0m)], Captured));
        var capture = FiCashBookManifestCodec.Create(1, 7, "TWD", From, Through, true,
            [Row(1, From, 1m, 0m)], Captured);
        capture.RowsJson = "[null]";
        capture.RowsSha256 = FiCashBookManifestCodec.Hash(capture.RowsJson);
        Assert.Equal(FiCashBookStatus.Incomplete,
            FiCashBookManifestCodec.ReadPage(capture, 1, 7, "TWD", From, Through, 1, 1, Captured).Status);
        Assert.Equal(FiCashBookStatus.InvalidRequest,
            FiCashBookManifestCodec.ReadPage(capture, 1, 7, "TWD", From, Through, 0, 1, Captured).Status);
    }
}
