using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Finance;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.System.Application.Seeding;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Modules;
using MyERP.Shared.Security;

namespace MyERP.ArchitectureTests;

public sealed class FinanceModuleTests
{
    private static readonly string[] CreditPermissions =
        ["AR.CREDIT.VIEW", "AR.CREDIT.CREATE", "AR.CREDIT.EDIT", "AR.CREDIT.DEACTIVATE"];
    private static readonly string[] CollectionPermissions = ["AR.COLLECTION.VIEW", "AR.COLLECTION.CREATE",
        "AR.COLLECTION.EDIT", "AR.COLLECTION.DELETE", "AR.COLLECTION.SUBMIT"];
    private static readonly string[] SettlementPermissions = ["AR.SETTLEMENT.VIEW", "AR.SETTLEMENT.CREATE",
        "AR.SETTLEMENT.EDIT", "AR.SETTLEMENT.DELETE", "AR.SETTLEMENT.SUBMIT"];
    private static readonly string[] OtherPaymentPermissions = ["AP.OTHER_PAYMENT.VIEW", "AP.OTHER_PAYMENT.CREATE",
        "AP.OTHER_PAYMENT.EDIT", "AP.OTHER_PAYMENT.DELETE", "AP.OTHER_PAYMENT.SUBMIT"];
    private static readonly string[] OtherCollectionPermissions = ["AR.OTHER_COLLECTION.VIEW",
        "AR.OTHER_COLLECTION.CREATE", "AR.OTHER_COLLECTION.EDIT", "AR.OTHER_COLLECTION.DELETE",
        "AR.OTHER_COLLECTION.SUBMIT"];
    private static readonly string[] PurchasePaymentPermissions = ["AP.PAYMENT.VIEW", "AP.PAYMENT.CREATE",
        "AP.PAYMENT.EDIT", "AP.PAYMENT.DELETE", "AP.PAYMENT.SUBMIT", "AP.SETTLEMENT.VIEW", "AP.SETTLEMENT.CREATE", "AP.SETTLEMENT.EDIT",
        "AP.SETTLEMENT.DELETE", "AP.SETTLEMENT.SUBMIT"];
    private static readonly string[] PurchaseCreditPermissions = ["AP.CREDIT.VIEW", "AP.CREDIT.CREATE",
        "AP.CREDIT.EDIT", "AP.CREDIT.DELETE", "AP.CREDIT.SUBMIT"];
    private static readonly string[] FixedAssetDraftPermissions = ["FA.ASSET.VIEW", "FA.ASSET.CREATE", "FA.ASSET.EDIT", "FA.ASSET.SUBMIT"];
    private static readonly string[] FixedAssetMapPermissions = ["FA.ACCOUNT_MAP.VIEW", "FA.ACCOUNT_MAP.EDIT"];
    // Fund-account opening (WU-FI-010a3b1b1/1c, ADR-283): VIEW/CREATE/EDIT/SUBMIT; MANAGER/VIEWER only VIEW.
    // Cash book read (WU-FI-010a3b2a, ADR-284): CM.CASH_BOOK.VIEW; MANAGER/VIEWER also receive it.
    private static readonly string[] CashOpeningPermissions = ["CM.CASH_OPENING.VIEW", "CM.CASH_OPENING.CREATE", "CM.CASH_BOOK.VIEW",
        "CM.CASH_OPENING.EDIT", "CM.CASH_OPENING.SUBMIT"];
    private static readonly string[] GlReadPermissions = ["GL.PERIOD.VIEW", "GL.JOURNAL.VIEW", "GL.SALES_MAP.VIEW",
        "GL.PURCHASE_MAP.VIEW", "GL.COLLECTION_MAP.VIEW", "GL.OTHER_PAYMENT_MAP.VIEW", "GL.PAYMENT_MAP.VIEW",
        "GL.OTHER_COLLECTION_MAP.VIEW"];
    private static readonly string[] SalesReadPermissions = ["AR.SALES_SOURCE.VIEW", "AP.PURCHASE_SOURCE.VIEW",
        "AR.REVENUE.VIEW", "AR.OPEN_REPORT.VIEW", "AR.STATEMENT.VIEW", "AP.STATEMENT.VIEW"];
    // FI report HTTP (WU-BI-001b, ADR-275): VIEW and EXPORT are separate grants.
    private static readonly string[] ReportViewPermissions = ["AR.DETAIL.VIEW", "AP.DETAIL.VIEW", "GL.OTHER_REPORT.VIEW"];
    private static readonly string[] ReportPermissions = [.. ReportViewPermissions, "AR.DETAIL.EXPORT", "AP.DETAIL.EXPORT",
        "GL.OTHER_REPORT.EXPORT"];
    private static readonly string[] GlWritePermissions = ["GL.PERIOD.CREATE", "GL.PERIOD.EDIT",
        "GL.PERIOD.CLOSE", "GL.PERIOD.REOPEN", "GL.PERIOD.DELETE", "GL.SALES_MAP.EDIT", "GL.PURCHASE_MAP.EDIT",
        "GL.COLLECTION_MAP.EDIT", "GL.OTHER_PAYMENT_MAP.EDIT", "GL.PAYMENT_MAP.EDIT",
        "GL.OTHER_COLLECTION_MAP.EDIT"];

