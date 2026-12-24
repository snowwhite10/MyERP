using System.Globalization;
using MyERP.Modules.Finance.Contracts;
using MyERP.Shared.Export;

namespace MyERP.Modules.Reporting.Application;

/// <summary>
/// BI Cash &amp; Bank Report CSV text (interface 4.4.1.7.12, WU-FI-010b2, ADR-287, BR-BI-042). Column titles and row
/// types follow zh-Hant / zh-Hans / en (MASTER_PROMPT 9.1, same wording as layout.cashBook.*); dates stay ISO and
/// amounts invariant so the file reads the same in every locale. Every text cell from FI or MD is formula-safe.
/// Layout: header, one Opening row, every movement in FI order, one Closing row (period debit / credit totals).
/// </summary>
public static class CashBookCsv
{
    private static readonly string[] Hant =
    [
        "列類型", "日期", "過帳時間", "傳票", "來源模組", "來源類型", "來源 ID", "總帳科目", "借方", "貸方", "結餘",
        "資金帳戶", "本位幣"
    ];

    private static readonly string[] Hans =
    [
        "行类型", "日期", "过账时间", "凭证", "来源模块", "来源类型", "来源 ID", "总账科目", "借方", "贷方", "结余",
        "资金账户", "本位币"
    ];

    private static readonly string[] En =
    [
        "Row type", "Date", "Posted at", "Journal", "Source module", "Source type", "Source ID", "Ledger account",
        "Debit", "Credit", "Balance", "Fund account", "Base currency"
    ];

    public static IReadOnlyList<string> Headers(string language) => language switch
    {
        "zh-Hans" => Hans,
        "en" => En,
        _ => Hant
    };

    public static string HeaderLine(string language) =>
        string.Join(',', Headers(language).Select(CsvExportWriter.Cell));

    public static string OpeningLine(FinanceCashBookPage head, string language)
    {
        var inv = CultureInfo.InvariantCulture;
        var type = language switch { "zh-Hans" => "期初余额", "en" => "Opening balance", _ => "期初餘額" };
        return string.Join(',', type, head.From.ToString("yyyy-MM-dd", inv), "", "", "", "", "", "", "", "",
            head.Opening.ToString(inv), Account(head), CsvExportWriter.Cell(head.BaseCurrency));
    }

    public static string MovementLine(FinanceCashBookPage head, FinanceCashBookLine line, string language)
    {
        var inv = CultureInfo.InvariantCulture;
        var type = language switch { "zh-Hans" => "变动", "en" => "Movement", _ => "異動" };
        return string.Join(',', type, line.BusinessDate.ToString("yyyy-MM-dd", inv),
            line.PostedAt.ToString("yyyy-MM-ddTHH:mm:ss", inv), line.JournalId.ToString(inv),
            CsvExportWriter.Cell(line.SourceModule), CsvExportWriter.Cell(line.SourceType),
            line.SourceId.ToString(inv), CsvExportWriter.Cell(line.AccountCode), line.Debit.ToString(inv),
            line.Credit.ToString(inv), line.RunningBalance.ToString(inv), Account(head),
            CsvExportWriter.Cell(head.BaseCurrency));
    }

    /// <summary>Closing row carries the whole range's debit and credit totals next to the closing balance.</summary>
    public static string ClosingLine(FinanceCashBookPage head, string language)
    {
        var inv = CultureInfo.InvariantCulture;
        var type = language switch { "zh-Hans" => "期末余额", "en" => "Closing balance", _ => "期末餘額" };
        return string.Join(',', type, head.Through.ToString("yyyy-MM-dd", inv), "", "", "", "", "", "",
            head.Debits.ToString(inv), head.Credits.ToString(inv), head.Closing.ToString(inv), Account(head),
            CsvExportWriter.Cell(head.BaseCurrency));
    }

    private static string Account(FinanceCashBookPage head) => CsvExportWriter.Cell(head.FundAccountCode);
}
