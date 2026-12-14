using MyERP.Modules.Finance.Application;
using MyERP.Shared.Errors;

namespace MyERP.ArchitectureTests;

public sealed class PurchaseCreditDraftInputTests
{
    [Fact]
    public void FI_AP_CREDIT_014_InvalidFieldsAreNamedAndWholeRequestIsRejected()
    {
        var input = new PurchaseCreditDraftInput(0, default, 0, new[]
        {
            new PurchaseCreditAllocation(1, 0), new PurchaseCreditAllocation(1, 1.00001m)
        }, new string('x', 501));
        var errors = Assert.Throws<RequestValidationException>(() => PurchaseCreditDraftService.Validate(input)).Errors;
        foreach (var field in new[] { "supplierId", "businessDate", "totalAmount", "lines[0].amount",
                     "lines[1].amount", "lines[1].payableId", "remark" })
            Assert.Contains(field, errors.Keys);
    }

    [Fact]
    public void FI_AP_CREDIT_014_ExactFourDecimalsAndThousandLinesAreAccepted()
    {
        var lines = Enumerable.Range(1, 1000).Select(i => new PurchaseCreditAllocation(i, 0.0001m)).ToArray();
        var clean = PurchaseCreditDraftService.Validate(new(1, new DateOnly(2026, 12, 14), 0.1000m, lines, " note "));
        Assert.Equal(1000, clean.Lines.Count);
        Assert.Equal("note", clean.Remark);
    }
}
