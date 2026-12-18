using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;

namespace MyERP.ArchitectureTests;

/// <summary>FI-AP-PAY-WO-012 pure rules of the payment write-off posting (WU-FI-006a4c, ADR-253).</summary>
public sealed class PurchasePaymentWriteOffPostingRulesTests
{
    private static readonly DateOnly Day = new(2026, 11, 30);

    private static PurchasePaymentSettlementDocument Document(decimal total = 300m, string currency = "TWD") => new()
    {
        Id = 7, CompanyId = 3, DocumentNo = "PS-1", SupplierId = 901, BusinessDate = Day, Currency = currency,
        PaymentId = 11, TotalAmount = total, Status = PurchasePaymentSettlementDocumentStatus.Approved
    };

    private static PurchasePaymentSettlementDocumentLine Line(int no, long payable, decimal amount) =>
        new() { LineNo = no, PayableId = payable, Amount = amount };

    [Fact]
    public void FingerprintCoversHeaderAndEveryLineButNotStatusOrRemark()
    {
        var lines = new[] { Line(1, 5, 100m), Line(2, 6, 200m) };
        var fingerprint = PurchasePaymentWriteOffFingerprint.Create(Document(), lines);
        Assert.Matches("^FI-PAYMENT-WRITEOFF-v1:[0-9a-f]{64}$", fingerprint);

        var restated = Document();
        restated.Status = PurchasePaymentSettlementDocumentStatus.Posted;
        restated.Remark = "note";
        Assert.Equal(fingerprint, PurchasePaymentWriteOffFingerprint.Create(restated, lines.Reverse()));
        Assert.NotEqual(fingerprint, PurchasePaymentWriteOffFingerprint.Create(Document(), [Line(1, 5, 100m), Line(2, 6, 200.0001m)]));
        Assert.NotEqual(fingerprint, PurchasePaymentWriteOffFingerprint.Create(Document(), [Line(1, 5, 100m), Line(2, 8, 200m)]));
        var otherPayment = Document();
        otherPayment.PaymentId = 12;
        Assert.NotEqual(fingerprint, PurchasePaymentWriteOffFingerprint.Create(otherPayment, lines));
    }

    [Fact]
    public void UsableNeedsBaseCurrencyOrderedPositiveLinesAndAMatchingTotal()
    {
        var lines = new List<PurchasePaymentSettlementDocumentLine> { Line(1, 5, 100m), Line(2, 6, 200m) };
        Assert.True(PurchasePaymentWriteOffPostingRules.IsUsable(Document(), lines, "TWD"));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsUsable(Document(), lines, "USD"));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsUsable(Document(), lines, null));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsUsable(Document(300.0001m), lines, "TWD"));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsUsable(Document(), [], "TWD"));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsUsable(Document(), [Line(1, 6, 100m), Line(2, 5, 200m)], "TWD"));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsUsable(Document(), [Line(1, 5, 100m), Line(3, 6, 200m)], "TWD"));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsUsable(Document(100m), [Line(1, 5, 100.00001m)], "TWD"));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsUsable(Document(0m), [Line(1, 5, 0m)], "TWD"));
        var unpaid = Document();
        unpaid.PaymentId = 0;
        Assert.False(PurchasePaymentWriteOffPostingRules.IsUsable(unpaid, lines, "TWD"));
    }

    [Fact]
    public void PaymentChecksMapToPostingCodesAndRejectAnotherSupplier()
    {
        var payment = new PurchasePaymentSettlementPayment(901, "TWD", Day, 500m);
        Assert.Null(PurchasePaymentWriteOffPostingRules.CheckPayment(payment, 901, "TWD", Day, 500m));
        Assert.Equal(PurchasePaymentWriteOffPostingErrors.PaymentInsufficient,
            PurchasePaymentWriteOffPostingRules.CheckPayment(payment, 901, "TWD", Day, 500.0001m));
        Assert.Equal(PurchasePaymentWriteOffPostingErrors.PaymentNotPosted,
            PurchasePaymentWriteOffPostingRules.CheckPayment(null, 901, "TWD", Day, 1m));
        Assert.Equal(PurchasePaymentWriteOffPostingErrors.PaymentMismatch,
            PurchasePaymentWriteOffPostingRules.CheckPayment(payment, 902, "TWD", Day, 1m));
        Assert.Equal(PurchasePaymentWriteOffPostingErrors.PaymentMismatch,
            PurchasePaymentWriteOffPostingRules.CheckPayment(payment, 901, "TWD", Day.AddDays(-1), 1m));
    }

    [Fact]
    public void CommandShapeIsCheckedBeforeAnyRead()
    {
        var fingerprint = PurchasePaymentWriteOffFingerprint.Prefix + new string('a', 64);
        Assert.True(PurchasePaymentWriteOffPostingRules.IsWellFormed(new(1, 2, 3, 1, fingerprint)));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsWellFormed(null));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsWellFormed(new(1, 2, 3, 0, fingerprint)));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsWellFormed(new(1, -2, 3, 1, fingerprint)));
        Assert.False(PurchasePaymentWriteOffPostingRules.IsWellFormed(new(1, 2, 3, 1, " " + fingerprint)));
    }
}
