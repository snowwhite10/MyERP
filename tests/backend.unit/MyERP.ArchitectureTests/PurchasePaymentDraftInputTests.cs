using MyERP.Modules.Finance.Application;
using MyERP.Shared.Errors;

namespace MyERP.ArchitectureTests;

public sealed class PurchasePaymentDraftInputTests
{
    [Fact]
    public void InvalidDraftReturnsEveryFieldReason()
    {
        var input = new PurchasePaymentDraftInput(0, -1, " ", default, 0m, new string('x', 501));
        var errors = Assert.Throws<RequestValidationException>(() => PurchasePaymentDraftService.Validate(input)).Errors;
        Assert.Equal(["supplierId", "bankAccountId", "bankReference", "businessDate", "amount", "remark"],
            errors.Keys);
    }

    [Theory]
    [InlineData("0.00001")]
    [InlineData("1000000000000000")]
    [InlineData("-1")]
    public void InvalidPrecisionOrRangeIsRejected(string text)
    {
        var input = Valid() with { Amount = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture) };
        var errors = Assert.Throws<RequestValidationException>(() => PurchasePaymentDraftService.Validate(input)).Errors;
        Assert.Contains("amount", errors.Keys);
    }

    [Fact]
    public void MaximumAmountAndTrimmedReferenceAreAccepted()
    {
        var saved = PurchasePaymentDraftService.Validate(Valid() with
        {
            Amount = 999999999999999.9999m,
            BankReference = "  WD-2026-001  ",
            Remark = "  paid  "
        });
        Assert.Equal("WD-2026-001", saved.BankReference);
        Assert.Equal("paid", saved.Remark);
        Assert.Equal(999999999999999.9999m, saved.Amount);
    }

    private static PurchasePaymentDraftInput Valid() => new(1, 2, "WD-1", new DateOnly(2026, 2, 28), 10m, null);
}
