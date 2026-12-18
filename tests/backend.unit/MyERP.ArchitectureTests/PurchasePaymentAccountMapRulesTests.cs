using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Errors;

namespace MyERP.ArchitectureTests;

/// <summary>FI-PAY-MAP-U01～U05（WU-FI-006a4d，BR-FI-170，ADR-254）：採購付款科目映射維護的純規則。</summary>
public sealed class PurchasePaymentAccountMapRulesTests
{
    private static PurchasePaymentAccountMapping Saved() => new()
    {
        UnappliedPaymentAccountCode = "1191",
        PayableAccountCode = "2101"
    };

    [Fact]
    public void InputIsTrimmedAndKeptWhenValid()
    {
        // FI-PAY-MAP-U01
        PurchasePaymentAccountMapRules.Normalize(new PurchasePaymentAccountMapInput(3, " 1191", "1131\t"))
            .Should().Be(new PurchasePaymentAccountMapInput(3, "1191", "1131"));
    }

    [Fact]
    public void BlankTooLongAndNegativeVersionReportEveryField()
    {
        // FI-PAY-MAP-U02
        var act = () => PurchasePaymentAccountMapRules.Normalize(new PurchasePaymentAccountMapInput(-1, " ", new string('1', 31)));
        act.Should().Throw<RequestValidationException>().Which.Errors.Keys
            .Should().BeEquivalentTo(["version", "unappliedPaymentAccountCode", "payableAccountCode"]);
        var nulls = () => PurchasePaymentAccountMapRules.Normalize(new PurchasePaymentAccountMapInput(0, null, null));
        nulls.Should().Throw<RequestValidationException>().Which.Errors.Keys
            .Should().BeEquivalentTo(["unappliedPaymentAccountCode", "payableAccountCode"]);
        PurchasePaymentAccountMapRules.Normalize(new PurchasePaymentAccountMapInput(0, new string('2', 30), "1"))
            .UnappliedPaymentAccountCode.Should().HaveLength(PurchasePaymentAccountMapping.CodeMaxLength);
    }

    [Theory]
    [InlineData("1191", "2101", false)]
    [InlineData("1191", "1191", true)]
    [InlineData("ab12", "AB12", true)]
    [InlineData("1191", "11911", false)]
    public void SameCodeForBothAccountsIsCaseInsensitive(string unapplied, string payable, bool collide)
    {
        // FI-PAY-MAP-U03（ADR-251）：與 SQL 檢查一致（修剪後不分大小寫）；相同時付款核銷會借貸同一科目，應付永不減少。
        PurchasePaymentAccountMapRules.AccountsCollide(new PurchasePaymentAccountMapInput(0, unapplied, payable))
            .Should().Be(collide);
    }

    [Theory]
    [InlineData("1191", "2101", true)]
    [InlineData("1191", "2102", false)]
    [InlineData("1192", "2101", false)]
    [InlineData("1191", "2101 ", false)]
    public void SameAccountsComparesEveryCodeOrdinally(string unapplied, string payable, bool same)
    {
        // FI-PAY-MAP-U04：零變更（changed=false 不遞增版本）只在兩個代碼完全相同時成立；Normalize 已先修剪。
        PurchasePaymentAccountMapRules.SameAccounts(Saved(), new PurchasePaymentAccountMapInput(1, unapplied, payable))
            .Should().Be(same);
    }

    [Theory]
    [InlineData("2101", "2101", false)]
    [InlineData("2101", "2102", true)]
    [InlineData("ab1", "AB1", false)]
    [InlineData("2101", null, false)]
    public void PayableWarningOnlyWhenThePurchaseInvoiceMapNamesAnotherAccount(string payment, string? purchaseInvoice,
        bool warn)
    {
        // FI-PAY-MAP-U05（ADR-251）：與採購發票映射應付科目不同只警告不阻擋；採購映射未設定時不警告。
        PurchasePaymentAccountMapRules.PayableDiffers(payment, purchaseInvoice).Should().Be(warn);
    }
}
