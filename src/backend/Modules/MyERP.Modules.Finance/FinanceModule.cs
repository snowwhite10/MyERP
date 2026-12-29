using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Approvals;
using MyERP.Shared.Infrastructure.Modules;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance;

/// <summary>FI composition root: credit key/limit/exposure foundation (WU-FI-001a/b1), credit limit API (001b2) and GL posting service over its SQL port (004a3x1b2b1).</summary>
public sealed class FinanceModule : IErpModule
{
    public string Code => FinanceModuleContracts.ModuleCode;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IPermissionDefinitionProvider, FinancePermissions>();
        services.AddSingleton<IModuleDbModel, CustomerCreditDbModel>();
        services.AddSingleton<IModuleDbModel, GlPeriodDbModel>();
        services.AddSingleton<IModuleDbModel, GlJournalDbModel>();
        services.AddSingleton<IModuleDbModel, FiCashBookDbModel>();
        services.AddSingleton<IModuleDbModel, FiCashOpeningDbModel>();
        services.AddSingleton<IModuleDbModel, FixedAssetDbModel>();
        services.AddSingleton<IModuleDbModel, FixedAssetAccountMapDbModel>();
        services.AddSingleton<IModuleDbModel, SalesSourceDbModel>();
        services.AddSingleton<IModuleDbModel, FiRevenueManifestDbModel>();
        services.AddSingleton<IModuleDbModel, FiOpenArManifestDbModel>();
        services.AddSingleton<IModuleDbModel, FiStatementManifestDbModel>();
        services.AddSingleton<IModuleDbModel, FiReportManifestDbModel>();
        services.AddSingleton<IModuleDbModel, SalesInvoiceAccountMapDbModel>();
        services.AddSingleton<IModuleDbModel, PurchaseSourceDbModel>();
        services.AddSingleton<IModuleDbModel, PurchasePaymentDbModel>();
        services.AddSingleton<IModuleDbModel, PurchasePaymentDocumentDbModel>();
        services.AddSingleton<IModuleDbModel, PurchasePaymentSettlementDocumentDbModel>();
        services.AddSingleton<IModuleDbModel, PurchaseCreditDocumentDbModel>();
        services.AddSingleton<IModuleDbModel, PurchaseCreditSourceDbModel>();
        services.AddSingleton<IModuleDbModel, OtherCollectionDocumentDbModel>();
        services.AddSingleton<IModuleDbModel, OtherCollectionPostingDbModel>();
        services.AddSingleton<IModuleDbModel, OtherPaymentDocumentDbModel>();
        services.AddSingleton<IModuleDbModel, OtherPaymentPostingDbModel>();
        services.AddSingleton<IModuleDbModel, PurchaseInvoiceAccountMapDbModel>();
        services.AddSingleton<IModuleDbModel, CollectionDbModel>();
        services.AddSingleton<IModuleDbModel, SalesCollectionAccountMapDbModel>();
        services.AddSingleton<IModuleDbModel, PurchasePaymentAccountMapDbModel>();
        services.AddSingleton<IModuleDbModel, CollectionReceiptDocumentDbModel>();
        services.AddSingleton<IModuleDbModel, CollectionSettlementDocumentDbModel>();
        services.AddScoped<ICustomerCreditService, CustomerCreditService>();
        services.AddScoped<GlPeriodWriteService>();
        services.AddScoped<GlPostingWriter>();
        services.AddScoped<IGlPostingTransactionPort, GlPostingTransactionPort>();
        services.AddScoped<IGlPostingService, GlPostingService>();
        services.AddScoped<IGlJoinedPostingService, GlJoinedPostingService>();
        services.AddScoped<FixedAssetPostingScope>();
        services.AddScoped<IGlPostingMappingVersionSource, FixedAssetMappingVersionSource>();
        services.AddScoped<ISalesInvoicePostingService, SalesInvoicePostingService>();
        // SD 發票科目映射正式來源（WU-FI-002a4a、ADR-109）：兩個介面同一型別、同一列、同一版本
        services.AddScoped<ISalesInvoiceAccountMapSource, SalesInvoiceAccountMapStore>();
        services.AddScoped<IGlPostingMappingVersionSource, SalesInvoiceAccountMapStore>();
        // 銷退信用過帳（WU-FI-002a3b、ADR-113）：沿用發票映射列，SD/Return 版本＝同一列版本
        services.AddScoped<ISalesCreditPostingService, SalesCreditPostingService>();
        services.AddScoped<IGlPostingMappingVersionSource, SalesReturnMappingVersionSource>();
        // PUR 採購發票科目映射正式來源（WU-FI-003a2a、ADR-116）：兩個介面同一型別、同一列、同一版本
        services.AddScoped<IPurchaseInvoiceAccountMapSource, PurchaseInvoiceAccountMapStore>();
        services.AddScoped<IGlPostingMappingVersionSource, PurchaseInvoiceAccountMapStore>();
        services.AddScoped<IGlPostingMappingVersionSource, PurchaseCreditMappingVersionSource>();
        // PUR 採購發票應付過帳（WU-FI-003a2b、ADR-117）：PUR 來源埠 IFinancePurchaseInvoiceSource 由 PUR-008a 註冊
        services.AddScoped<IPurchaseInvoicePostingService, PurchaseInvoicePostingService>();
        // 收款／核銷科目映射正式來源（WU-FI-005a2a、ADR-120）：FI/SalesCollection 與 FI/CollectionWriteOff 共用同一列、同一版本
        services.AddScoped<ISalesCollectionAccountMapSource, SalesCollectionAccountMapStore>();
        services.AddScoped<IGlPostingMappingVersionSource, SalesCollectionAccountMapStore>();
        services.AddScoped<IGlPostingMappingVersionSource, CollectionWriteOffMappingVersionSource>();
        // 採購付款／付款核銷科目映射正式來源（WU-FI-006a4a、ADR-251）：FI/PurchasePayment 與 FI/PaymentWriteOff 共用同一列、同一版本
        services.AddScoped<IPurchasePaymentAccountMapSource, PurchasePaymentAccountMapStore>();
        services.AddScoped<IGlPostingMappingVersionSource, PurchasePaymentAccountMapStore>();
        services.AddScoped<IGlPostingMappingVersionSource, PaymentWriteOffMappingVersionSource>();
        // 銷售收款過帳（WU-FI-005a2b、ADR-121）；收款單據來源埠真版、送審／撤回與 SYS 最終審批同交易過帳（WU-FI-005b3a、ADR-128）
        services.AddScoped<IFinanceCollectionReceiptSource, CollectionReceiptDocumentSource>();
        services.AddScoped<CollectionReceiptApprovalPosting>();
        services.AddScoped<CollectionReceiptSubmissionService>();
        services.AddScoped<IApprovalResultHandler, CollectionReceiptApprovalResultHandler>();
        services.AddScoped<ICollectionReceiptPostingService, CollectionReceiptPostingService>();
        // 採購付款原子過帳（WU-FI-006a4b、ADR-252）：供應商鍵→付款來源鍵→重放→UPDLOCK 重讀→銀行參考鍵→GL→ap_payment_source
        services.AddScoped<IPurchasePaymentPostingService, PurchasePaymentPostingService>();
        // 付款核銷原子過帳（WU-FI-006a4c、ADR-253）：供應商鍵→重放→UPDLOCK 重讀→付款鍵→應付鍵升冪→核銷鍵→GL→settlement／allocation
        services.AddScoped<IPurchasePaymentWriteOffPostingService, PurchasePaymentWriteOffPostingService>();
        // 收款核銷過帳（WU-FI-005a2c、ADR-122）；核銷單據來源埠真版、送審／撤回與 SYS 最終審批同交易過帳（WU-FI-005b3b、ADR-128）
        services.AddScoped<IFinanceCollectionWriteOffSource, CollectionSettlementDocumentSource>();
        services.AddScoped<CollectionSettlementApprovalPosting>();
        services.AddScoped<CollectionSettlementSubmissionService>();
        services.AddScoped<IApprovalResultHandler, CollectionSettlementApprovalResultHandler>();
        services.AddScoped<ICollectionWriteOffPostingService, CollectionWriteOffPostingService>();
        services.AddScoped<IAccountUsage, FinanceAccountUsage>();
        services.AddScoped<IFundAccountUsage, FinanceFundAccountUsage>();
        // MD asks these before deleting a customer or supplier (ADR-309)
        services.AddScoped<ICustomerUsage, FinanceCustomerUsage>();
        services.AddScoped<ISupplierUsage, FinanceSupplierUsage>();
        // 其他付款費用類別使用守衛（WU-FI-008b1、ADR-212）：MD 刪除收支類別前詢問
        services.AddScoped<IIncomeExpenseCategoryUsage, FinanceIncomeExpenseCategoryUsage>();
        services.AddScoped<CreditLimitCommandService>();
        services.AddScoped<FiCashOpeningDraftService>();
        // 資金帳現金簿受權 Snapshot 讀取（WU-FI-010a3b2a、ADR-284）：已過帳期初證明完整才回餘額
        services.AddScoped<FiCashBookSource>();
        // 現金簿固定集合 manifest／分頁 token／FI Contracts（WU-FI-010a3b2b、ADR-285）
        services.AddScoped<FiCashBookReportService>();
        services.AddScoped<IFinanceCashBookSource>(sp => sp.GetRequiredService<FiCashBookReportService>());
        // 資金帳期初送審／撤回與 SYS 最終核准同交易過帳（WU-FI-010a3b1c、ADR-283）：FI/CashOpening 映射版本＝期初列版本
        services.AddScoped<FiCashOpeningPostingScope>();
        services.AddScoped<IGlPostingMappingVersionSource, FiCashOpeningMappingVersionSource>();
        services.AddScoped<IFiCashOpeningPosting, FiCashOpeningPostingService>();
        services.AddScoped<FiCashOpeningSubmissionService>();
        services.AddScoped<IApprovalResultHandler, FiCashOpeningApprovalResultHandler>();
        services.AddScoped<CreditLimitQueryService>();
        services.AddScoped<GlSourceDocumentNumbers>();
        services.AddScoped<GlReadService>();
        services.AddScoped<SalesSourceReadService>();
        services.AddScoped<IFinanceRevenueSource, FinanceRevenueSource>();
        services.AddScoped<IFinanceOpenArSource, FinanceOpenArSource>();
        services.AddScoped<FiArApDetailSource>();
        services.AddScoped<FiArDetailReportService>();
        services.AddScoped<FiApDetailReportService>();
        services.AddScoped<FiOtherIncomeExpenseSource>();
        services.AddScoped<FiOtherIncomeExpenseReportService>();
        services.AddScoped<FiReportExportAudit>();
        services.AddScoped<IFinanceOtherIncomeExpenseSource>(sp => sp.GetRequiredService<FiOtherIncomeExpenseSource>());
        services.AddScoped<FiCustomerStatementOwner>();
        services.AddScoped<IFinanceCustomerStatementSource>(sp => sp.GetRequiredService<FiCustomerStatementOwner>());
        services.AddScoped<FiSupplierStatementOwner>();
        services.AddScoped<IFinanceSupplierStatementSource>(sp => sp.GetRequiredService<FiSupplierStatementOwner>());
        services.AddScoped<MyERP.Modules.Reporting.Contracts.IReportDocumentNumberSource, FinanceReportDocumentNumberSource>();
        services.AddScoped<PurchaseSourceReadService>();
        services.AddScoped<GlPeriodCommandService>();
        services.AddScoped<SalesInvoiceAccountMapService>();
        services.AddScoped<PurchaseInvoiceAccountMapService>();
        services.AddScoped<SalesCollectionAccountMapService>();
        services.AddScoped<OtherPaymentAccountMapService>();
        services.AddScoped<OtherCollectionAccountMapService>();
        services.AddScoped<PurchasePaymentAccountMapService>();
        services.AddScoped<CollectionReceiptDocumentService>();
        services.AddScoped<OtherPaymentDocumentService>();
        services.AddScoped<OtherCollectionDocumentService>();
        services.AddScoped<PurchasePaymentDraftService>();
        services.AddScoped<PurchaseCreditDraftService>();
        services.AddScoped<PurchaseCreditApprovalPosting>();
        services.AddScoped<PurchaseCreditSubmissionService>();
        services.AddScoped<IApprovalResultHandler, PurchaseCreditApprovalResultHandler>();
        services.AddScoped<PurchasePaymentSettlementDraftService>();
        services.AddScoped<PurchasePaymentQueryService>();
        services.AddScoped<FixedAssetDraftService>();
        services.AddScoped<FixedAssetApprovalPosting>();
        services.AddScoped<Func<FixedAssetApprovalPosting>>(sp =>
            () => sp.GetRequiredService<FixedAssetApprovalPosting>());
        services.AddScoped<FixedAssetSubmissionService>();
        services.AddScoped<IApprovalResultHandler, FixedAssetApprovalResultHandler>();
        services.AddScoped<FixedAssetAccountResolver>();
        services.AddScoped<FixedAssetAccountMapService>();
        // 其他付款原子過帳（WU-FI-008a4、ADR-211）：FI/OtherPayment 映射版本依本 scope 正在過帳的費用類別讀取
        services.AddScoped<OtherPaymentPostingScope>();
        services.AddScoped<IGlPostingMappingVersionSource, OtherPaymentMappingVersionSource>();
        services.AddScoped<IOtherPaymentPostingService, OtherPaymentPostingService>();
        // 其他收款原子過帳＋現金帳借方（WU-FI-007a4／010a2o2、ADR-258）：FI/OtherCollection 映射版本依本 scope 正在過帳的收入類別讀取
        services.AddScoped<OtherCollectionPostingScope>();
        services.AddScoped<IGlPostingMappingVersionSource, OtherCollectionMappingVersionSource>();
        services.AddScoped<IOtherCollectionPostingService, OtherCollectionPostingService>();
        // 其他付款送審／撤回與 SYS 最終審批同交易過帳（WU-FI-008b2）
        services.AddScoped<OtherPaymentApprovalPosting>();
        services.AddScoped<OtherPaymentSubmissionService>();
        services.AddScoped<IApprovalResultHandler, OtherPaymentApprovalResultHandler>();
        // 其他收款送審／撤回與 SYS 最終審批同交易過帳（WU-FI-007b1、ADR-259）
        services.AddScoped<OtherCollectionApprovalPosting>();
        services.AddScoped<OtherCollectionSubmissionService>();
        services.AddScoped<IApprovalResultHandler, OtherCollectionApprovalResultHandler>();
        // 採購付款送審／撤回與 SYS 最終審批同交易過帳（WU-FI-006b1）
        services.AddScoped<PurchasePaymentApprovalPosting>();
        services.AddScoped<PurchasePaymentSubmissionService>();
        services.AddScoped<IApprovalResultHandler, PurchasePaymentApprovalResultHandler>();
        // 付款核銷送審／撤回與 SYS 最終審批同交易過帳（WU-FI-006b2）
        services.AddScoped<PurchasePaymentSettlementApprovalPosting>();
        services.AddScoped<PurchasePaymentSettlementSubmissionService>();
        services.AddScoped<IApprovalResultHandler, PurchasePaymentSettlementApprovalResultHandler>();
        services.AddScoped<CollectionReceiptQueryService>();
        services.AddScoped<OtherPaymentQueryService>();
        services.AddScoped<OtherCollectionQueryService>();
        services.AddScoped<CollectionSettlementDocumentService>();
        services.AddScoped<CollectionSettlementQueryService>();
        services.AddScoped<OpenReceivableQueryService>();
        // 示範期間與傳票種子（WU-FI-004c4a、ADR-105）：只在 Development 以 --seed 執行；映射在非 Development 回傳 0（拒絕過帳）
        services.AddScoped<IGlPostingMappingVersionSource, Infrastructure.Seeding.GlDemoSeedMapping>();
        services.AddScoped<Infrastructure.Seeding.GlDemoSeeder>();
        services.AddSingleton<MyERP.Shared.Infrastructure.Seeding.ISeedNumberRuleProvider,
            Infrastructure.Seeding.FinanceNumberRuleSeeds>();
        services.AddScoped<MyERP.Shared.Infrastructure.Seeding.IDataSeeder>(sp =>
            sp.GetRequiredService<Infrastructure.Seeding.GlDemoSeeder>());
    }
}

