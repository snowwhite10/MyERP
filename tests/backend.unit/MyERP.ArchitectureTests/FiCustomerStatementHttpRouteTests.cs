using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Api;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.ArchitectureTests;

public sealed class FiCustomerStatementHttpRouteTests
{
    [Theory]
    [InlineData(typeof(CustomerStatementSourcesController), "api/v1/ar/customer-statement-sources", "AR.STATEMENT.VIEW")]
    [InlineData(typeof(SupplierStatementSourcesController), "api/v1/ap/supplier-statement-sources", "AP.STATEMENT.VIEW")]
    public void FI_STMT_017_SourceRouteRequiresCurrentFiGrantAndDocumentsErrors(Type type, string route, string permission)
    {
        Assert.Equal(route,
            Assert.Single(type.GetCustomAttributes(typeof(RouteAttribute), false)
                .Cast<RouteAttribute>()).Template);
        var actions = type.GetMethods().Where(x => x.DeclaringType == type).ToArray();
        Assert.Equal(2, actions.Length);
        foreach (var action in actions)
        {
            Assert.Contains(action.GetCustomAttributes(typeof(RequirePermissionAttribute), false)
                .Cast<RequirePermissionAttribute>(), x => x.Code == permission);
            var statuses = action.GetCustomAttributes(typeof(ProducesResponseTypeAttribute), false)
                .Cast<ProducesResponseTypeAttribute>().Select(x => x.StatusCode).ToHashSet();
            Assert.Contains(200, statuses);
            Assert.Contains(400, statuses);
            Assert.Contains(403, statuses);
            Assert.Contains(404, statuses);
            Assert.Contains(409, statuses);
            Assert.Contains(422, statuses);
            Assert.Contains(500, statuses);
        }
    }
}
