using MyERP.Modules.Finance.Domain;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// Translated CSV header rows for the FI report exports (WU-BI-001b). The language is one of
/// <c>zh-Hant</c> (default), <c>zh-Hans</c> or <c>en</c>; column order matches
/// <see cref="ArApDetailAsOfRules.Export"/> and <see cref="OtherIncomeExpenseRules.Export"/>.
/// </summary>
public static class FiReportCsvHeaders
{
    private static readonly string[] ArApEn =
    [
        "Business date", "Posting time", "Partner ID", "Partner", "Principal ID", "Source module", "Source type",
        "Source ID", "Document reference", "Journal ID", "Base currency", "Document currency", "Original (base)",
        "Credit (base)", "Settled (base)", "Open (base)", "Allocation count"
    ];

    private static readonly string[] ArApHant =
    [
        "業務日期", "過帳時間", "往來對象 ID", "往來對象", "原始記錄 ID", "來源模組", "來源類型", "來源 ID", "單據參考",
        "傳票 ID", "本位幣", "單據幣別", "原始金額（本位幣）", "貸項（本位幣）", "已核銷（本位幣）", "未結（本位幣）", "分配筆數"
    ];

    private static readonly string[] ArApHans =
    [
        "业务日期", "过账时间", "往来对象 ID", "往来对象", "原始记录 ID", "来源模块", "来源类型", "来源 ID", "单据参考",
        "凭证 ID", "本位币", "单据币别", "原始金额（本位币）", "贷项（本位币）", "已核销（本位币）", "未结（本位币）", "分配笔数"
    ];

    private static readonly string[] OtherEn =
    [
        "Business date", "Posting time", "Kind", "Source ID", "Document reference", "Category ID", "Category",
        "Account code", "Account name", "Journal ID", "Base currency", "Gross (base)", "Signed (base)"
    ];

    private static readonly string[] OtherHant =
    [
        "業務日期", "過帳時間", "種類", "來源 ID", "單據參考", "類別 ID", "類別", "科目代碼", "科目名稱", "傳票 ID", "本位幣",
        "總額（本位幣）", "帶符號金額（本位幣）"
    ];

    private static readonly string[] OtherHans =
    [
        "业务日期", "过账时间", "种类", "来源 ID", "单据参考", "类别 ID", "类别", "科目代码", "科目名称", "凭证 ID", "本位币",
        "总额（本位币）", "带符号金额（本位币）"
    ];

    public static IReadOnlyList<string> ArAp(string language) => language switch
    {
        "en" => ArApEn,
        "zh-Hans" => ArApHans,
        _ => ArApHant
    };

    public static IReadOnlyList<string> OtherIncomeExpense(string language) => language switch
    {
        "en" => OtherEn,
        "zh-Hans" => OtherHans,
        _ => OtherHant
    };
}