    [Theory]
    [InlineData(typeof(MyERP.Modules.MasterData.Contracts.ICustomerUsage), typeof(MyERP.Modules.Finance.Application.FinanceCustomerUsage))]
    [InlineData(typeof(MyERP.Modules.MasterData.Contracts.ISupplierUsage), typeof(MyERP.Modules.Finance.Application.FinanceSupplierUsage))]
    public void ModuleReportsDocumentReferencesToMasterData(Type contract, Type implementation)
    {
        // MD-USAGE-012 (ADR-309): MD asks every registered usage before deleting a partner, tax code or tax rate.
        var services = new ServiceCollection();
        new FinanceModule().AddServices(services, new ConfigurationBuilder().Build());
        services.Should().ContainSingle(x => x.ServiceType == contract)
            .Which.Should().Match<ServiceDescriptor>(x => x.ImplementationType == implementation
                && x.Lifetime == ServiceLifetime.Scoped);
    }

    [Fact]
    public void ModuleOwnsCreditContractAndArTables()
    {
        var module = new FinanceModule();
        module.Code.Should().Be(FinanceModuleContracts.ModuleCode);
        ErpModuleCatalog.All.Should().Contain(x => x.Code == module.Code);

        var services = new ServiceCollection();
        module.AddServices(services, new ConfigurationBuilder().Build());
        services.Should().ContainSingle(x => x.ServiceType == typeof(ICustomerCreditService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Where(x => x.ServiceType == typeof(IModuleDbModel))
            .Select(x => x.ImplementationType)
            .Should().BeEquivalentTo([typeof(CustomerCreditDbModel), typeof(GlPeriodDbModel), typeof(GlJournalDbModel),
                typeof(FiCashBookDbModel), typeof(FiCashOpeningDbModel), typeof(FixedAssetDbModel), typeof(FixedAssetAccountMapDbModel),
                typeof(SalesSourceDbModel), typeof(FiRevenueManifestDbModel), typeof(FiOpenArManifestDbModel),
                typeof(FiStatementManifestDbModel), typeof(FiReportManifestDbModel), typeof(SalesInvoiceAccountMapDbModel), typeof(PurchaseSourceDbModel),
                typeof(PurchasePaymentDbModel),
                typeof(PurchaseInvoiceAccountMapDbModel), typeof(CollectionDbModel), typeof(SalesCollectionAccountMapDbModel),
                typeof(PurchasePaymentAccountMapDbModel),
                typeof(CollectionReceiptDocumentDbModel), typeof(CollectionSettlementDocumentDbModel),
                typeof(PurchasePaymentDocumentDbModel), typeof(PurchasePaymentSettlementDocumentDbModel),
                typeof(PurchaseCreditDocumentDbModel), typeof(PurchaseCreditSourceDbModel),
                typeof(OtherCollectionDocumentDbModel), typeof(OtherCollectionPostingDbModel),
                typeof(OtherPaymentDocumentDbModel), typeof(OtherPaymentPostingDbModel)]);
        services.Should().ContainSingle(x => x.ServiceType == typeof(CreditLimitQueryService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(CreditLimitCommandService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(FixedAssetDraftService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(PurchasePaymentSettlementDraftService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(PurchasePaymentDraftService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(FixedAssetAccountMapService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(GlReadService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(FiArDetailReportService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(SalesSourceReadService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(IFinanceRevenueSource)
            && x.ImplementationType == typeof(FinanceRevenueSource) && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(IFinanceOpenArSource)
            && x.ImplementationType == typeof(FinanceOpenArSource) && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(FiCustomerStatementOwner)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(IFinanceCustomerStatementSource)
            && x.ImplementationFactory != null
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(PurchaseSourceReadService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(GlPeriodCommandService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(SalesInvoiceAccountMapService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(PurchaseInvoiceAccountMapService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(SalesCollectionAccountMapService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(OtherPaymentAccountMapService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(PurchasePaymentAccountMapService)
            && x.Lifetime == ServiceLifetime.Scoped);
    }

    [Fact]
    public void ModuleReportsPostedAccountUsageToMasterData()
    {
        // FI-GL-USAGE-006: MD asks every registered IAccountUsage; FI contributes exactly one scoped implementation.
        var services = new ServiceCollection();
        new FinanceModule().AddServices(services, new ConfigurationBuilder().Build());
        services.Should().ContainSingle(x => x.ServiceType == typeof(IAccountUsage))
            .Which.Should().Match<ServiceDescriptor>(x => x.ImplementationType == typeof(FinanceAccountUsage)
                && x.Lifetime == ServiceLifetime.Scoped);
    }

    [Fact]
    public void ModuleReportsPostedCollectionFundAccountUsageToMasterData()
    {
        // FI-FUND-USAGE-004 (WU-FI-005a2e, ADR-124): MD asks every registered IFundAccountUsage before deleting a fund
        // account; FI contributes exactly one scoped implementation backed by posted collection receipts.
        var services = new ServiceCollection();
        new FinanceModule().AddServices(services, new ConfigurationBuilder().Build());
        services.Should().ContainSingle(x => x.ServiceType == typeof(IFundAccountUsage))
            .Which.Should().Match<ServiceDescriptor>(x => x.ImplementationType == typeof(FinanceFundAccountUsage)
                && x.Lifetime == ServiceLifetime.Scoped);
    }

    [Fact]
    public void ModuleReportsOtherPaymentExpenseCategoryUsageToMasterData()
    {
        // FI-OP-USAGE-005 (WU-FI-008b1, ADR-212): MD asks every registered IIncomeExpenseCategoryUsage before deleting a
        // category; FI contributes exactly one scoped implementation backed by other payment documents, sources and maps.
        var services = new ServiceCollection();
        new FinanceModule().AddServices(services, new ConfigurationBuilder().Build());
        services.Should().ContainSingle(x => x.ServiceType == typeof(IIncomeExpenseCategoryUsage))
            .Which.Should().Match<ServiceDescriptor>(x => x.ImplementationType == typeof(FinanceIncomeExpenseCategoryUsage)
                && x.Lifetime == ServiceLifetime.Scoped);
    }

    [Fact]
    public void ModuleRegistersOneScopedOtherPaymentApprovalHandlerAndSubmissionService()
    {
        // FI-OP-WF-009 (WU-FI-008b2): SYS dispatches the AP.OTHER_PAYMENT final decision to exactly one scoped FI
        // handler (same DbContext and transaction as SYS); submission and approval posting are scoped too.
        var services = new ServiceCollection();
        new FinanceModule().AddServices(services, new ConfigurationBuilder().Build());
        services.Should().ContainSingle(x => x.ServiceType == typeof(MyERP.Shared.Approvals.IApprovalResultHandler)
                && x.ImplementationType == typeof(OtherPaymentApprovalResultHandler))
            .Which.Lifetime.Should().Be(ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(OtherPaymentSubmissionService))
            .Which.Lifetime.Should().Be(ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(OtherPaymentApprovalPosting))
            .Which.Lifetime.Should().Be(ServiceLifetime.Scoped);
        new OtherPaymentApprovalResultHandler(null!, null!).DocumentType.Should().Be("AP.OTHER_PAYMENT");
    }

    [Fact]
    public void ModuleRegistersOneScopedOtherCollectionApprovalHandlerAndSubmissionService()
    {
        // FI-OC-WF-009 (WU-FI-007b1, ADR-259): SYS dispatches the AR.OTHER_COLLECTION final decision to exactly one
        // scoped FI handler (same DbContext and transaction as SYS); submission and approval posting are scoped too.
        var services = new ServiceCollection();
        new FinanceModule().AddServices(services, new ConfigurationBuilder().Build());
        services.Should().ContainSingle(x => x.ServiceType == typeof(MyERP.Shared.Approvals.IApprovalResultHandler)
                && x.ImplementationType == typeof(OtherCollectionApprovalResultHandler))
            .Which.Lifetime.Should().Be(ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(OtherCollectionSubmissionService))
            .Which.Lifetime.Should().Be(ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(OtherCollectionApprovalPosting))
            .Which.Lifetime.Should().Be(ServiceLifetime.Scoped);
        new OtherCollectionApprovalResultHandler(null!, null!).DocumentType.Should().Be("AR.OTHER_COLLECTION");
    }

    [Fact]
    public void ModuleRegistersPurchaseCreditApprovalAndPostingMapAsScopedServices()
    {
        var services = new ServiceCollection();
        new FinanceModule().AddServices(services, new ConfigurationBuilder().Build());
        services.Should().ContainSingle(x => x.ServiceType == typeof(MyERP.Shared.Approvals.IApprovalResultHandler)
            && x.ImplementationType == typeof(PurchaseCreditApprovalResultHandler)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(PurchaseCreditSubmissionService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(PurchaseCreditApprovalPosting)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(IGlPostingMappingVersionSource)
            && x.ImplementationType == typeof(PurchaseCreditMappingVersionSource)
            && x.Lifetime == ServiceLifetime.Scoped);
        new PurchaseCreditApprovalResultHandler(null!, null!).DocumentType.Should().Be("AP.CREDIT");
    }

    [Fact]
    public void ModuleRegistersFixedAssetSysHandlerAndSubmissionAsScopedServices()
    {
        var services = new ServiceCollection();
        new FinanceModule().AddServices(services, new ConfigurationBuilder().Build());
        services.Should().ContainSingle(x => x.ServiceType == typeof(MyERP.Shared.Approvals.IApprovalResultHandler)
            && x.ImplementationType == typeof(FixedAssetApprovalResultHandler)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(FixedAssetSubmissionService)
            && x.Lifetime == ServiceLifetime.Scoped);
        services.Should().ContainSingle(x => x.ServiceType == typeof(Func<FixedAssetApprovalPosting>)
            && x.Lifetime == ServiceLifetime.Scoped);
    }

    [Fact]
    public void ModuleRegistersSeparateCreditPermissionsUnderTheArPrefix()
    {
        // FI-CREDIT-012: VIEW/CREATE/EDIT/DEACTIVATE are separate catalogue entries owned by FI.
        var services = new ServiceCollection();
        new FinanceModule().AddServices(services, new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var permissions = provider.GetServices<IPermissionDefinitionProvider>().Single().Permissions;

        permissions.Should().OnlyContain(x => x.Module == "FI");
        permissions.Select(x => x.Code).Should().BeEquivalentTo([.. CreditPermissions, .. SalesReadPermissions, .. GlReadPermissions,
            .. GlWritePermissions, .. CollectionPermissions, .. SettlementPermissions, .. OtherPaymentPermissions,
            .. OtherCollectionPermissions, .. PurchasePaymentPermissions, .. PurchaseCreditPermissions,
            .. FixedAssetDraftPermissions, .. FixedAssetMapPermissions, .. ReportPermissions, .. CashOpeningPermissions]);
        permissions.Should().OnlyContain(x => PermissionCode.IsValid(x.Code));
    }

    [Fact]
    public void FinanceSeedRoleMaintainsLimitsAndManagerOnlyViewsThem()
    {
        var permissions = new FinancePermissions().Permissions;
        string[] Granted(string role) =>
            [.. permissions.Where(SystemSeedData.Roles.Single(r => r.Code == role).Grants).Select(p => p.Code)];

        Granted("FINANCE").Should().BeEquivalentTo([.. CreditPermissions, .. SalesReadPermissions, .. GlReadPermissions,
            .. GlWritePermissions, .. CollectionPermissions, .. SettlementPermissions, .. OtherPaymentPermissions,
            .. OtherCollectionPermissions, .. PurchasePaymentPermissions, .. PurchaseCreditPermissions,
            .. FixedAssetDraftPermissions, .. FixedAssetMapPermissions, .. ReportPermissions, .. CashOpeningPermissions]);
        Granted("MANAGER").Should().BeEquivalentTo(["AR.CREDIT.VIEW", "AR.COLLECTION.VIEW", "AR.SETTLEMENT.VIEW", "AP.OTHER_PAYMENT.VIEW", "AR.OTHER_COLLECTION.VIEW","AP.PAYMENT.VIEW", "AP.SETTLEMENT.VIEW", "AP.CREDIT.VIEW", "FA.ASSET.VIEW", "FA.ACCOUNT_MAP.VIEW", "CM.CASH_OPENING.VIEW", "CM.CASH_BOOK.VIEW", .. SalesReadPermissions, .. GlReadPermissions, .. ReportViewPermissions]);
        Granted("VIEWER").Should().BeEquivalentTo(["AR.CREDIT.VIEW", "AR.COLLECTION.VIEW", "AR.SETTLEMENT.VIEW", "AP.OTHER_PAYMENT.VIEW", "AR.OTHER_COLLECTION.VIEW","AP.PAYMENT.VIEW", "AP.SETTLEMENT.VIEW", "AP.CREDIT.VIEW", "FA.ASSET.VIEW", "FA.ACCOUNT_MAP.VIEW", "CM.CASH_OPENING.VIEW", "CM.CASH_BOOK.VIEW", .. SalesReadPermissions, .. GlReadPermissions, .. ReportViewPermissions]);
        Granted("SALES").Should().BeEmpty();
    }
}
