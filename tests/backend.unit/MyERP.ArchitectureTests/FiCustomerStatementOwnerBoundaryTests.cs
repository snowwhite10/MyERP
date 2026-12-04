using Moq;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Errors;
using MyERP.Shared.Security;

namespace MyERP.ArchitectureTests;

public sealed class FiCustomerStatementOwnerBoundaryTests
{
    private static readonly DateOnly Day = new(2024, 2, 29);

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
    [InlineData(1, 42, 1, 0, "pageSize")]
    [InlineData(1, 42, 1, 201, "pageSize")]
    public async Task FI_STMT_006_ReadReportsExactInvalidFieldBeforeCustomerLookup(
        long manifestId, long customerId, int page, int pageSize, string field)
    {
        var owner = NewOwner();
        var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
            owner.ReadAsync(manifestId, customerId, Day, Day, page, pageSize,
                TestContext.Current.CancellationToken));
        Assert.Contains(field, error.Errors.Keys);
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
