using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.System.Domain;

namespace MyERP.IntegrationTests;

public sealed partial class PurchasePaymentDraftHttpTests
{
    [Fact]
    public async Task FI_AP_CREDIT_014_017_AuthorizationAndInvalidShapeDoNotPersistDraft()
    {
        var (companyId, supplierId, _) = await SetupAsync();
        await using (var db = CreateCompanyContext(companyId))
        {
            db.Add(new NumberRule { CompanyId = companyId, DocumentType = "AP.CREDIT", Name = "Purchase credit",
                Prefix = "PC", DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4,
                ResetPeriod = NumberResetPeriod.Monthly });
            await db.SaveChangesAsync(Ct);
        }
        var writer = await LoginAsync(companyId, ["AP.CREDIT.CREATE", "AP.CREDIT.VIEW"]);
        var viewer = await LoginAsync(companyId, ["AP.CREDIT.VIEW"]);
        var body = new { supplierId, businessDate = "2026-12-14", totalAmount = "10.0000",
            lines = new[] { new { payableId = 1L, amount = "10.0000" } }, remark = "draft" };
        using var anonymous = await factory.CreateClient().PostAsJsonAsync("/api/v1/ap/purchase-credits", body, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var denied = await viewer.PostAsJsonAsync("/api/v1/ap/purchase-credits", body, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var malformed = await writer.PostAsJsonAsync("/api/v1/ap/purchase-credits",
            new { supplierId, businessDate = "2026-12-14", totalAmount = "0", lines = Array.Empty<object>(), remark = "draft" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Contains("totalAmount", await malformed.Content.ReadAsStringAsync(Ct));
        using var ineligible = await writer.PostAsJsonAsync("/api/v1/ap/purchase-credits", body, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, ineligible.StatusCode);
        Assert.Contains("lines[0].payableId", await ineligible.Content.ReadAsStringAsync(Ct));
        await using var check = database.CreateRawContext();
        Assert.Equal(0, await check.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.ap_purchase_credit_doc WHERE company_id = {0}", companyId).SingleAsync(Ct));
    }
}
