using MyERP.Modules.Finance.Application;
using MyERP.Shared.Errors;

namespace MyERP.ArchitectureTests;

/// <summary>FI-AP-SETTLE-DRAFT-002/003/007 pure rules (WU-FI-006a3).</summary>
public sealed class PurchasePaymentSettlementDraftRulesTests
{
    private static readonly DateOnly Day = new(2026, 11, 30);

    [Fact]
    public void InvalidHeaderAndLinesReturnEveryFieldReason()
    {
        var input = new PurchasePaymentSettlementDraftInput(0, default,
            [new(0, 1m), new(5, 0m), new(5, 0.00001m), new(6, -1m)], new string('x', 501));
        var errors = Assert.Throws<RequestValidationException>(
            () => PurchasePaymentSettlementDraftService.Validate(input)).Errors;
        Assert.Equal(["paymentId", "businessDate", "remark", "lines[0].payableId", "lines[1].amount",
            "lines[2].payableId", "lines[2].amount", "lines[3].amount"], errors.Keys);
    }

    [Fact]
    public void EmptyOversizedAndOverflowingLineSetsAreRejected()
    {
        foreach (var lines in new[]
                 {
                     Array.Empty<PurchasePaymentSettlementLineInput>(),
                     Enumerable.Range(1, 1001).Select(i => new PurchasePaymentSettlementLineInput(i, 1m)).ToArray(),
                     [new(1, 999999999999999.9999m), new(2, 1m)],
                 })
        {
            var errors = Assert.Throws<RequestValidationException>(() =>
                PurchasePaymentSettlementDraftService.Validate(Valid() with { Lines = lines })).Errors;
            Assert.Equal(["lines"], errors.Keys);
        }
        Assert.Throws<RequestValidationException>(() =>
            PurchasePaymentSettlementDraftService.Validate(Valid() with { Lines = null }));
    }

    [Fact]
    public void ValidInputIsSortedByPayableAndRemarkTrimmed()
    {
        var saved = PurchasePaymentSettlementDraftService.Validate(Valid() with
        {
            Lines = [new(9, 1m), new(3, 2.5m), new(7, 999999999999.9999m)],
            Remark = "   ",
        });
        Assert.Equal([3L, 7L, 9L], saved.Lines!.Select(x => x.PayableId));
        Assert.Null(saved.Remark);
        Assert.Equal(1000, PurchasePaymentSettlementDraftService.Validate(Valid() with
        {
            Lines = Enumerable.Range(1, 1000).Select(i => new PurchasePaymentSettlementLineInput(i, 1m)).ToArray(),
        }).Lines!.Count);
    }

    [Fact]
    public void PaymentChecksDistinguishMissingMismatchAndInsufficient()
    {
        var payment = new PurchasePaymentSettlementPayment(1, "TWD", Day, 100m);
        Assert.Equal(PurchasePaymentSettlementErrors.PaymentNotPosted,
            PurchasePaymentSettlementDraftService.CheckPayment(null, "TWD", Day, 1m));
        Assert.Equal(PurchasePaymentSettlementErrors.PaymentMismatch,
            PurchasePaymentSettlementDraftService.CheckPayment(payment with { BaseCurrency = "USD" }, "TWD", Day, 1m));
        Assert.Equal(PurchasePaymentSettlementErrors.PaymentMismatch,
            PurchasePaymentSettlementDraftService.CheckPayment(payment, "TWD", Day.AddDays(-1), 1m));
        Assert.Equal(PurchasePaymentSettlementErrors.PaymentInsufficient,
            PurchasePaymentSettlementDraftService.CheckPayment(payment, "TWD", Day, 100.0001m));
        Assert.Null(PurchasePaymentSettlementDraftService.CheckPayment(payment, "TWD", Day, 100m));
    }

    [Fact]
    public void LineChecksReportEveryBadLineInPayableOrder()
    {
        var payables = new Dictionary<long, PurchasePaymentSettlementPayable>
        {
            [2] = new(2, 9, "TWD", 50m, Day),
            [3] = new(3, 1, "USD", 50m, Day),
            [4] = new(4, 1, "TWD", 50m, Day.AddDays(1)),
            [5] = new(5, 1, "TWD", 50m, Day),
            [6] = new(6, 1, "TWD", 50m, Day),
        };
        var errors = PurchasePaymentSettlementDraftService.CheckLines(1, "TWD", Day,
            [new(1, 1m), new(2, 1m), new(3, 1m), new(4, 1m), new(5, 50.0001m), new(6, 50m)], payables);
        Assert.Equal(
        [
            new PurchasePaymentSettlementLineError(1, 1, PurchasePaymentSettlementLineReasons.PayableNotFound),
            new PurchasePaymentSettlementLineError(2, 2, PurchasePaymentSettlementLineReasons.PayableMismatch),
            new PurchasePaymentSettlementLineError(3, 3, PurchasePaymentSettlementLineReasons.PayableMismatch),
            new PurchasePaymentSettlementLineError(4, 4, PurchasePaymentSettlementLineReasons.PayableAfterSettlement),
            new PurchasePaymentSettlementLineError(5, 5, PurchasePaymentSettlementLineReasons.ExceedsOpen),
        ], errors);
    }

    private static PurchasePaymentSettlementDraftInput Valid() => new(1, Day, [new(1, 10m)], null);
}
