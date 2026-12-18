using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MyERP.IntegrationTests;

/// <summary>
/// FI-AP-LIST-001～003（WU-FI-006b3，REQ_F4116.3.1／6.1）：採購付款與付款核銷列表 GET，經真實 HTTP／SQL／SYS 的端到端：
/// 付款建立 → 零步驟送審 Posted → 核銷建立 → 送審核准 Posted → 列表讀回的付款未核銷、應付未清、傳票與單據明細一致。
/// 篩選、排序、分頁、400 逐欄、軟刪除排除、VIEW 權限、公司隔離與 OpenAPI。
/// </summary>
public sealed partial class PurchasePaymentSettlementWorkflowHttpTests
{
    private const string PaymentRoot = "/api/v1/ap/purchase-payments";

    [Fact]
    public async Task FI_AP_LIST_001_EndToEndPaymentAndWriteOffListsMatchCommittedBalances()
    {
        // 正常／端到端：付款甲 500 過帳、付款乙 80 只存 Draft；核銷 350（應付 300→100、200→50）經一步流程送審核准 Posted；
        // 付款列表：甲 Posted 未核銷 150、傳票 > 0、供應商 S1、資金帳戶 BANK1；乙 Draft 未核銷與傳票皆 null；
        // unappliedOnly=true 只回甲；核銷列表：Posted、付款單號、總額 350、2 行、傳票＝SQL 核銷傳票；兩者與明細一致。
        var setup = await SetupAsync();
        var (approverId, approver) = await LoginWithIdAsync(setup.Company, Approver);
        await FlowAsync(setup, approverId);
        var posted = await PostPaymentAsync(setup, "LIST-E2E-A", 500m);
        var draft = await CreatePaymentDraftAsync(setup, "LIST-E2E-B", 80m, "2026-11-12");
        var big = await AddPayableAsync(setup, 300m);
        var small = await AddPayableAsync(setup, 200m);
        var writer = await LoginAsync(setup.Company, [.. Writer, "AP.PAYMENT.VIEW"]);
        var settlement = await CreateAsync(writer, posted, (big, 200m), (small, 150m));
        var instance = (await SubmitAsync(writer, settlement, 1, HttpStatusCode.OK)).GetProperty("approval")
            .GetProperty("instanceId").GetInt64();
        using (var approved = await approver.PostAsJsonAsync($"/api/v1/sys/approvals/{instance}/approve",
                   new { comment = "OK", version = 1 }, Ct))
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

        var payments = await ListAsync(writer, $"{PaymentRoot}?supplierId={setup.Supplier}&sort=amount");
        Assert.Equal(2, payments.GetProperty("totalCount").GetInt64());
        var rows = payments.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal([draft, posted], rows.Select(x => x.GetProperty("id").GetInt64()));
        var a = rows[1];
        Assert.Equal(("Posted", 500m, 150m, "S1", "BANK1", "LIST-E2E-A", "TWD"), (a.GetProperty("status").GetString(),
            a.GetProperty("amount").GetDecimal(), a.GetProperty("unappliedAmount").GetDecimal(),
            a.GetProperty("supplierCode").GetString(), a.GetProperty("bankAccountCode").GetString(),
            a.GetProperty("bankReference").GetString(), a.GetProperty("currency").GetString()));
        Assert.Equal(await SqlAsync<long>(
                $"SELECT gl_journal_id AS [Value] FROM dbo.ap_payment_source WHERE company_id={setup.Company} AND source_id={posted}"),
            a.GetProperty("journalId").GetInt64());
        var b = rows[0];
        Assert.Equal(("Draft", 1), (b.GetProperty("status").GetString(), b.GetProperty("version").GetInt32()));
        Assert.Equal(JsonValueKind.Null, b.GetProperty("unappliedAmount").ValueKind);
        Assert.Equal(JsonValueKind.Null, b.GetProperty("journalId").ValueKind);
        var detail = await ReadAsync(writer, settlement);
        Assert.Equal(detail.GetProperty("paymentUnappliedAmount").GetDecimal(), a.GetProperty("unappliedAmount").GetDecimal());

        var open = await ListAsync(writer, $"{PaymentRoot}?unappliedOnly=true");
        Assert.Equal([posted], open.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt64()));

