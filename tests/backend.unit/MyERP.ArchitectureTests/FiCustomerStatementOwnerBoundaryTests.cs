using Moq;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.ArchitectureTests;

public sealed class FiCustomerStatementOwnerBoundaryTests
{
    private static readonly DateOnly Day = new(2024, 2, 29);
    private static readonly string[] CustomerThenManifest = ["customer", "manifest"];

    [Theory]
    [InlineData(0, 2024, 2, 29, 2024, 2, 29, "customerId")]
    [InlineData(42, 1, 1, 1, 2024, 2, 29, "from")]
    [InlineData(42, 2024, 2, 29, 1, 1, 1, "through")]
    [InlineData(42, 2024, 3, 1, 2024, 2, 29, "through")]
    [InlineData(42, 2024, 2, 29, 2025, 3, 1, "through")]
    public async Task FI_STMT_006_CaptureReportsExactInvalidFieldBeforeCustomerLookup(
        long customerId, int fromYear, int fromMonth, int fromDay,
        int throughYear, int throughMonth, int throughDay, string field)
    {
        var owner = NewOwner();
        var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
            owner.CaptureAsync(customerId, new DateOnly(fromYear, fromMonth, fromDay),
                new DateOnly(throughYear, throughMonth, throughDay), TestContext.Current.CancellationToken));
        Assert.Contains(field, error.Errors.Keys);
    }

    [Theory]
    [InlineData(0, 42, 1, 50, "manifestId")]
    [InlineData(1, 0, 1, 50, "customerId")]
    [InlineData(1, 42, 0, 50, "page")]
    [InlineData(1, 42, int.MinValue, 50, "page")]
    [InlineData(1, 42, 1, 0, "pageSize")]
    [InlineData(1, 42, 1, int.MinValue, "pageSize")]
    [InlineData(1, 42, 1, 201, "pageSize")]
    [InlineData(1, 42, 1, int.MaxValue, "pageSize")]
    public async Task FI_STMT_006_ReadReportsExactInvalidFieldBeforeCustomerLookup(
        long manifestId, long customerId, int page, int pageSize, string field)
    {
        var owner = NewOwner();
        var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
            owner.ReadAsync(manifestId, customerId, Day, Day, page, pageSize,
                TestContext.Current.CancellationToken));
        Assert.Contains(field, error.Errors.Keys);
    }

    [Theory]
    [InlineData(1, 1, 1, 2024, 2, 29, "from")]
    [InlineData(2024, 2, 29, 1, 1, 1, "through")]
    [InlineData(2024, 3, 1, 2024, 2, 29, "through")]
    [InlineData(2024, 2, 29, 2025, 3, 1, "through")]
    public async Task FI_STMT_006_ReadRejectsInvalidDateBeforeCustomerAndManifestLookup(
        int fromYear, int fromMonth, int fromDay,
        int throughYear, int throughMonth, int throughDay, string field)
    {
        var owner = NewOwner();
        var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
            owner.ReadAsync(1, 42, new DateOnly(fromYear, fromMonth, fromDay),
                new DateOnly(throughYear, throughMonth, throughDay), 1, 50,
                TestContext.Current.CancellationToken));
        Assert.Contains(field, error.Errors.Keys);
    }

    [Theory]
    [InlineData(0, true, true, false, 0, 0, 0, "customerId")]
    [InlineData(42, true, true, false, 0, 0, 0, "from")]
    [InlineData(42, false, false, true, 0, 0, 0, "through")]
    [InlineData(42, false, false, false, 0, 0, 0, "manifestId")]
    [InlineData(42, false, false, false, 1, 0, 0, "page")]
    public async Task FI_STMT_006_ReadRejectsFirstInvalidFieldInDocumentedOrder(
        long customerId, bool fromMissing, bool throughMissing, bool reversed,
        long manifestId, int page, int pageSize, string field)
    {
        var from = fromMissing ? default : reversed ? Day.AddDays(1) : Day;
        var through = throughMissing ? default : Day;
        var owner = NewOwner();

        var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
            owner.ReadAsync(manifestId, customerId, from, through, page, pageSize,
                TestContext.Current.CancellationToken));
        Assert.Equal([field], error.Errors.Keys);
    }

    [Fact]
    public async Task FI_STMT_012_BiOnlyGrantCannotCaptureCustomerAccountingSource()
    {
        var company = new Mock<ICurrentCompany>();
        company.SetupGet(x => x.CompanyId).Returns(1);
        var authorization = new Mock<ICurrentAuthorization>();
        authorization.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(7, 1, null, null, false,
                new Dictionary<string, DataScope> { ["BI.DASHBOARD.VIEW"] = DataScope.Company }));
        var owner = new FiCustomerStatementOwner(null!, company.Object, authorization.Object,
            null!, null!, null!);
        await Assert.ThrowsAsync<ForbiddenException>(() => owner.CaptureAsync(42, Day, Day,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FI_STMT_017_InvalidQueryIsValidationButRevokedGrantTakesPrecedence()
    {
        var company = new Mock<ICurrentCompany>();
        company.SetupGet(x => x.CompanyId).Returns(1);
        var authorization = new Mock<ICurrentAuthorization>();
        var calls = 0;
        authorization.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() =>
        {
            calls++;
            var grants = calls == 1
                ? new Dictionary<string, DataScope> { [FiCustomerStatementOwner.ViewPermission] = DataScope.Company }
                : new Dictionary<string, DataScope>();
            return new UserCompanyAuthorization(7, 1, null, null, false, grants);
        });
        var owner = new FiCustomerStatementOwner(null!, company.Object, authorization.Object,
            null!, null!, null!);

        var invalid = await Assert.ThrowsAsync<RequestValidationException>(() =>
            owner.ReadAsync(0, 42, Day, Day, 1, 50, TestContext.Current.CancellationToken));
        Assert.Equal(ErpErrorKind.Validation, invalid.Kind);
        Assert.Contains("manifestId", invalid.Errors.Keys);

        var denied = await Assert.ThrowsAsync<ForbiddenException>(() =>
            owner.ReadAsync(0, 42, Day, Day, 1, 50, TestContext.Current.CancellationToken));
        Assert.Equal(ErpErrorKind.Forbidden, denied.Kind);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task FI_STMT_017_UnexpectedAuthorizationFailureIsNotDisguisedAsBusinessError()
    {
        var company = new Mock<ICurrentCompany>();
        company.SetupGet(x => x.CompanyId).Returns(1);
        var authorization = new Mock<ICurrentAuthorization>();
        authorization.Setup(x => x.GetAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("authorization store unavailable"));
        var owner = new FiCustomerStatementOwner(null!, company.Object, authorization.Object,
            null!, null!, null!);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            owner.CaptureAsync(42, Day, Day, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("no-company")]
    [InlineData("zero-company")]
    [InlineData("negative-company")]
    [InlineData("other-company")]
    [InlineData("other-company-full-access")]
    [InlineData("no-authorization")]
    [InlineData("zero-actor")]
    [InlineData("negative-actor")]
    [InlineData("zero-actor-full-access")]
    [InlineData("no-grant")]
    [InlineData("other-grants-only")]
    [InlineData("branch-scope")]
    [InlineData("branch-scope-without-branch")]
    [InlineData("department-scope")]
    [InlineData("department-scope-without-department")]
    [InlineData("self-scope")]
    [InlineData("undefined-scope")]
    public async Task FI_STMT_012_017_SavedReadRefusesUnauthorizedActorBeforeFieldsCustomerAndManifest(string refusal)
    {
        var (companyId, actor) = RefusedActor(refusal);
        var (owner, lookups) = NewSavedReadOwner(companyId, () => actor);

        // Every field is invalid, so a field check that ran first would raise a validation error.
        var invalid = await Assert.ThrowsAsync<ForbiddenException>(() =>
            owner.ReadAsync(0, 0, default, default, 0, 0, TestContext.Current.CancellationToken));
        var valid = await Assert.ThrowsAsync<ForbiddenException>(() =>
            owner.ReadAsync(1, 42, Day, Day, 1, 50, TestContext.Current.CancellationToken));

        Assert.All([invalid, valid], error =>
        {
            Assert.Equal(ErpErrorKind.Forbidden, error.Kind);
            Assert.Equal("COMMON.PERMISSION.DENIED", error.ErrorCode);
        });
        Assert.Empty(lookups);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FI_STMT_012_SavedReadWithCompanyWideGrantReachesCustomerAndManifest(bool fullAccess)
    {
        var actor = fullAccess ? Actor(fullAccess: true) : Actor(scope: DataScope.Company);
        var (owner, lookups) = NewSavedReadOwner(1, () => actor);

        await Assert.ThrowsAsync<ConflictException>(() =>
            owner.ReadAsync(1, 42, Day, Day, 1, 50, TestContext.Current.CancellationToken));

        Assert.Equal(CustomerThenManifest, lookups);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FI_STMT_017_SavedReadAuthorizationFailureIsNotDisguisedAsBusinessError(bool validQuery)
    {
        foreach (var failure in new Exception[]
        {
            new InvalidOperationException("authorization store unavailable"),
            new TimeoutException("authorization store timed out"),
        })
        {
            var (owner, lookups) = NewSavedReadOwner(1, () => throw failure);

            var error = await Assert.ThrowsAnyAsync<Exception>(() => validQuery
                ? owner.ReadAsync(1, 42, Day, Day, 1, 50, TestContext.Current.CancellationToken)
                : owner.ReadAsync(0, 0, default, default, 0, 0, TestContext.Current.CancellationToken));

            Assert.Same(failure, error);
            Assert.Empty(lookups);
        }
    }

    private static (long? CompanyId, UserCompanyAuthorization? Actor) RefusedActor(string refusal) => refusal switch
    {
        "no-company" => (null, Actor(scope: DataScope.Company)),
        "zero-company" => (0, Actor(companyId: 0, scope: DataScope.Company)),
        "negative-company" => (-1, Actor(companyId: -1, scope: DataScope.Company)),
        "other-company" => (1, Actor(companyId: 2, scope: DataScope.Company)),
        "other-company-full-access" => (1, Actor(companyId: 2, fullAccess: true)),
        "no-authorization" => (1, null),
        "zero-actor" => (1, Actor(userId: 0, scope: DataScope.Company)),
        "negative-actor" => (1, Actor(userId: -7, scope: DataScope.Company)),
        "zero-actor-full-access" => (1, Actor(userId: 0, fullAccess: true)),
        "no-grant" => (1, Actor()),
        "other-grants-only" => (1, new UserCompanyAuthorization(7, 1, 3, 4, false,
            new Dictionary<string, DataScope>
            {
                ["AP.STATEMENT.VIEW"] = DataScope.Company,
                ["BI.DASHBOARD.VIEW"] = DataScope.Company,
            })),
        "branch-scope" => (1, Actor(scope: DataScope.Branch)),
        "branch-scope-without-branch" => (1, Actor(scope: DataScope.Branch, branchId: null)),
        "department-scope" => (1, Actor(scope: DataScope.Department)),
        "department-scope-without-department" => (1, Actor(scope: DataScope.Department, departmentId: null)),
        "self-scope" => (1, Actor(scope: DataScope.Self)),
        "undefined-scope" => (1, Actor(scope: (DataScope)99)),
        _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "Unknown refusal case."),
    };

    private static UserCompanyAuthorization Actor(long userId = 7, long companyId = 1, long? branchId = 3,
        long? departmentId = 4, bool fullAccess = false, DataScope? scope = null) =>
        new(userId, companyId, branchId, departmentId, fullAccess, scope is { } granted
            ? new Dictionary<string, DataScope> { [FiCustomerStatementOwner.ViewPermission] = granted }
            : new Dictionary<string, DataScope>());

    /// <summary>Records customer and manifest lookups; the customer is visible and no manifest is saved.</summary>
    private static (FiCustomerStatementOwner Owner, List<string> Lookups) NewSavedReadOwner(
        long? companyId, Func<UserCompanyAuthorization?> authorize)
    {
        var lookups = new List<string>();
        var company = new Mock<ICurrentCompany>();
        company.SetupGet(x => x.CompanyId).Returns(companyId);
        var authorization = new Mock<ICurrentAuthorization>();
        authorization.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(authorize);
        var customers = new Mock<ICustomerLabels>();
        customers.Setup(x => x.GetLabelsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .Callback(() => lookups.Add("customer"))
            .ReturnsAsync(new Dictionary<long, CustomerLabel> { [42] = new(42, "C42", "Customer 42", true, false) });
        var clock = new Mock<IClock>();
        clock.SetupGet(x => x.Now).Returns(new DateTimeOffset(2024, 3, 2, 1, 0, 0, TimeSpan.FromHours(8)));
        return (new FiCustomerStatementOwner(null!, company.Object, authorization.Object,
            customers.Object, null!, clock.Object, new EmptyManifestReader(lookups)), lookups);
    }

    private sealed class EmptyManifestReader(List<string> lookups) : IFiStatementManifestReader
    {
        public Task<FiStatementManifestRecord?> FindAsync(long manifestId, long companyId,
            FiStatementPartnerKind partnerKind, long partnerId, CancellationToken cancellationToken)
        {
            lookups.Add("manifest");
            return Task.FromResult<FiStatementManifestRecord?>(null);
        }
    }

    private static FiCustomerStatementOwner NewOwner()
    {
        var company = new Mock<ICurrentCompany>();
        company.SetupGet(x => x.CompanyId).Returns(1);
        var authorization = new Mock<ICurrentAuthorization>();
        authorization.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(7, 1, null, null, false,
                new Dictionary<string, DataScope> { [FiCustomerStatementOwner.ViewPermission] = DataScope.Company }));
        return new FiCustomerStatementOwner(null!, company.Object, authorization.Object,
            null!, null!, null!);
    }
}
