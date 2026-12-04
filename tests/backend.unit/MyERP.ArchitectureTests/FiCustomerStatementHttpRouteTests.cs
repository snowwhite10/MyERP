using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Api;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.ArchitectureTests;

public sealed class FiCustomerStatementHttpRouteTests
{
    [Fact]
    public void FI_STMT_017_SourceRouteRequiresCurrentFiGrantAndDocumentsErrors()
    {
        var type = typeof(CustomerStatementSourcesController);
        Assert.Equal("api/v1/ar/customer-statement-sources",
            Assert.Single(type.GetCustomAttributes(typeof(RouteAttribute), false)
                .Cast<RouteAttribute>()).Template);
        foreach (var action in type.GetMethods().Where(x => x.DeclaringType == type))
        {
            Assert.Contains(action.GetCustomAttributes(typeof(RequirePermissionAttribute), false)
                .Cast<RequirePermissionAttribute>(), x => x.Code == "AR.STATEMENT.VIEW");
            var statuses = action.GetCustomAttributes(typeof(ProducesResponseTypeAttribute), false)
                .Cast<ProducesResponseTypeAttribute>().Select(x => x.StatusCode).ToHashSet();
            Assert.Contains(200, statuses);
            Assert.Contains(400, statuses);
            Assert.Contains(403, statuses);
            Assert.Contains(409, statuses);
            Assert.Contains(422, statuses);
            Assert.Contains(500, statuses);
        }
    }
}
