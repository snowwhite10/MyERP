using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Reporting.Contracts;
using MyERP.Modules.Reporting.Application;
using MyERP.Shared.Infrastructure.Modules;
using MyERP.Shared.Security;

namespace MyERP.Modules.Reporting;

/// <summary>BI 組合根；報表只讀各來源模組的 Application Contracts。</summary>
public sealed class ReportingModule : IErpModule
{
    public string Code => ReportingModuleContracts.ModuleCode;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IPermissionDefinitionProvider, ReportingPermissions>();
        services.AddScoped<ReportingExportAudit>();
        services.AddScoped<ReportDocumentNumbers>();
    }
}

public sealed class ReportingPermissions : IPermissionDefinitionProvider
{
    public const string PurchaseReportView = "BI.PURCHASE_REPORT.VIEW";
    public const string PurchaseReportExport = "BI.PURCHASE_REPORT.EXPORT";
    public const string SalesReportView = "BI.SALES_REPORT.VIEW";
    public const string SalesReportExport = "BI.SALES_REPORT.EXPORT";
    public const string InventoryReportView = "BI.INVENTORY_REPORT.VIEW";
    public const string InventoryReportExport = "BI.INVENTORY_REPORT.EXPORT";
    public const string DashboardView = "BI.DASHBOARD.VIEW";
    public const string ClientStatementView = "BI.CLIENT_STATEMENT.VIEW";
    public const string ClientStatementExport = "BI.CLIENT_STATEMENT.EXPORT";
    public const string SupplierStatementView = "BI.SUPPLIER_STATEMENT.VIEW";
    public const string SupplierStatementExport = "BI.SUPPLIER_STATEMENT.EXPORT";
    public const string CashBookView = "BI.CASH_BOOK.VIEW";
    public const string CashBookExport = "BI.CASH_BOOK.EXPORT";

    public IReadOnlyList<PermissionDefinition> Permissions { get; } =
    [
        new(PurchaseReportView, ReportingModuleContracts.ModuleCode),
        new(PurchaseReportExport, ReportingModuleContracts.ModuleCode),
        new(SalesReportView, ReportingModuleContracts.ModuleCode),
        new(SalesReportExport, ReportingModuleContracts.ModuleCode),
        new(InventoryReportView, ReportingModuleContracts.ModuleCode),
        new(InventoryReportExport, ReportingModuleContracts.ModuleCode),
        new(DashboardView, ReportingModuleContracts.ModuleCode),
        new(ClientStatementView, ReportingModuleContracts.ModuleCode),
        new(ClientStatementExport, ReportingModuleContracts.ModuleCode),
        new(SupplierStatementView, ReportingModuleContracts.ModuleCode),
        new(SupplierStatementExport, ReportingModuleContracts.ModuleCode),
        new(CashBookView, ReportingModuleContracts.ModuleCode),
        new(CashBookExport, ReportingModuleContracts.ModuleCode)
    ];
}
