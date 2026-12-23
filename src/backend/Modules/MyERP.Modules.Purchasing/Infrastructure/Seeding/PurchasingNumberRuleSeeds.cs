using MyERP.Modules.Purchasing.Application;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Shared.Infrastructure.Seeding;

namespace MyERP.Modules.Purchasing.Infrastructure.Seeding;

/// <summary>
/// WU-PUR-007e6a (ADR-232): demo number rules for purchasing documents through the SYS number-rule seed contract
/// (ADR-135; PUR writes no SYS table). Requisition <c>PR</c>, RFQ <c>RFQ</c>, order <c>PO</c>, receipt <c>GR</c>,
/// return <c>PRT</c>, each + year-month + 4 digits, reset monthly. Without them a Development database rejects every
/// purchasing save with 422 <c>SYS.NUMBER_RULE.NOT_CONFIGURED</c>. Existing (user-edited or deactivated) rules are never changed.
/// </summary>
public sealed class PurchasingNumberRuleSeeds : ISeedNumberRuleProvider
{
    public string Module => PurchasingModuleContracts.ModuleCode;

    public IReadOnlyList<SeedNumberRuleDefinition> Rules { get; } =
    [
        new(RequisitionCreateService.DocumentType, "請購單", "PR", EnglishName: "Purchase Requisition"),
        new(RfqDraftService.DocumentType, "詢價單", "RFQ", EnglishName: "Request for Quotation"),
        new(RfqConversionService.DocumentType, "採購訂單", "PO", EnglishName: "Purchase Order"),
        new(PurchaseReceiptDraftService.DocumentType, "採購收貨", "GR", EnglishName: "Purchase Receipt"),
        new(PurchaseReturnDraftService.DocumentType, "採購退貨", "PRT", EnglishName: "Purchase Return"),
    ];
}