        var settlements = await ListAsync(writer, $"{Root}?paymentId={posted}");
        var s = settlements.GetProperty("items").EnumerateArray().Single();
        Assert.Equal((settlement, "Posted", 350m, 2, a.GetProperty("documentNo").GetString(), "S1"),
            (s.GetProperty("id").GetInt64(), s.GetProperty("status").GetString(), s.GetProperty("totalAmount").GetDecimal(),
                s.GetProperty("lineCount").GetInt32(), s.GetProperty("paymentDocumentNo").GetString(),
                s.GetProperty("supplierCode").GetString()));
        Assert.Equal(await SqlAsync<long>(
                $"SELECT gl_journal_id AS [Value] FROM dbo.ap_payment_settlement WHERE company_id={setup.Company} AND source_id={settlement}"),
            s.GetProperty("journalId").GetInt64());
        Assert.Equal(detail.GetProperty("documentNo").GetString(), s.GetProperty("documentNo").GetString());
        Assert.Equal("150.0000", await SqlAsync<string>(
            $"SELECT CONVERT(varchar(40), SUM(open_base_amount)) AS [Value] FROM dbo.ap_posted_payable WHERE company_id={setup.Company}"));
    }

    [Fact]
    public async Task FI_AP_LIST_002_FiltersSortingPagingValidationAndSoftDelete()
    {
        // 篩選／排序／分頁／邊界：keyword 對單號或銀行參考；from/to 含當日；status；pageSize=1 第 2 頁；
        // 已軟刪除不列出；核銷依 status 與 keyword；400 逐欄列出 supplierId／bankAccountId／to／keyword，未知 status 400，
        // 核銷 paymentId／supplierId；不支援的排序 400。
        var setup = await SetupAsync();
        var posted = await PostPaymentAsync(setup, "FLT-POSTED", 500m);
        var d12 = await CreatePaymentDraftAsync(setup, "FLT-D12", 30m, "2026-11-12");
        var d20 = await CreatePaymentDraftAsync(setup, "FLT-D20", 40m, "2026-11-20");
        var gone = await CreatePaymentDraftAsync(setup, "FLT-GONE", 50m, "2026-11-15");
        using (var delete = await setup.Admin.DeleteAsync($"{PaymentRoot}/{gone}?version=1", Ct))
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var payable = await AddPayableAsync(setup, 300m);
        var writer = await LoginAsync(setup.Company, [.. Writer, "AP.PAYMENT.VIEW"]);
        var keep = await CreateAsync(writer, posted, (payable, 20m));
        var removed = await CreateAsync(writer, posted, (payable, 30m));
        using (var delete = await writer.DeleteAsync($"{Root}/{removed}?version=1", Ct))
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        static long[] Ids(JsonElement page) =>
            page.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt64()).ToArray();

        Assert.Equal([d20, d12, posted], Ids(await ListAsync(writer, PaymentRoot)));
        Assert.Equal([d20], Ids(await ListAsync(writer, $"{PaymentRoot}?keyword=flt-d20")));
        Assert.Equal([d12], Ids(await ListAsync(writer, $"{PaymentRoot}?from=2026-11-11&to=2026-11-12")));
        Assert.Equal([posted], Ids(await ListAsync(writer, $"{PaymentRoot}?status=Posted&bankAccountId={setup.Bank}")));
        var page2 = await ListAsync(writer, $"{PaymentRoot}?pageSize=1&page=2&sort=-amount");
        Assert.Equal(3L, page2.GetProperty("totalCount").GetInt64());
        Assert.Equal([d20], Ids(page2));
        var docNo = (await ListAsync(writer, $"{Root}")).GetProperty("items").EnumerateArray().Single()
            .GetProperty("documentNo").GetString()!;
        Assert.Equal([keep], Ids(await ListAsync(writer, $"{Root}?status=Draft&keyword={docNo}")));
        Assert.Empty(Ids(await ListAsync(writer, $"{Root}?status=Posted")));

        using (var bad = await writer.GetAsync(
                   $"{PaymentRoot}?supplierId=0&bankAccountId=-1&from=2026-11-30&to=2026-11-01&keyword={new string('k', 51)}", Ct))
        {
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
            var errors = (await bad.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors");
            foreach (var field in new[] { "supplierId", "bankAccountId", "to", "keyword" })
                Assert.True(errors.TryGetProperty(field, out _), field);
        }
        using (var bad = await writer.GetAsync($"{PaymentRoot}?status=Void", Ct))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using (var bad = await writer.GetAsync($"{Root}?status=Void", Ct))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using (var bad = await writer.GetAsync($"{Root}?paymentId=0&supplierId=-5", Ct))
        {
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
            var errors = (await bad.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors");
            Assert.True(errors.TryGetProperty("paymentId", out _));
            Assert.True(errors.TryGetProperty("supplierId", out _));
        }
        using (var bad = await writer.GetAsync($"{PaymentRoot}?sort=supplierName", Ct))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using (var bad = await writer.GetAsync($"{Root}?sort=remark", Ct))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task FI_AP_LIST_003_ListsNeedViewAuthorityAndOnlyShowTheCurrentCompany()
    {
        // 權限：匿名 401；無 AP.PAYMENT.VIEW 讀付款列表 403；無 AP.SETTLEMENT.VIEW 讀核銷列表 403；
        // 他公司使用者看不到本公司的付款與核銷（0 筆）；OpenAPI 公開兩個列表 GET。
        var setup = await SetupAsync();
        var payment = await PostPaymentAsync(setup, "AUTH-LIST", 500m);
        var payable = await AddPayableAsync(setup, 100m);
        var writer = await LoginAsync(setup.Company, Writer);
        await CreateAsync(writer, payment, (payable, 10m));
        var paymentOnly = await LoginAsync(setup.Company, ["AP.PAYMENT.VIEW"]);
        var other = await SetupAsync();
        var outsider = await LoginAsync(other.Company, [.. Writer, "AP.PAYMENT.VIEW"]);

        using (var anonymous = await factory.CreateClient().GetAsync(PaymentRoot, Ct))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using (var anonymous = await factory.CreateClient().GetAsync(Root, Ct))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await AssertProblemAsync(await writer.GetAsync(PaymentRoot, Ct), HttpStatusCode.Forbidden,
            "COMMON.PERMISSION.DENIED");
        await AssertProblemAsync(await paymentOnly.GetAsync(Root, Ct), HttpStatusCode.Forbidden,
            "COMMON.PERMISSION.DENIED");
        Assert.Equal(1, (await ListAsync(paymentOnly, PaymentRoot)).GetProperty("totalCount").GetInt64());
        Assert.Equal(0, (await ListAsync(outsider, PaymentRoot)).GetProperty("totalCount").GetInt64());
        Assert.Equal(0, (await ListAsync(outsider, Root)).GetProperty("totalCount").GetInt64());

        using var swagger = await factory.CreateClient().GetAsync("/openapi/v1.json", Ct);
        Assert.Equal(HttpStatusCode.OK, swagger.StatusCode);
        var paths = (await swagger.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("paths");
        Assert.True(paths.GetProperty(PaymentRoot).TryGetProperty("get", out _));
        Assert.True(paths.GetProperty(Root).TryGetProperty("get", out _));
    }

    [Fact]
    public async Task FI_AP_LIST_004_PaymentDetailShowsCommittedUnappliedAmountAndJournal()
    {
        // WU-FI-006c4（REQ_IO_A6.9.5）：付款明細 GET 與列表同源。Draft 的 unappliedAmount／journalId 皆 null；
        // 零步驟過帳後未核銷＝全額 500、傳票＝SQL ap_payment_source.gl_journal_id；核銷 200 零步驟過帳後明細未核銷 300，
        // 與列表同列及 SQL 一致；傳票不變。
        var setup = await SetupAsync();
        var draft = await CreatePaymentDraftAsync(setup, "DTL-DRAFT", 80m, "2026-11-12");
        var posted = await PostPaymentAsync(setup, "DTL-POSTED", 500m);
        var writer = await LoginAsync(setup.Company, [.. Writer, "AP.PAYMENT.VIEW"]);

        var draftDetail = await ReadPaymentAsync(writer, draft);
        Assert.Equal("Draft", draftDetail.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, draftDetail.GetProperty("unappliedAmount").ValueKind);
        Assert.Equal(JsonValueKind.Null, draftDetail.GetProperty("journalId").ValueKind);

        var journal = await SqlAsync<long>(
            $"SELECT gl_journal_id AS [Value] FROM dbo.ap_payment_source WHERE company_id={setup.Company} AND source_id={posted}");
        var detail = await ReadPaymentAsync(writer, posted);
        Assert.Equal(("Posted", 500m, journal), (detail.GetProperty("status").GetString(),
            detail.GetProperty("unappliedAmount").GetDecimal(), detail.GetProperty("journalId").GetInt64()));

        var payable = await AddPayableAsync(setup, 300m);
        var settlement = await CreateAsync(writer, posted, (payable, 200m));
        Assert.Equal("Posted", (await SubmitAsync(writer, settlement, 1, HttpStatusCode.OK))
            .GetProperty("status").GetString());
        var after = await ReadPaymentAsync(writer, posted);
        var row = (await ListAsync(writer, $"{PaymentRoot}?status=Posted")).GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("id").GetInt64() == posted);
        var sqlUnapplied = await SqlAsync<decimal>(
            $"SELECT unapplied_amount AS [Value] FROM dbo.ap_payment_source WHERE company_id={setup.Company} AND source_id={posted}");
        Assert.Equal((300m, 300m, 300m), (after.GetProperty("unappliedAmount").GetDecimal(),
            row.GetProperty("unappliedAmount").GetDecimal(), sqlUnapplied));
        Assert.Equal(journal, after.GetProperty("journalId").GetInt64());
    }

    private static async Task<JsonElement> ReadPaymentAsync(HttpClient client, long id)
    {
        using var response = await client.GetAsync($"{PaymentRoot}/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<JsonElement> ListAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    /// <summary>付款 Draft（不送審），回傳單據 ID。</summary>
    private static async Task<long> CreatePaymentDraftAsync(Setup setup, string reference, decimal amount,
        string businessDate)
    {
        using var response = await setup.Admin.PostAsJsonAsync(PaymentRoot, new
        {
            supplierId = setup.Supplier, bankAccountId = setup.Bank, bankReference = reference, businessDate, amount,
            remark = (string?)null
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
    }
}
