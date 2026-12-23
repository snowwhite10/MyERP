using Microsoft.Extensions.Configuration;
using MyERP.Shared.Infrastructure.Seeding;
using MyERP.Shared.Security;

namespace MyERP.Modules.System.Application.Seeding;

/// <summary>種子帳號（<c>SeedUsers</c> 設定區段，只放在 appsettings.Development.json，MASTER_PROMPT 第 12 節）。</summary>
public sealed class SeedUserOptions
{
    public const string SectionName = "SeedUsers";

    public string Username { get; set; } = "";

    public string Password { get; set; } = "";

    /// <summary><see cref="SystemSeedData.Roles"/> 的角色代碼。</summary>
    public string Role { get; set; } = "";
}

/// <summary>
/// 示範公司；<c>English*</c> 供英文示範資料（<c>Seed:Language=en</c>，WU-DOC-P1-DEMO-DATA、ADR-290）使用。
/// 英文示範資料是馬來西亞公司（WU-DOC-P1-MYR、ADR-294）：<c>EnglishCode</c>／<c>EnglishBaseCurrency</c> 取代代碼與本位幣。
/// </summary>
public sealed record SeedCompany(
    string Code, string Name, string BaseCurrency, IReadOnlyList<SeedOrganizationUnit> Branches, string? EnglishName = null,
    string? EnglishCode = null, string? EnglishBaseCurrency = null);

public sealed record SeedOrganizationUnit(string Code, string Name, string? EnglishName = null, string? EnglishCode = null);

/// <summary>
/// 種子角色。權限以規則表示，在種子執行時對照權限目錄展開：之後新模組宣告的權限，重新執行種子即補上（ADR-023）。
/// </summary>
public sealed record SeedRole(
    string Code,
    string Name,
    string Description,
    string DepartmentCode,
    bool IsFullAccess,
    Func<PermissionDefinition, bool> Grants,
    string? EnglishName = null,
    string? EnglishDescription = null);

/// <summary>示範組織與角色（MASTER_PROMPT 第 12 節）；帳號與密碼在設定檔。</summary>
public static class SystemSeedData
{
    public static IReadOnlyList<SeedCompany> Companies { get; } =
    [
        // 本位幣待 MD 幣別主檔與公司財務設定建立後寫入（ADR-023）；目前只作為示範資料的說明
        new("TW01", "MyERP 台灣股份有限公司", "TWD",
        [
            new("TPE", "台北總公司", "Kuala Lumpur Head Office", "KUL"),
            new("TXG", "台中分公司", "Penang Branch", "PEN"),
            new("KHH", "高雄分公司", "Johor Bahru Branch", "JHB"),
        ], "Acme Trading Sdn. Bhd.", "MY01", "MYR"),
        new("HK01", "MyERP 香港有限公司", "HKD",
        [
            new("HKG", "香港總公司", "Hong Kong Head Office"),
            new("KLN", "九龍分公司", "Kowloon Branch"),
        ], "Acme Trading (HK) Limited"),
    ];

    /// <summary>每間公司都建立的部門；部門不指定分店（全公司共用）。</summary>
    /// <summary>
    /// 依種子語言取得示範公司：英文模式改用英文代碼、本位幣與名稱（含分店，ADR-294）；
    /// 其他模式原樣回傳 <see cref="Companies"/>，既有開發庫、測試與 E2E 不受影響。
    /// </summary>
    public static IReadOnlyList<SeedCompany> CompaniesFor(IConfiguration? configuration) =>
        !SeedLanguage.IsEnglish(configuration)
            ? Companies
            : [.. Companies.Select(c => c with
            {
                Code = c.EnglishCode ?? c.Code,
                Name = c.EnglishName ?? c.Name,
                BaseCurrency = c.EnglishBaseCurrency ?? c.BaseCurrency,
                Branches = [.. c.Branches.Select(b => b with { Code = b.EnglishCode ?? b.Code, Name = b.EnglishName ?? b.Name })],
            })];

    public static IReadOnlyList<SeedOrganizationUnit> Departments { get; } =
    [
        new("ADM", "管理部", "Administration"),
        new("FIN", "財務部", "Finance"),
        new("SAL", "業務部", "Sales"),
        new("PUR", "採購部", "Purchasing"),
        new("WH", "倉儲部", "Warehouse"),
        new("PRD", "生產部", "Production"),
        new("HR", "人資部", "Human Resources"),
    ];

