using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Reporting.Contracts;
using MyERP.Shared.Infrastructure.Modules;
using MyERP.Shared.Security;

namespace MyERP.Modules.Reporting;

/// <summary>BI 組合根；報表只讀各來源模組的 Application Contracts。</summary>
public sealed class ReportingModule : IErpModule
{
    public string Code => ReportingModuleContracts.ModuleCode;

    public void AddServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddSingleton<IPermissionDefinitionProvider, ReportingPermissions>();
}

public sealed class ReportingPermissions : IPermissionDefinitionProvider
{
    public const string PurchaseReportView = "BI.PURCHASE_REPORT.VIEW";
    public const string SalesReportView = "BI.SALES_REPORT.VIEW";
    public const string DashboardView = "BI.DASHBOARD.VIEW";

    public IReadOnlyList<PermissionDefinition> Permissions { get; } =
    [
        new(PurchaseReportView, ReportingModuleContracts.ModuleCode),
        new(SalesReportView, ReportingModuleContracts.ModuleCode),
        new(DashboardView, ReportingModuleContracts.ModuleCode)
    ];
}
