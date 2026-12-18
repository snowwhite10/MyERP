using MyERP.Modules.Purchasing.Application;
using MyERP.Modules.Purchasing;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Shared.Security;

namespace MyERP.ArchitectureTests;

public sealed class PurchaseReportActorDigestTests
{
    private static UserCompanyAuthorization Actor(DataScope scope, long[] roles) =>
        new(7, 11, 19, 23, false,
            new Dictionary<string, DataScope> { [PurchasingPermissions.ReportView] = scope }, roles);

    [Fact]
    public void DigestIsCanonicalAndChangesWithActorRoleOrScope()
    {
        var baseline = PurchaseReportActorDigest.Compute(Actor(DataScope.Branch, [3, 2]));
        Assert.Equal(baseline, PurchaseReportActorDigest.Compute(Actor(DataScope.Branch, [2, 3])));
        Assert.NotEqual(baseline, PurchaseReportActorDigest.Compute(Actor(DataScope.Branch, [2, 4])));
        Assert.NotEqual(baseline, PurchaseReportActorDigest.Compute(Actor(DataScope.Self, [2, 3])));
        Assert.NotEqual(baseline, PurchaseReportActorDigest.Compute(
            new UserCompanyAuthorization(8, 11, 19, 23, false,
                new Dictionary<string, DataScope> { [PurchasingPermissions.ReportView] = DataScope.Branch }, [2, 3])));
        Assert.Equal(64, baseline.Length);
    }
}
