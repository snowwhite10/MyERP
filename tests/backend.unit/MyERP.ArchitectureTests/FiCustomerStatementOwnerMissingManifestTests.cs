using Moq;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.ArchitectureTests;

/// <summary>Offline owner reads. The DbContext is null, so any save or new capture would fail the test.</summary>
public sealed class FiCustomerStatementOwnerMissingManifestTests
{
    private const long CustomerId = 42;
    private static readonly DateOnly Day = new(2024, 2, 29);
    private static readonly DateTime Now = new(2024, 3, 2, 1, 0, 0);
    private static readonly string[] FullOrder = ["grant", "customer", "manifest"];
    private static readonly string[] CustomerRefusalOrder = ["grant", "customer"];
    private static readonly string[] GrantRefusalOrder = ["grant"];

    private readonly List<string> calls = [];
    private readonly Mock<ICurrencyLookup> currencies = new(MockBehavior.Strict);

    [Theory]
    [InlineData(1)]
    [InlineData(987654321)]
    [InlineData(long.MaxValue)]
    public async Task FI_STMT_009_MissingSavedManifestReturnsConflictAfterGrantAndCustomerWithoutSaving(long manifestId)
    {
        var reader = new Reader(calls, () => null);
        var error = await Assert.ThrowsAsync<ConflictException>(() => Read(NewOwner(reader), manifestId));

        Assert.Equal(ErpErrorKind.Conflict, error.Kind);
        Assert.Equal("FI.STATEMENT.MANIFEST_INVALID", error.ErrorCode);
        Assert.Equal(FullOrder, calls);
        Assert.Equal((manifestId, 1L, FiStatementPartnerKind.Customer, CustomerId), reader.Key);
        currencies.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task FI_STMT_009_SavedManifestIsReturnedThroughTheSameReader()
    {
        var actor = Actor(true);
        var digest = FiStatementOwnerSupport.ActorDigest(actor, FiCustomerStatementOwner.ViewPermission,
            "MyERP.FI.CustomerStatementActor.v1");
        var record = FiStatementManifestCodec.Create(1, CustomerId, "TWD", Day, Day, [], actor.UserId,
            new DateTimeOffset(Now, TimeSpan.FromHours(8)), digest);

        var page = await Read(NewOwner(new Reader(calls, () => record)), 5);

        Assert.Equal(0m, page.Closing);
        Assert.Equal(FullOrder, calls);
    }

    [Fact]
    public async Task FI_STMT_009_InvisibleCustomerIsRefusedBeforeManifestLookup()
    {
        var error = await Assert.ThrowsAsync<NotFoundException>(() =>
            Read(NewOwner(new Reader(calls, () => null), visible: false), 5));
        Assert.Equal("FI.STATEMENT.CUSTOMER_NOT_FOUND", error.ErrorCode);
        Assert.Equal(CustomerRefusalOrder, calls);
    }

    [Fact]
    public async Task FI_STMT_009_MissingGrantIsRefusedBeforeCustomerAndManifestLookup()
    {
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            Read(NewOwner(new Reader(calls, () => null), granted: false), 5));
        Assert.Equal(GrantRefusalOrder, calls);
    }

    [Fact]
    public async Task FI_STMT_009_ManifestStoreFailureIsNotReportedAsMissing()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Read(NewOwner(new Reader(calls, () => throw new InvalidOperationException("store unavailable"))), 5));
        Assert.Equal("store unavailable", error.Message);
    }

    [Fact]
    public void FI_STMT_009_DependencyInjectionSeesOnlyTheProductionConstructor()
    {
        var constructor = Assert.Single(typeof(FiCustomerStatementOwner).GetConstructors());
        Assert.DoesNotContain(constructor.GetParameters(),
            x => x.ParameterType == typeof(IFiStatementManifestReader));
    }

    private static Task<FiStatementPage> Read(FiCustomerStatementOwner owner, long manifestId) =>
        owner.ReadAsync(manifestId, CustomerId, Day, Day, 1, 50, TestContext.Current.CancellationToken);

    private static UserCompanyAuthorization Actor(bool granted) => new(7, 1, null, null, false,
        granted
            ? new Dictionary<string, DataScope> { [FiCustomerStatementOwner.ViewPermission] = DataScope.Company }
            : new Dictionary<string, DataScope>());

    private FiCustomerStatementOwner NewOwner(IFiStatementManifestReader reader,
        bool visible = true, bool granted = true)
    {
        var company = new Mock<ICurrentCompany>();
        company.SetupGet(x => x.CompanyId).Returns(1);
        var authorization = new Mock<ICurrentAuthorization>();
        authorization.Setup(x => x.GetAsync(It.IsAny<CancellationToken>()))
            .Callback(() => calls.Add("grant")).ReturnsAsync(Actor(granted));
        var customers = new Mock<ICustomerLabels>();
        customers.Setup(x => x.GetLabelsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .Callback(() => calls.Add("customer"))
            .ReturnsAsync(visible
                ? new Dictionary<long, CustomerLabel>
                    { [CustomerId] = new(CustomerId, "C42", "Customer 42", true, false) }
                : new Dictionary<long, CustomerLabel>());
        var clock = new Mock<IClock>();
        clock.SetupGet(x => x.Now).Returns(new DateTimeOffset(Now, TimeSpan.FromHours(8)));
        return new FiCustomerStatementOwner(null!, company.Object, authorization.Object,
            customers.Object, currencies.Object, clock.Object, reader);
    }

    private sealed class Reader(List<string> calls, Func<FiStatementManifestRecord?> find) : IFiStatementManifestReader
    {
        public (long, long, FiStatementPartnerKind, long) Key { get; private set; }

        public Task<FiStatementManifestRecord?> FindAsync(long manifestId, long companyId,
            FiStatementPartnerKind partnerKind, long partnerId, CancellationToken cancellationToken)
        {
            calls.Add("manifest");
            Key = (manifestId, companyId, partnerKind, partnerId);
            return Task.FromResult(find());
        }
    }
}
