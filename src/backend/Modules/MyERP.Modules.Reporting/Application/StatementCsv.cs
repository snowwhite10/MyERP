using MyERP.Shared.Export;

namespace MyERP.Modules.Reporting.Application;

/// <summary>Which FI statement an export comes from; movement wording differs (receivable vs payable).</summary>
public enum StatementPartner
{
    Client,
    Supplier
}

/// <summary>
/// BI statement CSV text in zh-Hant / zh-Hans / en (MASTER_PROMPT 9.1, ADR-262, BR-BI-036). Column titles, row types
/// and movement kinds use the 介面 4.4.1.7.20–21 wording (layout.statement.*); dates stay ISO and amounts invariant
/// so the file reads the same in every locale. Unknown FI movement kinds are written as their formula-safe code.
/// </summary>
public static class StatementCsv
{
    private static readonly string[] Hant =
        ["列類型", "日期", "過帳時間", "過帳序號", "異動", "來源模組", "來源 ID", "傳票", "金額", "累計餘額", "本位幣"];

    private static readonly string[] Hans =
        ["行类型", "日期", "过账时间", "过账序号", "变动", "来源模块", "来源 ID", "凭证", "金额", "累计余额", "本位币"];

    private static readonly string[] En =
    [
        "Row type", "Date", "Posted at", "Posting sequence", "Movement", "Source module", "Source ID", "Journal",
        "Amount", "Running balance", "Base currency"
    ];

    public static IReadOnlyList<string> Headers(string language) => language switch
    {
        "zh-Hans" => Hans,
        "en" => En,
        _ => Hant
    };

    public static string HeaderLine(string language) =>
        string.Join(',', Headers(language).Select(CsvExportWriter.Cell));

    public static string OpeningText(string language) => language switch
    {
        "zh-Hans" => "期初余额",
        "en" => "Opening balance",
        _ => "期初餘額"
    };

    public static string LineText(string language) => language switch
    {
        "zh-Hans" => "变动",
        "en" => "Movement",
        _ => "異動"
    };

    public static string ClosingText(string language) => language switch
    {
        "zh-Hans" => "期末余额",
        "en" => "Closing balance",
        _ => "期末餘額"
    };

    /// <summary>Same wording as the statement pages' movement column; the result is already a safe CSV cell.</summary>
    public static string MovementCell(StatementPartner partner, string movementKind, string language) =>
        (partner, movementKind, language) switch
        {
            (StatementPartner.Client, "Charge", "en") => "Charge",
            (StatementPartner.Client, "Charge", "zh-Hans") => "应收",
            (StatementPartner.Client, "Charge", _) => "應收",
            (StatementPartner.Client, "Credit", "en") => "Credit",
            (StatementPartner.Client, "Credit", "zh-Hans") => "贷项",
            (StatementPartner.Client, "Credit", _) => "貸項",
            (StatementPartner.Client, "Allocation", "en") => "Collection applied",
            (StatementPartner.Client, "Allocation", "zh-Hans") => "收款核销",
            (StatementPartner.Client, "Allocation", _) => "收款核銷",
            (StatementPartner.Supplier, "Charge", "en") => "Payable",
            (StatementPartner.Supplier, "Charge", "zh-Hans") => "应付",
            (StatementPartner.Supplier, "Charge", _) => "應付",
            (StatementPartner.Supplier, "Allocation", "en") => "Payment applied",
            (StatementPartner.Supplier, "Allocation", "zh-Hans") => "付款核销",
            (StatementPartner.Supplier, "Allocation", _) => "付款核銷",
            _ => CsvExportWriter.Cell(movementKind)
        };
}
