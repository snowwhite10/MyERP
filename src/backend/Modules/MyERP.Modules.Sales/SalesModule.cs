using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Sales.Contracts;
using MyERP.Modules.Sales.Application;
using MyERP.Modules.Sales.Infrastructure;
using MyERP.Shared.Approvals;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Infrastructure.Modules;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Sales;

/// <summary>SD 組合根；單據模型及端點由後續工作單元加入。</summary>
public sealed class SalesModule : IErpModule
{
    public string Code => SalesModuleContracts.ModuleCode;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IPermissionDefinitionProvider, SalesPermissions>();
        services.AddSingleton<IModuleDbModel, SalesDeliveryDbModel>();
        services.AddSingleton<IModuleDbModel, SalesOrderDbModel>();
        services.AddSingleton<IModuleDbModel, SalesQuotationDbModel>();
        services.AddSingleton<IModuleDbModel, SalesPriceRuleDbModel>();
        services.AddSingleton<IModuleDbModel, SalesInvoiceDbModel>();
        services.AddSingleton<IModuleDbModel, SalesReturnDbModel>();
        services.AddSingleton<IModuleDbModel, SalesReportManifestDbModel>();
        services.AddSingleton<IModuleDbModel, SalesApprovedOrderManifestDbModel>();
        // WU-SD-007a1 (ADR-176): SD answers FI's invoice-source port over its own sal_invoice rows.
        services.AddScoped<MyERP.Modules.Finance.Contracts.IFinanceSalesInvoiceSource, SalesInvoiceSource>();
        // WU-SD-008a4 (ADR-189): SD answers FI's return-source port with the billed portions of sal_return.
        services.AddScoped<MyERP.Modules.Finance.Contracts.IFinanceSalesReturnSource, SalesReturnSource>();
        // WU-FI-SETTLE-BANNER (ADR-279): invoice numbers for FI settlement lines (display only).
        services.AddScoped<MyERP.Modules.Finance.Contracts.IFinanceSalesInvoiceNumberSource, SalesInvoiceNumberSource>();
        services.AddScoped<MyERP.Modules.Reporting.Contracts.IReportDocumentNumberSource, SalesReportDocumentNumberSource>();
        // MD asks these before deleting a customer, a tax code or a tax rate, or changing a used rate period (ADR-309).
        services.AddScoped<MyERP.Modules.MasterData.Contracts.ICustomerUsage, SalesCustomerUsage>();
        services.AddScoped<MyERP.Modules.MasterData.Contracts.ITaxCodeUsage, SalesTaxCodeUsage>();
        services.AddScoped<SalesPriceRuleService>();
        services.AddScoped<SalesPriceQuoteService>();
        services.AddScoped<SalesPriceRuleLabels>();
        services.AddScoped<SalesPricingOptionsService>();
        services.AddScoped<SalesDocumentOptionsService>();
        services.AddScoped<SalesDocumentPricingService>();
        services.AddScoped<SalesCompanyAccess>();
        services.AddScoped<SalesActionAccess>();
        services.AddScoped<SalesMovementReportService>();
        services.AddScoped<SalesTrackingManifestStore>();
        services.AddScoped<SalesMovementManifestStore>();
        services.AddScoped<ISalesReportSource, SalesOrderTrackingReportService>();
        services.AddScoped<ISalesApprovedOrderSource, SalesApprovedOrderSource>();
        services.AddScoped<SalesDeliverySelectionStore>();
        services.AddScoped<SalesDeliveryDraftLines>();
        services.AddScoped<SalesDeliveryCreateService>();
        services.AddScoped<SalesDeliveryDraftCommandService>();
        services.AddScoped<SalesDeliveryQueryService>();
        services.AddScoped<SalesDeliveryPosting>();
        services.AddScoped<SalesDeliverySubmissionService>();
        services.AddScoped<SalesDeliveryTrackingOptionsService>();
        services.AddScoped<SalesDeliveryFormOptionsService>();
        services.AddScoped<SalesInvoiceIssuing>();
        services.AddScoped<SalesInvoiceIssueService>();
        services.AddScoped<SalesInvoiceQueryService>();
        services.AddScoped<SalesInvoiceSourceQueryService>();
        services.AddScoped<SalesReturnDraftBuilder>();
        services.AddScoped<SalesReturnCreateService>();
        services.AddScoped<SalesReturnDraftCommandService>();
        services.AddScoped<SalesReturnQueryService>();
        services.AddScoped<SalesReturnSourceQueryService>();
        services.AddScoped<SalesReturnPosting>();
        services.AddScoped<SalesReturnSubmissionService>();
        // Deferred posting collaborators: INV, FI and MD services must not be built with the SYS workflow (ADR-191).
        services.AddScoped<IApprovalResultHandler>(sp => new SalesReturnApprovalResultHandler(
            sp.GetRequiredService<MyErpDbContext>(), sp.GetRequiredService<SalesReturnPosting>,
            sp.GetRequiredService<SalesReturnDraftBuilder>,
            sp.GetRequiredService<MyERP.Modules.Finance.Contracts.ICustomerCreditService>));
        // Deferred posting step: INV posting resolves MD services, which must not be built with the SYS workflow.
        services.AddScoped<IApprovalResultHandler>(sp => new SalesDeliveryApprovalResultHandler(
            sp.GetRequiredService<MyErpDbContext>(), sp.GetRequiredService<SalesDeliveryPosting>));
        services.AddScoped<SalesOrderDraftStore>();
        services.AddScoped<SalesQuotationDraftStore>();
        services.AddScoped<SalesQuotationSnapshotBuilder>();
        services.AddScoped<SalesQuotationCreateService>();
        services.AddScoped<SalesQuotationQueryService>();
        services.AddScoped<SalesQuotationDraftCommandService>();
        services.AddScoped<SalesQuotationSubmissionService>();
        services.AddScoped<SalesQuotationVoidService>();
        services.AddScoped<IApprovalResultHandler, SalesQuotationApprovalResultHandler>();
        services.AddScoped<SalesOrderSnapshotBuilder>();
        services.AddScoped<SalesOrderCreateService>();
        services.AddScoped<SalesOrderConversionService>();
        services.AddScoped<SalesOrderDraftCommandService>();
        services.AddScoped<SalesOrderQueryService>();
        services.AddScoped<SalesOrderCreditCheck>();
        services.AddScoped<SalesCreditCheckService>();
        services.AddScoped<SalesOrderSubmissionService>();
        services.AddScoped<SalesOrderCancellationService>();
        // Demo number rules for SAL.QUOTATION / SAL.ORDER / SAL.DELIVERY, written by the SYS seeder (ADR-135, ADR-166).
        services.AddSingleton<MyERP.Shared.Infrastructure.Seeding.ISeedNumberRuleProvider,
            Infrastructure.Seeding.SalesNumberRuleSeeds>();
        // Deferred credit gate: constructor injection would cycle through MD CustomerService → SYS workflow.
        services.AddScoped<IApprovalResultHandler>(sp => new SalesOrderApprovalResultHandler(
            sp.GetRequiredService<MyErpDbContext>(), sp.GetRequiredService<SalesOrderCreditCheck>,
            sp.GetRequiredService<SalesActionAccess>(),
            sp.GetRequiredService<IClock>()));
    }
}

public sealed class SalesPermissions : IPermissionDefinitionProvider
{
    public IReadOnlyList<PermissionDefinition> Permissions { get; } =
    [
        .. Build("QUOTATION", "VIEW", "CREATE", "EDIT", "DELETE", "SUBMIT", "VOID"),
        .. Build("ORDER", "VIEW", "CREATE", "EDIT", "DELETE", "SUBMIT", "CANCEL", "EXPORT"),
        .. Build("DELIVERY", "VIEW", "CREATE", "EDIT", "DELETE", "SUBMIT"),
        .. Build("PRICING", "VIEW", "CREATE", "EDIT", "DEACTIVATE", "OVERRIDE"),
        .. Build("INVOICE", "VIEW", "ISSUE"),
        .. Build("CREDIT", "VIEW", "OVERRIDE"),
        .. Build("RETURN", "VIEW", "CREATE", "EDIT", "DELETE", "SUBMIT"),
        .. Build("REPORT", "VIEW")
    ];

    private static IEnumerable<PermissionDefinition> Build(string resource, params string[] actions) =>
        actions.Select(action => new PermissionDefinition($"SAL.{resource}.{action}", SalesModuleContracts.ModuleCode));
}
