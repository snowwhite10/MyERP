using MyERP.Shared.Domain;

namespace MyERP.Modules.Finance.Domain;

/// <summary>
/// 採購付款與付款核銷的 FI 科目映射（gl_purchase_payment_account_map，WU-FI-006a4a，ADR-251，BR-FI-042／046）。
/// 一間公司一列；列的 <see cref="BusinessEntity.Version"/> 就是 GL <c>FI/PurchasePayment</c> 與 <c>FI/PaymentWriteOff</c>
/// 的映射版本，每次修改由 interceptor 遞增。不可刪除、版本不可回退、公司不可改（SQL 51030）。銀行貸方科目不在本表，
/// 由 MD 資金帳戶的對應科目提供（ADR-041）。科目代碼只存 MD 代碼，不建立跨模組外鍵。
/// </summary>
public sealed class PurchasePaymentAccountMapping : BusinessEntity
{
    public const int CodeMaxLength = 30;

    /// <summary>未核銷付款暫付科目：付款過帳借方、核銷過帳貸方（本位幣）。</summary>
    public string UnappliedPaymentAccountCode { get; set; } = "";

    /// <summary>應付帳款控制科目：核銷過帳借方（本位幣）。不得與暫付科目相同。</summary>
    public string PayableAccountCode { get; set; } = "";
}
