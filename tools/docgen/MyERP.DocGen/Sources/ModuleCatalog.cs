namespace MyERP.DocGen.Sources;

/// <summary>SRS 模組（MASTER_PROMPT 15.1）。編號連續、不得跳號；每個模組在 SRS 4.1、4.4、4.5 與 SDS 4.2 都要有章節（ADR-297）。</summary>
/// <param name="Number">SRS 模組編號，出現在需求 ID 中。</param>
/// <param name="Name">英文名稱（4.1.1 / 4.4.1 小節標題用 "{Name} Module"）。</param>
/// <param name="FeatureTitle">SRS 2.2 小節標題；每個模組一小節，與 4.1.1 的模組一致（ADR-307）。</param>
/// <param name="Codes">對應的 MyERP 模組代碼。</param>
public sealed record SrsModule(int Number, string Name, string FeatureTitle, IReadOnlyList<string> Codes);

public static class ModuleCatalog
{
    public static IReadOnlyList<SrsModule> All { get; } =
    [
        new(1, "User", "User Management", ["SYS"]),
        new(2, "Sales", "Sales Management", ["SD"]),
        new(3, "Purchase", "Purchase Management", ["PUR"]),
        new(4, "Inventory", "Inventory Management", ["INV"]),
        new(5, "Accounting", "Accounting Management", ["FI"]),
        new(6, "Report", "Report Management", ["BI"]),
        new(7, "Settings", "Settings Management", ["MD", "SYS"]),
        new(8, "Production", "Production Management", ["PP"]),
        new(9, "Controlling", "Controlling Management", ["CO"]),
        new(10, "Quality", "Quality Management", ["QM"]),
        new(11, "Maintenance", "Maintenance Management", ["PM"]),
        new(12, "CRM", "Customer Relationship Management", ["CRM"]),
        new(13, "Human Resources", "Human Resources Management", ["HR"]),
        new(14, "Project", "Project Management", ["PS"]),
        new(15, "Supply Chain", "Supply Chain Management", ["SCM"]),
    ];

    public static SrsModule? Find(int number) => All.FirstOrDefault(m => m.Number == number);

    /// <summary>標題用名稱；未登錄的編號（16+ 創意擴充）以 "Module N" 代替，並由一致性檢查報錯。</summary>
    public static string NameOf(int number) => Find(number)?.Name ?? $"Module {number}";
}