/// <summary>FI permission catalogue. Seed FINANCE receives every FI code; MANAGER and VIEWER receive VIEW only.</summary>
public sealed class FinancePermissions : IPermissionDefinitionProvider
{
    public IReadOnlyList<PermissionDefinition> Permissions { get; } =
    [
        .. new[] { "VIEW", "CREATE", "EDIT", "DEACTIVATE" }
            .Select(action => new PermissionDefinition($"AR.CREDIT.{action}", FinanceModuleContracts.ModuleCode)),
        new PermissionDefinition(GlReadService.PeriodViewPermission, FinanceModuleContracts.ModuleCode),
        .. new[] { GlPeriodCommandService.CreatePermission, GlPeriodCommandService.EditPermission,
            GlPeriodCommandService.ClosePermission, GlPeriodCommandService.ReopenPermission,
            GlPeriodCommandService.DeletePermission }
            .Select(code => new PermissionDefinition(code, FinanceModuleContracts.ModuleCode)),
        new PermissionDefinition(GlReadService.JournalViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(SalesSourceReadService.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(FinanceRevenueSource.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(FinanceOpenArSource.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(FiCustomerStatementOwner.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(FiSupplierStatementOwner.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(FiOtherIncomeExpenseSource.ViewPermission, FinanceModuleContracts.ModuleCode),
        .. new[] { FiCashOpeningDraftService.ViewPermission, FiCashOpeningDraftService.CreatePermission,
            FiCashOpeningDraftService.EditPermission, FiCashOpeningSubmissionService.SubmitPermission }
            .Select(code => new PermissionDefinition(code, FinanceModuleContracts.ModuleCode)),
        // 資金帳現金簿讀取（WU-FI-010a3b2a、ADR-284）：FINANCE 全部；MANAGER／VIEWER 只有 VIEW
        new PermissionDefinition(FiCashBookSource.ViewPermission, FinanceModuleContracts.ModuleCode),
        // FI 報表受權 HTTP（WU-BI-001b、ADR-275）：VIEW 與 EXPORT 分開；FINANCE 全部，MANAGER／VIEWER 只有 VIEW
        .. new[] { FiArApDetailSource.ReceivableViewPermission, Api.FinanceReportsController.ArDetailExportPermission,
            FiArApDetailSource.PayableViewPermission, Api.FinanceReportsController.ApDetailExportPermission,
            Api.FinanceReportsController.OtherReportExportPermission }
            .Select(code => new PermissionDefinition(code, FinanceModuleContracts.ModuleCode)),
        new PermissionDefinition(PurchaseSourceReadService.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(SalesInvoiceAccountMapService.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(SalesInvoiceAccountMapService.EditPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(PurchaseInvoiceAccountMapService.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(PurchaseInvoiceAccountMapService.EditPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(SalesCollectionAccountMapService.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(SalesCollectionAccountMapService.EditPermission, FinanceModuleContracts.ModuleCode),
        // 採購付款科目映射（WU-FI-006a4d、ADR-254）：FINANCE 全部；MANAGER／VIEWER 只有 VIEW
        new PermissionDefinition(PurchasePaymentAccountMapService.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(PurchasePaymentAccountMapService.EditPermission, FinanceModuleContracts.ModuleCode),
        // 其他付款費用類別對照（WU-FI-008b3b）：FINANCE 全部；MANAGER／VIEWER 只有 VIEW
        new PermissionDefinition(OtherPaymentAccountMapService.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(OtherPaymentAccountMapService.EditPermission, FinanceModuleContracts.ModuleCode),
        // 其他收款收入類別對照（WU-FI-007b2b）：FINANCE 全部；MANAGER／VIEWER 只有 VIEW
        new PermissionDefinition(OtherCollectionAccountMapService.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(OtherCollectionAccountMapService.EditPermission, FinanceModuleContracts.ModuleCode),
        // 銷售收款單據（WU-FI-005b4a、ADR-129）：FINANCE 全部；MANAGER／VIEWER 只有 VIEW（審批走 SYS.APPROVAL.PROCESS）
        .. new[] { CollectionReceiptDocumentService.ViewPermission, CollectionReceiptDocumentService.CreatePermission,
            CollectionReceiptDocumentService.EditPermission, CollectionReceiptDocumentService.DeletePermission,
            CollectionReceiptSubmissionService.SubmitPermission }
            .Select(code => new PermissionDefinition(code, FinanceModuleContracts.ModuleCode)),
        // 收款核銷單據（WU-FI-005b4b、ADR-130）：FINANCE 全部；MANAGER／VIEWER 只有 VIEW（審批走 SYS.APPROVAL.PROCESS）
        .. new[] { CollectionSettlementDocumentService.ViewPermission, CollectionSettlementDocumentService.CreatePermission,
            CollectionSettlementDocumentService.EditPermission, CollectionSettlementDocumentService.DeletePermission,
            CollectionSettlementSubmissionService.SubmitPermission }
            .Select(code => new PermissionDefinition(code, FinanceModuleContracts.ModuleCode)),
        // 其他付款單據（WU-FI-008b1、ADR-212）：FINANCE 全部；MANAGER／VIEWER 只有 VIEW（審批走 SYS.APPROVAL.PROCESS）
        .. new[] { OtherPaymentDocumentService.ViewPermission, OtherPaymentDocumentService.CreatePermission,
            OtherPaymentDocumentService.EditPermission, OtherPaymentDocumentService.DeletePermission,
            OtherPaymentDocumentService.SubmitPermission }
            .Select(code => new PermissionDefinition(code, FinanceModuleContracts.ModuleCode)),
        // 其他收款單據（WU-FI-007b1、ADR-259）：FINANCE 全部；MANAGER／VIEWER 只有 VIEW（審批走 SYS.APPROVAL.PROCESS）
        .. new[] { OtherCollectionDocumentService.ViewPermission, OtherCollectionDocumentService.CreatePermission,
            OtherCollectionDocumentService.EditPermission, OtherCollectionDocumentService.DeletePermission,
            OtherCollectionDocumentService.SubmitPermission }
            .Select(code => new PermissionDefinition(code, FinanceModuleContracts.ModuleCode)),
        .. new[] { PurchasePaymentDraftService.ViewPermission, PurchasePaymentDraftService.CreatePermission,
            PurchasePaymentDraftService.EditPermission, PurchasePaymentDraftService.DeletePermission,
            PurchasePaymentDraftService.SubmitPermission }
            .Select(code => new PermissionDefinition(code, FinanceModuleContracts.ModuleCode)),
        .. new[] { PurchaseCreditDraftService.ViewPermission, PurchaseCreditDraftService.CreatePermission,
            PurchaseCreditDraftService.EditPermission, PurchaseCreditDraftService.DeletePermission,
            PurchaseCreditDraftService.SubmitPermission }
            .Select(code => new PermissionDefinition(code, FinanceModuleContracts.ModuleCode)),
        // 採購付款核銷單據（WU-FI-006a3）：FINANCE 全部；MANAGER／VIEWER 只有 VIEW
        .. new[] { PurchasePaymentSettlementDraftService.ViewPermission, PurchasePaymentSettlementDraftService.CreatePermission,
            PurchasePaymentSettlementDraftService.EditPermission, PurchasePaymentSettlementDraftService.DeletePermission,
            PurchasePaymentSettlementDraftService.SubmitPermission }
            .Select(code => new PermissionDefinition(code, FinanceModuleContracts.ModuleCode)),
        .. new[] { FixedAssetDraftService.ViewPermission, FixedAssetDraftService.CreatePermission,
            FixedAssetDraftService.EditPermission, FixedAssetSubmissionService.SubmitPermission }
            .Select(code => new PermissionDefinition(code, FinanceModuleContracts.ModuleCode)),
        new PermissionDefinition(FixedAssetAccountMapService.ViewPermission, FinanceModuleContracts.ModuleCode),
        new PermissionDefinition(FixedAssetAccountMapService.EditPermission, FinanceModuleContracts.ModuleCode)
    ];
}
