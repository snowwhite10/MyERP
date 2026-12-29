using System.Net;
using System.Text.Json;

namespace MyERP.IntegrationTests;

/// <summary>BI-KPI-CNT-HTTP-001～002：SD 已核准訂單數與 INV 低庫存品項數卡的 HTTP（REQ_F4116.5.3–4）。</summary>
public sealed partial class DashboardFinanceHttpTests
{
    [Fact]
    public async Task BI_KPI_CNT_HTTP_001_CountCardsRequireBothGrantsAndRereadTheSavedSet()
    {
        using var http = factory.CreateClient();
        var company = await NewCompanyAsync();
        var other = await NewCompanyAsync();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        var (biOnlyId, biOnlyToken) = await CreateUserAsync(http);
        var (ownerOnlyId, ownerOnlyToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "BI.DASHBOARD.VIEW", "SAL.ORDER.VIEW", "INV.SAFETY_STOCK.VIEW");
        await GrantAsync(biOnlyId, company, "BI.DASHBOARD.VIEW");
        await GrantAsync(ownerOnlyId, company, "SAL.ORDER.VIEW", "INV.SAFETY_STOCK.VIEW");
        const string approved = "/api/v1/bi/dashboard/approved-orders?from=2026-12-01&through=2026-12-31";
        const string lowStock = "/api/v1/bi/dashboard/low-stock?asOf=2026-12-31";
        foreach (var path in new[] { approved, lowStock })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(path, Ct)).StatusCode);
            await AssertProblemAsync(await SendAsync(http, path, biOnlyToken, company), HttpStatusCode.Forbidden);
            await AssertProblemAsync(await SendAsync(http, path, ownerOnlyToken, company), HttpStatusCode.Forbidden);
            await AssertProblemAsync(await SendAsync(http, path, viewerToken, other), HttpStatusCode.Forbidden);
        }

        var approvedCard = await ReadAsync(http, approved, viewerToken, company);
        var lowCard = await ReadAsync(http, lowStock, viewerToken, company);
        Assert.Equal("approvedOrders", approvedCard.GetProperty("key").GetString());
        Assert.Equal("lowStock", lowCard.GetProperty("key").GetString());
        foreach (var card in new[] { approvedCard, lowCard })
        {
            Assert.Equal(JsonValueKind.Number, card.GetProperty("count").ValueKind);
            Assert.Equal(0, card.GetProperty("count").GetInt32());
            Assert.Equal(0, card.GetProperty("sourceCount").GetInt32());
            Assert.True(card.GetProperty("manifestId").GetInt64() > 0);
            Assert.False(card.TryGetProperty("amount", out _));
        }

        var approvedId = approvedCard.GetProperty("manifestId").GetInt64();
        var lowId = lowCard.GetProperty("manifestId").GetInt64();
        Assert.Equal(approvedCard.GetRawText(), (await ReadAsync(http, approved + $"&manifestId={approvedId}", viewerToken, company)).GetRawText());
        Assert.Equal(lowCard.GetRawText(), (await ReadAsync(http, lowStock + $"&manifestId={lowId}", viewerToken, company)).GetRawText());

        // 換區間或截至日重讀同一來源集：409；撤銷擁有模組權限：403
        await AssertProblemAsync(await SendAsync(http, approved.Replace("through=2026-12-31", "through=2026-12-30") + $"&manifestId={approvedId}",
            viewerToken, company), HttpStatusCode.Conflict);
        await AssertProblemAsync(await SendAsync(http, lowStock.Replace("asOf=2026-12-31", "asOf=2026-12-30") + $"&manifestId={lowId}",
            viewerToken, company), HttpStatusCode.Conflict);
        await GrantAsync(viewerId, company, "BI.DASHBOARD.VIEW");
        await AssertProblemAsync(await SendAsync(http, approved + $"&manifestId={approvedId}", viewerToken, company), HttpStatusCode.Forbidden);
        await AssertProblemAsync(await SendAsync(http, lowStock + $"&manifestId={lowId}", viewerToken, company), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task BI_KPI_CNT_HTTP_002_InvalidIntervalsAre400AndSwaggerListsTheCountRoutes()
    {
        using var http = factory.CreateClient();
        var company = await NewCompanyAsync();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "BI.DASHBOARD.VIEW", "SAL.ORDER.VIEW", "INV.SAFETY_STOCK.VIEW");
        foreach (var path in new[]
        {
            "/api/v1/bi/dashboard/approved-orders?from=2026-12-31&through=2026-12-01",
            "/api/v1/bi/dashboard/approved-orders?from=2026-01-01&through=2027-01-02",
            "/api/v1/bi/dashboard/approved-orders?through=2026-12-01",
            "/api/v1/bi/dashboard/low-stock",
        })
            await AssertProblemAsync(await SendAsync(http, path, viewerToken, company), HttpStatusCode.BadRequest);

        var swagger = await http.GetStringAsync("/openapi/v1.json", Ct);
        Assert.Contains("/api/v1/bi/dashboard/approved-orders", swagger, StringComparison.Ordinal);
        Assert.Contains("/api/v1/bi/dashboard/low-stock", swagger, StringComparison.Ordinal);
    }
}
