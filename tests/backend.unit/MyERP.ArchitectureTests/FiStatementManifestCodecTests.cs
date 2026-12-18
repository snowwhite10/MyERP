using MyERP.Modules.Finance.Domain;

namespace MyERP.ArchitectureTests;

public sealed class FiStatementManifestCodecTests
{
    private static readonly DateOnly From = new(2024, 2, 29);
    private static readonly DateOnly Through = new(2024, 3, 1);
    private static readonly decimal[] ExpectedBalances = [120m, 115m];
    private static readonly string ActorDigest = new('a', 64);
    private static readonly DateTimeOffset CapturedAt = new(2024, 3, 2, 1, 0, 0, TimeSpan.FromHours(8));

    private static FiStatementMovement Row(long id, DateOnly date, decimal amount,
        FiStatementMovementKind kind = FiStatementMovementKind.Charge) =>
        new(id, 1, 7, "TWD", date, new DateTime(2024, 3, 1, 10, 0, 0), id,
            kind, amount, true, "FI", id, id + 100);

    [Fact]
    public void FI_STMT_001_018_ManifestRetainsOpeningAndEveryOrderedPeriodLine()
    {
        var record = FiStatementManifestCodec.Create(1, 7, "TWD", From, Through,
            [Row(3, Through, 5m, FiStatementMovementKind.Allocation),
             Row(1, From.AddDays(-1), 100m), Row(2, From, 20m)],
            11, CapturedAt, ActorDigest);

        var result = FiStatementManifestCodec.Read(record);
        Assert.Equal(FiStatementStatus.Ready, result.Status);
        Assert.Equal(100m, result.Opening);
        Assert.Equal(115m, result.Closing);
        Assert.Equal(new long[] { 2, 3 }, result.Lines.Select(x => x.Movement.LineId));
        Assert.Equal(ExpectedBalances, result.Lines.Select(x => x.RunningBalance));
        Assert.Equal(2, record.LineCount);
    }

    [Fact]
    public void FI_STMT_009_019_TamperedOrTruncatedManifestFailsClosed()
    {
        var record = FiStatementManifestCodec.Create(1, 7, "TWD", From, Through,
            [Row(1, From, 20m)], 11, CapturedAt, ActorDigest);

        record.RowsJson = "[]";
        Assert.Equal(FiStatementStatus.Incomplete, FiStatementManifestCodec.Read(record).Status);
        record.RowsSha256 = FiStatementManifestCodec.Hash(record.RowsJson);
        Assert.Equal(FiStatementStatus.Incomplete, FiStatementManifestCodec.Read(record).Status);
    }

    [Fact]
    public void FI_STMT_006_ManifestRefusesIncompleteEvidenceBeforePersistence()
    {
        Assert.Throws<InvalidOperationException>(() => FiStatementManifestCodec.Create(
            1, 7, "TWD", From, Through, [Row(1, From, 1m), Row(1, From, 1m)],
            11, CapturedAt, ActorDigest));
        Assert.Throws<InvalidOperationException>(() => FiStatementManifestCodec.Create(
            1, 7, "TWD", From, Through, [Row(2, Through.AddDays(1), 1m)],
            11, CapturedAt, ActorDigest));
    }
}
