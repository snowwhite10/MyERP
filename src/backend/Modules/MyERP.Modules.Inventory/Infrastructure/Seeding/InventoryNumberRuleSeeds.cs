using MyERP.Modules.Inventory.Application;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Shared.Infrastructure.Seeding;

namespace MyERP.Modules.Inventory.Infrastructure.Seeding;

/// <summary>
/// WU-INV-NRSEED (ADR-238): demo number rules for inventory documents through the SYS number-rule seed contract
/// (ADR-135; INV writes no SYS table). Transfer <c>TF</c>, stocktake <c>ST</c>, assembly <c>AS</c>, disassembly <c>DA</c>,
/// other receipt <c>OR</c>, other issue <c>OI</c>, each + year-month + 4 digits, reset monthly. Without them a Development
/// database rejects every inventory document create with 422 <c>SYS.NUMBER_RULE.NOT_CONFIGURED</c>.
/// Existing (user-edited or deactivated) rules are never changed.
/// </summary>
public sealed class InventoryNumberRuleSeeds : ISeedNumberRuleProvider
{
    public string Module => InventoryModuleContracts.ModuleCode;

    public IReadOnlyList<SeedNumberRuleDefinition> Rules { get; } =
    [
        new(TransferService.DocumentType, "調撥單", "TF"),
        new(StocktakeService.DocumentType, "盤點單", "ST"),
        new(AssemblyService.DocumentType, "組裝單", "AS"),
        new(DisassemblyService.DocumentType, "拆卸單", "DA"),
        new(OtherReceiptService.DocumentType, "其他入庫", "OR"),
        new(OtherIssueService.DocumentType, "其他出庫", "OI"),
    ];
}
