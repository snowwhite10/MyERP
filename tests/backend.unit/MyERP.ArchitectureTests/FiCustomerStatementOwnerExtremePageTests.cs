using Moq;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.ArchitectureTests;

/// <summary>Pages past the end of a saved statement. The DbContext is null, so any save would fail the test.</summary>
public sealed class FiCustomerStatementOwnerExtremePageTests
{
    private const long ManifestId = 5;
    private const long CustomerId = 42;
    private static readonly DateOnly From = new(2024, 2, 29);
    private static readonly DateOnly Through = new(2024, 3, 1);
    private static readonly DateTimeOffset Now = new(2024, 3, 2, 1, 0, 0, TimeSpan.FromHours(8));
    private static readonly long[] BothLines = [2, 3];
    private static readonly long[] FirstLine = [2];
    private static readonly long[] LastLine = [3];
    private static readonly decimal[] BothBalances = [125.1234m, 115.1234m];

    private readonly FiStatementManifestRecord record = NewRecord();

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 1)]
    [InlineData(2, 200)]
    [InlineData(int.MaxValue, 1)]
    [InlineData(int.MaxValue, 50)]
    [InlineData(int.MaxValue, 200)]
    // First page whose offset is above the 32-bit limit.
    [InlineData(10737420, 200)]
    // Offsets of exactly 2^32, which 32-bit arithmetic would turn into the first page.
    [InlineData(33554433, 128)]
    [InlineData(67108865, 64)]
    public async Task FI_STMT_019_SavedManifestExtremePositivePageIsEmptyWithoutChangingTotals(int page, int pageSize)
    {
        var before = Snapshot(record);
        var owner = NewOwner();

        var result = await Read(owner, page, pageSize);

        Assert.Empty(result.Lines);
        Assert.Equal((page, pageSize), (result.Page, result.PageSize));
        AssertHeader(result);
        Assert.Equal(before, Snapshot(record));

        var saved = FiStatementManifestCodec.Read(record);
        Assert.Equal(FiStatementStatus.Ready, saved.Status);
        Assert.Equal(BothLines, saved.Lines.Select(x => x.Movement.LineId));
        Assert.Equal(BothBalances, saved.Lines.Select(x => x.RunningBalance));

        var first = await Read(owner, 1, 200);
        Assert.Equal(BothLines, first.Lines.Select(x => x.Movement.LineId));
        AssertHeader(first);
    }

    [Fact]
    public async Task FI_STMT_019_FirstAndLastValidPagesKeepLinesBalancesAndTotals()
    {
        var owner = NewOwner();

        var first = await Read(owner, 1, 1);
        var last = await Read(owner, 2, 1);

        Assert.Equal(FirstLine, first.Lines.Select(x => x.Movement.LineId));
        Assert.Equal(LastLine, last.Lines.Select(x => x.Movement.LineId));
        Assert.Equal(BothBalances, first.Lines.Concat(last.Lines).Select(x => x.RunningBalance));
        AssertHeader(first);
        AssertHeader(last);
    }

    [Fact]
    public async Task FI_STMT_019_ContractReadKeepsTotalsOnAnExtremePage()
    {
        IFinanceCustomerStatementSource source = NewOwner();

        var result = await source.ReadAsync(ManifestId, CustomerId, From, Through, int.MaxValue, 200,
            TestContext.Current.CancellationToken);

        Assert.Empty(result.Lines);
        Assert.Equal((ManifestId, 2, int.MaxValue, 200),
            (result.ManifestId, result.TotalLines, result.Page, result.PageSize));
        Assert.Equal((100m, 25.1234m, 10m, 0m, 115.1234m),
            (result.Opening, result.Charges, result.Credits, result.Allocations, result.Closing));
    }

    private static void AssertHeader(FiStatementPage page)
    {
        Assert.Equal((ManifestId, From, Through, "TWD"),
            (page.ManifestId, page.From, page.Through, page.BaseCurrency));
        Assert.Equal((Now, Now.AddMinutes(10)), (page.CapturedAt, page.ExpiresAt));
        Assert.Equal((100m, 25.1234m, 10m, 0m, 115.1234m),
            (page.Opening, page.Charges, page.Credits, page.Allocations, page.Closing));
        Assert.Equal(2, page.TotalLines);
    }

    private static Task<FiStatementPage> Read(FiCustomerStatementOwner owner, int page, int pageSize) =>
        owner.ReadAsync(ManifestId, CustomerId, From, Through, page, pageSize,
            TestContext.Current.CancellationToken);

    private static string Snapshot(FiStatementManifestRecord record) =>
        System.Text.Json.JsonSerializer.Serialize(record);

    private static UserCompanyAuthorization Actor() => new(7, 1, null, null, false,
        new Dictionary<string, DataScope> { [FiCustomerStatementOwner.ViewPermission] = DataScope.Company });

    private static FiStatementManifestRecord NewRecord()
    {
        var saved = FiStatementManifestCodec.Create(1, CustomerId, "TWD", From, Through,
            [Row(1, From.AddDays(-1), 100m), Row(2, From, 25.1234m),
             Row(3, Through, 10m, FiStatementMovementKind.Credit)],
            7, Now, FiStatementOwnerSupport.ActorDigest(Actor(), FiCustomerStatementOwner.ViewPermission,
                "MyERP.FI.CustomerStatementActor.v1"));
        saved.Id = ManifestId;
        return saved;
    }

    private static FiStatementMovement Row(long id, DateOnly date, decimal amount,
        FiStatementMovementKind kind = FiStatementMovementKind.Charge) =>
        new(id, 1, CustomerId, "TWD", date, new DateTime(2024, 3, 1, 10, 0, 0), id,
            kind, amount, true, "FI", id, id + 100);

    private FiCustomerStatementOwner NewOwner()
    {
        var company = new Mock<ICurrentCompany>();
        company.SetupGet(x => x.CompanyId).Returns(1);
        var authorization = new Mock<ICurrentAuthorization>();
        authorization.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Actor());
        var customers = new Mock<ICustomerLabels>();
        customers.Setup(x => x.GetLabelsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<long, CustomerLabel>
                { [CustomerId] = new(CustomerId, "C42", "Customer 42", true, false) });
        var clock = new Mock<IClock>();
        clock.SetupGet(x => x.Now).Returns(Now);
        return new FiCustomerStatementOwner(null!, company.Object, authorization.Object, customers.Object,
            new Mock<ICurrencyLookup>(MockBehavior.Strict).Object, clock.Object, new Reader(record));
    }

    private sealed class Reader(FiStatementManifestRecord record) : IFiStatementManifestReader
    {
        public Task<FiStatementManifestRecord?> FindAsync(long manifestId, long companyId,
            FiStatementPartnerKind partnerKind, long partnerId, CancellationToken cancellationToken) =>
            Task.FromResult<FiStatementManifestRecord?>(
                (manifestId, companyId, partnerKind, partnerId)
                    == (record.Id, record.CompanyId, record.PartnerKind, record.PartnerId) ? record : null);
    }
}
