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

    public static TheoryData<string> MalformedDigests => new()
    {
        "g" + new string('a', 63),
        new string('a', 63) + "g",
        new string('A', 64),
        new string('a', 63) + " ",
        new string('a', 63) + "\uFF11",
        new string('a', 63),
        new string('a', 65),
        ""
    };

    [Theory]
    [MemberData(nameof(MalformedDigests))]
    public void FI_STMT_006_CreateRejectsScopeDigestThatIsNotLowercaseSha256Hex(string digest)
    {
        var error = Assert.Throws<InvalidOperationException>(() => FiStatementManifestCodec.Create(
            1, 7, "TWD", From, Through, [Row(1, From, 1m)], 11, CapturedAt, digest));
        Assert.Equal("Invalid statement capture metadata.", error.Message);
    }

    [Fact]
    public void FI_STMT_006_CreateRejectsMissingCaptureInputsWithNamedFailure_NullScopeDigest()
    {
        var error = Assert.Throws<InvalidOperationException>(() => FiStatementManifestCodec.Create(
            1, 7, "TWD", From, Through, [Row(1, From, 1m)], 11, CapturedAt, null!));
        Assert.Equal("Invalid statement capture metadata.", error.Message);
    }

    [Fact]
    public void FI_STMT_006_CreateRejectsMissingCaptureInputsWithNamedFailure_NullMovements()
    {
        var error = Assert.Throws<InvalidOperationException>(() => FiStatementManifestCodec.Create(
            1, 7, "TWD", From, Through, null!, 11, CapturedAt, ActorDigest));
        Assert.Equal("Invalid statement capture metadata.", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FI_STMT_006_CreateRejectsMissingCaptureInputsWithNamedFailure_NullMovementRow(int nullIndex)
    {
        var rows = new List<FiStatementMovement> { Row(1, From, 1m) };
        rows.Insert(nullIndex, null!);
        var error = Assert.Throws<InvalidOperationException>(() => FiStatementManifestCodec.Create(
            1, 7, "TWD", From, Through, rows, 11, CapturedAt, ActorDigest));
        Assert.Equal("Invalid statement capture metadata.", error.Message);
    }

    [Fact]
    public void FI_STMT_004_006_CreateAcceptsEmptyMovementSetAsZeroStatement()
    {
        var record = FiStatementManifestCodec.Create(1, 7, "TWD", From, Through,
            [], 11, CapturedAt, ActorDigest);
        var result = FiStatementManifestCodec.Read(record);
        Assert.Equal(0, record.LineCount);
        Assert.Equal(FiStatementStatus.Ready, result.Status);
        Assert.Equal(0m, result.Opening);
        Assert.Equal(0m, result.Closing);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void FI_STMT_006_CreateAcceptsEveryLowercaseHexDigit()
    {
        var digest = string.Concat(Enumerable.Repeat("0123456789abcdef", 4));
        var record = FiStatementManifestCodec.Create(1, 7, "TWD", From, Through,
            [Row(1, From, 1m)], 11, CapturedAt, digest);
        Assert.Equal(digest, record.ActorScopeDigest);
    }

    // The expiry can overflow in UTC (zero or negative offset) or only in local time (positive offset).
    public static TheoryData<DateTimeOffset> OverflowingCaptureTimes => new()
    {
        DateTimeOffset.MaxValue,
        DateTimeOffset.MaxValue.AddMinutes(-10).AddTicks(1),
        new DateTimeOffset(DateTime.MaxValue, TimeSpan.FromHours(8)),
        new DateTimeOffset(DateTime.MaxValue.AddMinutes(-10).AddTicks(1), TimeSpan.FromHours(8)),
        DateTimeOffset.MaxValue.ToOffset(TimeSpan.FromHours(-8))
    };

    [Theory]
    [MemberData(nameof(OverflowingCaptureTimes))]
    public void FI_STMT_006_CreateRejectsCaptureTimeWhoseExpiryOverflows(DateTimeOffset capturedAt)
    {
        var error = Assert.Throws<InvalidOperationException>(() => FiStatementManifestCodec.Create(
            1, 7, "TWD", From, Through, [Row(1, From, 1m)], 11, capturedAt, ActorDigest));
        Assert.Equal("Invalid statement capture metadata.", error.Message);
    }

    public static TheoryData<DateTimeOffset, DateTimeOffset> LatestCaptureTimes => new()
    {
        { DateTimeOffset.MaxValue.AddMinutes(-10), DateTimeOffset.MaxValue },
        { new DateTimeOffset(DateTime.MaxValue.AddMinutes(-10), TimeSpan.FromHours(8)),
            new DateTimeOffset(DateTime.MaxValue, TimeSpan.FromHours(8)) }
    };

    [Theory]
    [MemberData(nameof(LatestCaptureTimes))]
    public void FI_STMT_006_CreateAcceptsLatestCaptureTimeWithRepresentableExpiry(
        DateTimeOffset capturedAt, DateTimeOffset expiresAt)
    {
        var record = FiStatementManifestCodec.Create(1, 7, "TWD", From, Through,
            [Row(1, From, 1m)], 11, capturedAt, ActorDigest);
        Assert.Equal(expiresAt, record.ExpiresAt);
        Assert.Equal(expiresAt.Offset, record.ExpiresAt.Offset);
    }

    private static FiStatementManifestRecord SavedRecord() => FiStatementManifestCodec.Create(
        1, 7, "TWD", From, Through, [Row(1, From, 1m)], 11, CapturedAt, ActorDigest);

    // The hash matches in every case, so only the row check can refuse the saved set.
    [Theory]
    [InlineData("[null]", 1)]
    [InlineData("[null]", 0)]
    [InlineData("[null,ROW]", 1)]
    [InlineData("[ROW,null]", 1)]
    [InlineData("[ROW,null]", 2)]
    [InlineData("[{}]", 1)]
    [InlineData("null", 0)]
    public void FI_STMT_009_ValidHashWithNullMovementFailsAsIncomplete(string json, int lineCount)
    {
        var record = SavedRecord();
        record.RowsJson = json.Replace("ROW", record.RowsJson[1..^1], StringComparison.Ordinal);
        record.RowsSha256 = FiStatementManifestCodec.Hash(record.RowsJson);
        record.LineCount = lineCount;

        var result = FiStatementManifestCodec.Read(record);
        Assert.Equal(FiStatementStatus.Incomplete, result.Status);
        Assert.Null(result.Opening);
        Assert.Null(result.Charges);
        Assert.Null(result.Credits);
        Assert.Null(result.Allocations);
        Assert.Null(result.Closing);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void FI_STMT_009_SavedScopeMatchesOnlyTheSameDigest()
    {
        var record = SavedRecord();
        Assert.True(FiStatementManifestCodec.MatchesScope(record, new string('a', 64)));
        Assert.False(FiStatementManifestCodec.MatchesScope(record, new string('a', 63) + "b"));
        Assert.False(FiStatementManifestCodec.MatchesScope(record, new string('a', 63)));
    }

    [Fact]
    public void FI_STMT_009_MissingScopeDigestNeverMatches()
    {
        var record = SavedRecord();
        Assert.False(FiStatementManifestCodec.MatchesScope(record, null));
        record.ActorScopeDigest = null!;
        Assert.False(FiStatementManifestCodec.MatchesScope(record, ActorDigest));
        Assert.False(FiStatementManifestCodec.MatchesScope(record, null));
    }

    [Theory]
    [MemberData(nameof(MalformedDigests))]
    public void FI_STMT_009_MalformedSavedScopeDigestNeverMatchesEvenItself(string digest)
    {
        var record = SavedRecord();
        record.ActorScopeDigest = digest;
        Assert.False(FiStatementManifestCodec.MatchesScope(record, digest));
        Assert.False(FiStatementManifestCodec.MatchesScope(record, ActorDigest));
    }
}
