using Moq;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Reporting.Api;

namespace MyERP.ArchitectureTests;

public sealed class DashboardFinanceTests
{
    [Fact]
    public async Task RevenueCapturesAndReadsOnlyFiSavedSet()
    {
        var from = new DateOnly(2026, 12, 1);
        var through = new DateOnly(2026, 12, 3);
        var saved = new FinanceRevenueSnapshot(17, from, through, "TWD",
            new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.FromHours(8)),
            new DateTimeOffset(2026, 12, 3, 9, 10, 0, TimeSpan.FromHours(8)), 12.34m, 2);
        var source = new Mock<IFinanceRevenueSource>();
        source.Setup(x => x.CaptureAsync(from, through, It.IsAny<CancellationToken>())).ReturnsAsync(saved);
        source.Setup(x => x.ReadAsync(17, from, through, It.IsAny<CancellationToken>())).ReturnsAsync(saved);
        var controller = new DashboardFinanceController(source.Object, Mock.Of<IFinanceOpenArSource>());

        var captured = await controller.Revenue(from, through, null, TestContext.Current.CancellationToken);
        var reread = await controller.Revenue(from, through, 17, TestContext.Current.CancellationToken);

        Assert.Equal("12.34", captured.Amount);
        Assert.Equal(17, reread.ManifestId);
        source.VerifyAll();
    }

    [Fact]
    public async Task OpenArUsesAsOfAndSavedOwnerManifest()
    {
        var asOf = new DateOnly(2026, 12, 3);
        var saved = new FinanceOpenArSnapshot(19, asOf, "TWD",
            new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.FromHours(8)),
            new DateTimeOffset(2026, 12, 3, 9, 10, 0, TimeSpan.FromHours(8)), -5m, 1, 2);
        var source = new Mock<IFinanceOpenArSource>();
        source.Setup(x => x.CaptureAsync(asOf, It.IsAny<CancellationToken>())).ReturnsAsync(saved);
        source.Setup(x => x.ReadAsync(19, asOf, It.IsAny<CancellationToken>())).ReturnsAsync(saved);
        var controller = new DashboardFinanceController(Mock.Of<IFinanceRevenueSource>(), source.Object);

        var captured = await controller.OpenAr(asOf, null, TestContext.Current.CancellationToken);
        var reread = await controller.OpenAr(asOf, 19, TestContext.Current.CancellationToken);

        Assert.Equal("-5", captured.Amount);
        Assert.Equal(3, captured.SourceCount);
        Assert.Equal(19, reread.ManifestId);
        source.VerifyAll();
    }
}