    public static IReadOnlyList<SeedRole> Roles { get; } =
    [
        new("ADMIN", "系統管理員", "全部權限", "ADM", IsFullAccess: true, _ => false,
            "System Administrator", "Full access"),
        new("FINANCE", "財務", "FI、CO 全部；其他唯讀", "FIN", false,
            p => InModule(p, "FI", "CO") || IsView(p) || IsOwnApproval(p),
            "Finance", "FI and CO full access; read-only elsewhere"),
        new("SALES", "銷售", "SD、CRM 全部；庫存唯讀", "SAL", false,
            p => InModule(p, "SD", "CRM") || (InModule(p, "INV") && IsView(p)) || IsOwnApproval(p),
            "Sales", "SD and CRM full access; inventory read-only"),
        new("PURCHASE", "採購", "PUR、供應商主檔", "PUR", false,
            p => InModule(p, "PUR") || OnResource(p, "MD", "SUPPLIER") || IsOwnApproval(p),
            "Purchasing", "PUR and supplier master data"),
        new("WAREHOUSE", "倉庫", "INV（含倉儲作業）", "WH", false,
            p => InModule(p, "INV") || IsOwnApproval(p),
            "Warehouse", "INV including warehouse operations"),
        new("PRODUCTION", "生產", "PP、QM、PM", "PRD", false,
            p => InModule(p, "PP", "QM", "PM") || IsOwnApproval(p),
            "Production", "PP, QM and PM"),
        new("HR", "人資", "HR", "HR", false,
            p => InModule(p, "HR") || IsOwnApproval(p),
            "Human Resources", "HR"),
        new("MANAGER", "主管", "各模組審批權限 + 全部報表（含各模組查詢）", "ADM", false,
            p => IsOwnApproval(p) || HasAction(p, "APPROVE", "REJECT") || IsApproverOverride(p) || InModule(p, "BI") || IsView(p),
            "Manager", "Approvals in every module and all reports"),
        new("VIEWER", "唯讀", "全系統唯讀；本人通知可標記已讀", "ADM", false, p => IsView(p) || IsOwnNotification(p),
            "Viewer", "Read-only access; may mark own notifications as read"),
    ];

    private static bool InModule(PermissionDefinition p, params string[] modules) =>
        modules.Contains(p.Module, StringComparer.OrdinalIgnoreCase);

    private static bool IsView(PermissionDefinition p) => HasAction(p, "VIEW");

    private static bool HasAction(PermissionDefinition p, params string[] actions) =>
        actions.Any(a => p.Code.EndsWith("." + a, StringComparison.Ordinal));

    /// <summary>模組內某資源（含其子資源，例如 SUPPLIER、SUPPLIER_CONTACT）。</summary>
    private static bool OnResource(PermissionDefinition p, string module, string resource) =>
        InModule(p, module) && p.Code.Split('.')[1].StartsWith(resource, StringComparison.Ordinal);

    /// <summary>本人的審批待辦（查詢與核准／駁回）及站內通知：業務角色都可能被指定為審批人或通知收件人。</summary>
    private static bool IsOwnApproval(PermissionDefinition p) =>
        p.Code is "SYS.APPROVAL.VIEW" or "SYS.APPROVAL.PROCESS" || IsOwnNotification(p);

    /// <summary>
    /// 審批人在最終核准時行使的覆核權（ADR-175）：信用覆核理由隨最終核准提交（ADR-171），審批人必須本人持有。
    /// 單價覆核（SAL.PRICING.OVERRIDE）在開單時由業務填寫，不屬審批權。
    /// </summary>
    private static bool IsApproverOverride(PermissionDefinition p) => p.Code is "SAL.CREDIT.OVERRIDE";

    /// <summary>站內通知只處理本人資料（REQ_F4118.33.2–3）。</summary>
    private static bool IsOwnNotification(PermissionDefinition p) =>
        p.Code is "SYS.NOTIFICATION.VIEW" or "SYS.NOTIFICATION.READ";
}
