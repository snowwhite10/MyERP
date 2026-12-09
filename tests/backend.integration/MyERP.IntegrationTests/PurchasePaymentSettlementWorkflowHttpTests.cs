using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Domain;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Modules.System.Domain;
using MyERP.Modules.System.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

// 本檔原始 SQL 只由測試產生的數字 ID 組成，沒有外部輸入。
#pragma warning disable EF1002

namespace MyERP.IntegrationTests;

/// <summary>
/// FI-AP-SETTLE-WF-001～006（WU-FI-006b2，REQ_F4116.6.4／6.5，BR-FI-168/169、BR-FI-172）：付款核銷送審／撤回與 SYS
/// 最終審批同交易過帳，經真實 HTTP、真實 SQL、真實 SYS 審批引擎與授權。付款先經真實 API 零步驟過帳（未核銷＝金額），
/// 應付以已過帳列直接寫入。核准 → 借 2141 應付／貸 1191 暫付款、<c>ap_payment_settlement</c>＋逐行分配、付款未核銷與
/// 應付未清同減、單據 Posted；駁回 → Rejected 無帳務；零步驟送審即過帳；送審重驗 Draft 規則（逐行 422）；最終核准時
/// 餘額已被他單用去 → 過帳 422 逐行原因並整筆回滾；AP.SETTLEMENT.SUBMIT 分權、跨公司 404、雙送審只一筆成功。
/// </summary>
public sealed partial class PurchasePaymentSettlementWorkflowHttpTests(TestDatabase database) : IAsyncLifetime
{
    private const string Root = "/api/v1/ap/payment-settlements";
    private const string Password = "Strong pass 2026!";
    private static readonly DateOnly Nov5 = new(2026, 11, 5);
    private static readonly string[] Writer =
    [
        "AP.SETTLEMENT.VIEW", "AP.SETTLEMENT.CREATE", "AP.SETTLEMENT.EDIT", "AP.SETTLEMENT.DELETE",
        "AP.SETTLEMENT.SUBMIT",
    ];
    private static readonly string[] Approver = ["SYS.APPROVAL.VIEW", "SYS.APPROVAL.PROCESS"];
    private readonly List<HttpClient> clients = [];
    private ApiFactory factory = null!;
    private long nextSourceId = Random.Shared.NextInt64(10_000_000, 90_000_000);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() { factory = new ApiFactory(database); return ValueTask.CompletedTask; }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients) client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task FI_AP_SETTLE_WF_001_SubmitWithdrawAndFinalApprovalPostPartialWriteOff()
    {
        // 正常／狀態／部分核銷：一步流程送審 → Pending v2、無核銷列；Pending 不可修改、刪除、再送審（422）；舊版本撤回 409；
        // 撤回 → Draft v3、SYS 輪次 Cancelled；再送審 → 審批人核准 → 同一決定內過帳：Posted、借 2141／貸 1191 350、
        // 付款未核銷 500→150、應付 300→100、200→50（部分核銷）、現金帳不新增；已過帳不可撤回、送審或刪除（422）。
        var setup = await SetupAsync();
        var (approverId, approver) = await LoginWithIdAsync(setup.Company, Approver);
        await FlowAsync(setup, approverId);
        var payment = await PostPaymentAsync(setup, "SET-WF-1", 500m);
        var big = await AddPayableAsync(setup, 300m);
        var small = await AddPayableAsync(setup, 200m);
        var writer = await LoginAsync(setup.Company, Writer);
        var id = await CreateAsync(writer, payment, (big, 200m), (small, 150m));

        var submitted = await SubmitAsync(writer, id, 1, HttpStatusCode.OK);
        Assert.Equal(("Pending", 2, "Pending"), (submitted.GetProperty("status").GetString(),
            submitted.GetProperty("version").GetInt32(), submitted.GetProperty("approval").GetProperty("status").GetString()));
        Assert.Equal(JsonValueKind.Null, submitted.GetProperty("posting").ValueKind);
        Assert.Equal("Pending|2|0", await RowAsync(id));
        Assert.Equal(0, await SettlementCountAsync(setup.Company));
        await AssertProblemAsync(await writer.PutAsJsonAsync($"{Root}/{id}", Update(2, payment, (big, 10m)), Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PAYMENT_SETTLEMENT.INVALID_STATUS");
        await AssertProblemAsync(await writer.DeleteAsync($"{Root}/{id}?version=2", Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PAYMENT_SETTLEMENT.INVALID_STATUS");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 2 }, Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PAYMENT_SETTLEMENT.INVALID_STATUS");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{id}/withdraw", new { version = 1 }, Ct),
            HttpStatusCode.Conflict, "COMMON.CONCURRENCY.CONFLICT");

        using (var withdrawn = await writer.PostAsJsonAsync($"{Root}/{id}/withdraw", new { version = 2 }, Ct))
        {
            Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
            var body = await withdrawn.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal(("Draft", 3, "Cancelled"), (body.GetProperty("status").GetString(),
                body.GetProperty("version").GetInt32(), body.GetProperty("approval").GetProperty("status").GetString()));
        }
        var again = await SubmitAsync(writer, id, 3, HttpStatusCode.OK);
        var instance = again.GetProperty("approval").GetProperty("instanceId").GetInt64();

        using (var approved = await approver.PostAsJsonAsync($"/api/v1/sys/approvals/{instance}/approve",
                   new { comment = "OK", version = 1 }, Ct))
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

        var detail = await ReadAsync(writer, id);
        Assert.Equal("Posted", detail.GetProperty("status").GetString());
        Assert.Equal(150m, detail.GetProperty("paymentUnappliedAmount").GetDecimal());
        Assert.Equal([100m, 50m], detail.GetProperty("lines").EnumerateArray()
            .OrderBy(x => x.GetProperty("payableId").GetInt64() == big ? 0 : 1)
            .Select(x => x.GetProperty("payableOpenAmount").GetDecimal()));
        Assert.Equal("2141:350.0000:0.0000|1191:0.0000:350.0000", await SqlAsync<string>(
            $"SELECT STRING_AGG(CONCAT(l.account_code,':',l.debit,':',l.credit),'|') WITHIN GROUP (ORDER BY l.sequence) AS [Value] FROM dbo.gl_journal_line l JOIN dbo.ap_payment_settlement s ON s.gl_journal_id = l.journal_id WHERE s.company_id={setup.Company} AND s.source_id={id}"));
        Assert.Equal("150.0000", await SqlAsync<string>(
            $"SELECT CONVERT(varchar(40), unapplied_amount) AS [Value] FROM dbo.ap_payment_source WHERE company_id={setup.Company} AND source_id={payment}"));
        Assert.Equal($"{big}:200.0000|{small}:150.0000", await SqlAsync<string>(
            $"SELECT STRING_AGG(CONCAT(payable_id,':',amount),'|') WITHIN GROUP (ORDER BY payable_id) AS [Value] FROM dbo.ap_payment_allocation WHERE company_id={setup.Company}"));
        Assert.Equal(1, await SqlAsync<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.fi_cash_book_line WHERE company_id={setup.Company}"));
        var version = detail.GetProperty("version").GetInt32();
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{id}/withdraw", new { version }, Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PAYMENT_SETTLEMENT.INVALID_STATUS");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{id}/submit", new { version }, Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PAYMENT_SETTLEMENT.INVALID_STATUS");
        await AssertProblemAsync(await writer.DeleteAsync($"{Root}/{id}?version={version}", Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PAYMENT_SETTLEMENT.INVALID_STATUS");
    }

    [Fact]
    public async Task FI_AP_SETTLE_WF_002_RejectionReturnsTheWriteOffForEditingWithoutBalanceChanges()
    {
        // 駁回（REQ_F4116.6.5）：SYS 駁回 → Rejected v3、無核銷列與分配、付款與應付餘額不變；修改回 Draft 後可再送審。
        var setup = await SetupAsync();
        var (approverId, approver) = await LoginWithIdAsync(setup.Company, Approver);
        await FlowAsync(setup, approverId);
        var payment = await PostPaymentAsync(setup, "SET-WF-R", 500m);
        var payable = await AddPayableAsync(setup, 300m);
        var writer = await LoginAsync(setup.Company, Writer);
        var id = await CreateAsync(writer, payment, (payable, 120m));
        var before = await SnapshotAsync(setup.Company);
        var instance = (await SubmitAsync(writer, id, 1, HttpStatusCode.OK)).GetProperty("approval")
            .GetProperty("instanceId").GetInt64();

        using (var rejected = await approver.PostAsJsonAsync($"/api/v1/sys/approvals/{instance}/reject",
                   new { comment = "金額有誤", version = 1 }, Ct))
            Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);

        var detail = await ReadAsync(writer, id);
        Assert.Equal(("Rejected", 3), (detail.GetProperty("status").GetString(), detail.GetProperty("version").GetInt32()));
        Assert.Equal(before, await SnapshotAsync(setup.Company));
        using var edited = await writer.PutAsJsonAsync($"{Root}/{id}", Update(3, payment, (payable, 80m)), Ct);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var draft = await edited.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Draft", draft.GetProperty("status").GetString());
        var resubmitted = await SubmitAsync(writer, id, draft.GetProperty("version").GetInt32(), HttpStatusCode.OK);
        Assert.Equal("Pending", resubmitted.GetProperty("status").GetString());
        Assert.Equal(80m, await SqlAsync<decimal>(
            $"SELECT TOP 1 amount AS [Value] FROM dbo.sys_approval_instance WHERE company_id={setup.Company} AND document_type='AP.SETTLEMENT' AND document_id={id} ORDER BY id DESC"));
    }

    [Fact]
    public async Task FI_AP_SETTLE_WF_003_ZeroStepPostsDuringSubmitAndStaleDraftIsRejectedPerLine()
    {
        // 零步驟／送審重驗：沒有 AP.SETTLEMENT 流程 → 送審回應即 Posted 並含過帳結果（總額、付款未核銷、分配）；
        // 另一張同應付的 Draft（Draft 不保留餘額）送審時應付已結清 → 422 FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID，
        // lineErrors 指明第 1 行 EXCEEDS_OPEN；單據仍 Draft v1、無 SYS 輪次、餘額不變。
        var setup = await SetupAsync();
        var payment = await PostPaymentAsync(setup, "SET-WF-ZERO", 500m);
        var payable = await AddPayableAsync(setup, 200m);
        var writer = await LoginAsync(setup.Company, Writer);
        var first = await CreateAsync(writer, payment, (payable, 200m));
        var stale = await CreateAsync(writer, payment, (payable, 200m));

        var result = await SubmitAsync(writer, first, 1, HttpStatusCode.OK);
        Assert.Equal(("Posted", "Approved"), (result.GetProperty("status").GetString(),
            result.GetProperty("approval").GetProperty("status").GetString()));
        var posting = result.GetProperty("posting");
        Assert.Equal((200m, 300m), (posting.GetProperty("totalAmount").GetDecimal(),
            posting.GetProperty("paymentUnappliedAmount").GetDecimal()));
        var allocation = posting.GetProperty("allocations").EnumerateArray().Single();
        Assert.Equal((payable, 200m, 0m), (allocation.GetProperty("payableId").GetInt64(),
            allocation.GetProperty("amount").GetDecimal(), allocation.GetProperty("payableOpenBaseAmount").GetDecimal()));
        Assert.True(posting.GetProperty("journalId").GetInt64() > 0);
        Assert.Equal(1, await SettlementCountAsync(setup.Company));

        var before = await SnapshotAsync(setup.Company);
        using (var response = await writer.PostAsJsonAsync($"{Root}/{stale}/submit", new { version = 1 }, Ct))
        {
            var body = await AssertProblemBodyAsync(response, HttpStatusCode.UnprocessableEntity,
                "FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID");
            var error = body.GetProperty("lineErrors").EnumerateArray().Single();
            Assert.Equal((1, payable, "FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN"), (error.GetProperty("line").GetInt32(),
                error.GetProperty("payableId").GetInt64(), error.GetProperty("reason").GetString()));
        }
        Assert.Equal("Draft|1|0", await RowAsync(stale));
        Assert.Equal(0, await InstanceCountAsync(setup.Company, stale));
        Assert.Equal(before, await SnapshotAsync(setup.Company));
    }

    [Fact]
    public async Task FI_AP_SETTLE_WF_004_FinalApprovalOverAllocationRollsBackTheDecisionWithLineReasons()
    {
        // 超額（最終核准時重驗）：兩張 Pending 核銷都分配同一應付 150（應付 200）；先核准甲 → Posted、應付剩 50；
        // 再核准乙 → 422 FI.PAYMENT_WRITEOFF_POSTING.ALLOCATION_INVALID，lineErrors 第 1 行 EXCEEDS_OPEN；
        // 乙仍 Pending、SYS 輪次仍 Pending（整個決定回滾）、餘額不變；乙可撤回為 Draft。
        var setup = await SetupAsync();
        var (approverId, approver) = await LoginWithIdAsync(setup.Company, Approver);
        await FlowAsync(setup, approverId);
        var payment = await PostPaymentAsync(setup, "SET-WF-OVER", 500m);
        var payable = await AddPayableAsync(setup, 200m);
        var writer = await LoginAsync(setup.Company, Writer);
        var a = await CreateAsync(writer, payment, (payable, 150m));
        var b = await CreateAsync(writer, payment, (payable, 150m));
        var instanceA = (await SubmitAsync(writer, a, 1, HttpStatusCode.OK)).GetProperty("approval")
            .GetProperty("instanceId").GetInt64();
        var instanceB = (await SubmitAsync(writer, b, 1, HttpStatusCode.OK)).GetProperty("approval")
            .GetProperty("instanceId").GetInt64();

        using (var approved = await approver.PostAsJsonAsync($"/api/v1/sys/approvals/{instanceA}/approve",
                   new { comment = "OK", version = 1 }, Ct))
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var before = await SnapshotAsync(setup.Company);

        using (var response = await approver.PostAsJsonAsync($"/api/v1/sys/approvals/{instanceB}/approve",
                   new { comment = "OK", version = 1 }, Ct))
        {
            var body = await AssertProblemBodyAsync(response, HttpStatusCode.UnprocessableEntity,
                "FI.PAYMENT_WRITEOFF_POSTING.ALLOCATION_INVALID");
            var error = body.GetProperty("lineErrors").EnumerateArray().Single();
            Assert.Equal((1, payable, "FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN"), (error.GetProperty("line").GetInt32(),
                error.GetProperty("payableId").GetInt64(), error.GetProperty("reason").GetString()));
        }
        Assert.Equal("Pending|2|0", await RowAsync(b));
        Assert.Equal("Pending", await SqlAsync<string>(
            $"SELECT status AS [Value] FROM dbo.sys_approval_instance WHERE id={instanceB}"));
        Assert.Equal(before, await SnapshotAsync(setup.Company));

        using var withdrawn = await writer.PostAsJsonAsync($"{Root}/{b}/withdraw", new { version = 2 }, Ct);
        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        Assert.Equal("Draft|3|0", await RowAsync(b));
    }

    [Fact]
    public async Task FI_AP_SETTLE_WF_005_SubmitAndWithdrawNeedSubmitAuthorityInTheCurrentCompany()
    {
        // 權限：匿名 401；只有 VIEW／CREATE／EDIT 的使用者送審與撤回 403；他公司 404；不存在 404；已刪除 404；
        // 版本 0 409；全部不改單據、不建 SYS 輪次。Swagger 公開 submit／withdraw。
        var setup = await SetupAsync();
        var payment = await PostPaymentAsync(setup, "SET-WF-AUTH", 500m);
        var payable = await AddPayableAsync(setup, 200m);
        var writer = await LoginAsync(setup.Company, Writer);
        var editor = await LoginAsync(setup.Company, ["AP.SETTLEMENT.VIEW", "AP.SETTLEMENT.CREATE", "AP.SETTLEMENT.EDIT"]);
        var other = await SetupAsync();
        var outsider = await LoginAsync(other.Company, Writer);
        var id = await CreateAsync(writer, payment, (payable, 50m));

        using (var anonymous = await factory.CreateClient().PostAsJsonAsync($"{Root}/{id}/submit", new { version = 1 }, Ct))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await AssertProblemAsync(await editor.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 1 }, Ct),
            HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
        await AssertProblemAsync(await editor.PostAsJsonAsync($"{Root}/{id}/withdraw", new { version = 1 }, Ct),
            HttpStatusCode.Forbidden, "COMMON.PERMISSION.DENIED");
        await AssertProblemAsync(await outsider.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 1 }, Ct),
            HttpStatusCode.NotFound, "FI.PAYMENT_SETTLEMENT.NOT_FOUND");
        await AssertProblemAsync(await outsider.PostAsJsonAsync($"{Root}/{id}/withdraw", new { version = 1 }, Ct),
            HttpStatusCode.NotFound, "FI.PAYMENT_SETTLEMENT.NOT_FOUND");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{long.MaxValue}/submit", new { version = 1 }, Ct),
            HttpStatusCode.NotFound, "FI.PAYMENT_SETTLEMENT.NOT_FOUND");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 0 }, Ct),
            HttpStatusCode.Conflict, "COMMON.CONCURRENCY.CONFLICT");
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{id}/withdraw", new { version = 1 }, Ct),
            HttpStatusCode.UnprocessableEntity, "FI.PAYMENT_SETTLEMENT.INVALID_STATUS");
        Assert.Equal("Draft|1|0", await RowAsync(id));
        Assert.Equal(0, await InstanceCountAsync(setup.Company, id));

        var deleted = await CreateAsync(writer, payment, (payable, 60m));
        using (var delete = await writer.DeleteAsync($"{Root}/{deleted}?version=1", Ct))
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        await AssertProblemAsync(await writer.PostAsJsonAsync($"{Root}/{deleted}/submit", new { version = 1 }, Ct),
            HttpStatusCode.NotFound, "FI.PAYMENT_SETTLEMENT.NOT_FOUND");

        using var swagger = await factory.CreateClient().GetAsync("/openapi/v1.json", Ct);
        Assert.Equal(HttpStatusCode.OK, swagger.StatusCode);
        var paths = (await swagger.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("paths");
        Assert.True(paths.GetProperty(Root + "/{id}/submit").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty(Root + "/{id}/withdraw").TryGetProperty("post", out _));
    }

    [Fact]
    public async Task FI_AP_SETTLE_WF_006_ConcurrentSubmitsOfTheSameVersionPostOnlyOnce()
    {
        // 衝突：零步驟下兩個同版本送審同時到達 → 一個 200 Posted，另一個 409；只有一筆核銷列、一組分配、一個 SYS 輪次，
        // 付款未核銷只減一次。
        var setup = await SetupAsync();
        var payment = await PostPaymentAsync(setup, "SET-WF-RACE", 500m);
        var payable = await AddPayableAsync(setup, 300m);
        var writer = await LoginAsync(setup.Company, Writer);
        var id = await CreateAsync(writer, payment, (payable, 100m));

        var responses = await Task.WhenAll(
            writer.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 1 }, Ct),
            writer.PostAsJsonAsync($"{Root}/{id}/submit", new { version = 1 }, Ct));
        try
        {
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict],
                responses.Select(x => x.StatusCode).OrderBy(x => (int)x).ToArray());
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }
        Assert.Equal(1, await SettlementCountAsync(setup.Company));
        Assert.Equal(1, await SqlAsync<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_allocation WHERE company_id={setup.Company}"));
        Assert.Equal(1, await InstanceCountAsync(setup.Company, id));
        Assert.Equal(400m, await SqlAsync<decimal>(
            $"SELECT unapplied_amount AS [Value] FROM dbo.ap_payment_source WHERE company_id={setup.Company} AND source_id={payment}"));
    }

    private sealed record Setup(long Company, long Supplier, long Bank, long Period, HttpClient Admin);

    private static object Update(int version, long paymentId, params (long PayableId, decimal Amount)[] lines) => new
    {
        version, paymentId, businessDate = "2026-11-25", remark = (string?)null,
        lines = lines.Select(x => new { payableId = x.PayableId, amount = x.Amount }).ToArray(),
    };

    private static async Task<long> CreateAsync(HttpClient client, long paymentId,
        params (long PayableId, decimal Amount)[] lines)
    {
        using var response = await client.PostAsJsonAsync(Root, new
        {
            paymentId, businessDate = "2026-11-20", remark = "核銷",
            lines = lines.Select(x => new { payableId = x.PayableId, amount = x.Amount }).ToArray(),
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
    }

    private static async Task<JsonElement> SubmitAsync(HttpClient client, long id, int version, HttpStatusCode expected)
    {
        using var response = await client.PostAsJsonAsync($"{Root}/{id}/submit", new { version }, Ct);
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<JsonElement> ReadAsync(HttpClient client, long id)
    {
        using var response = await client.GetAsync($"{Root}/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        using (response) await AssertProblemBodyAsync(response, status, code);
    }

    private static async Task<JsonElement> AssertProblemBodyAsync(HttpResponseMessage response, HttpStatusCode status,
        string code)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(code, body.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("traceId").GetString()));
        return body;
    }

    private Task<string> RowAsync(long id) => SqlAsync<string>(
        $"SELECT CONCAT(status,'|',version,'|',CAST(is_deleted AS int)) AS [Value] FROM dbo.ap_payment_settlement_doc WHERE id={id}");

    private Task<int> SettlementCountAsync(long companyId) => SqlAsync<int>(
        $"SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_settlement WHERE company_id={companyId}");

    private Task<int> InstanceCountAsync(long companyId, long id) => SqlAsync<int>(
        $"SELECT COUNT(*) AS [Value] FROM dbo.sys_approval_instance WHERE company_id={companyId} AND document_type='AP.SETTLEMENT' AND document_id={id}");

    /// <summary>GL 傳票／行數、付款未核銷、應付未清、核銷列、分配列與現金帳列。</summary>
    private Task<string> SnapshotAsync(long companyId) => SqlAsync<string>(
        "SELECT CONCAT(" +
        $"(SELECT COUNT(*) FROM dbo.gl_journal WHERE company_id = {companyId}), '|', " +
        $"(SELECT COUNT(*) FROM dbo.gl_journal_line WHERE company_id = {companyId}), '|', " +
        $"(SELECT SUM(unapplied_amount) FROM dbo.ap_payment_source WHERE company_id = {companyId}), '|', " +
        $"(SELECT SUM(open_base_amount) FROM dbo.ap_posted_payable WHERE company_id = {companyId}), '|', " +
        $"(SELECT COUNT(*) FROM dbo.ap_payment_settlement WHERE company_id = {companyId}), '|', " +
        $"(SELECT COUNT(*) FROM dbo.ap_payment_allocation WHERE company_id = {companyId}), '|', " +
        $"(SELECT COUNT(*) FROM dbo.fi_cash_book_line WHERE company_id = {companyId})) AS [Value]");

    private async Task<T> SqlAsync<T>(string sql)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQueryRaw<T>(sql).SingleAsync(Ct);
    }

    /// <summary>
    /// 公司＋本位幣 TWD、AP.PAYMENT／AP.SETTLEMENT 單號規則與已核准供應商直接寫入；其餘經 API：MD 科目（1102 銀行、
    /// 1191 暫付款、2141 應付）、資金帳戶 BANK1（TWD→1102）、2026-11 GL 開放期間及付款科目映射 1191／2141。
    /// </summary>
    private async Task<Setup> SetupAsync()
    {
        long companyId;
        await using (var scope = factory.Services.CreateAsyncScope())
            companyId = (await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateCompanyAsync(
                "SW" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), "Payment write-off workflow", Ct)).Id;
        long twdId, supplierId;
        await using (var db = CreateCompanyContext(companyId))
        {
            var twd = new Currency { CompanyId = companyId, Code = "TWD", Name = "Taiwan dollar", DecimalPlaces = 0, IsBase = true };
            var supplier = new Supplier { CompanyId = companyId, Code = "S1", Name = "Supplier",
                ReviewStatus = PartnerReviewStatus.Approved };
            db.AddRange(twd, supplier);
            foreach (var (type, prefix) in new[] { ("AP.PAYMENT", "PY"), ("AP.SETTLEMENT", "PS") })
                db.Add(new NumberRule
                {
                    CompanyId = companyId, DocumentType = type, Name = type, Prefix = prefix,
                    DateFormat = NumberDateFormat.YearMonth, SequenceLength = 4, ResetPeriod = NumberResetPeriod.Monthly,
                });
            await db.SaveChangesAsync(Ct);
            (twdId, supplierId) = (twd.Id, supplier.Id);
        }

        var admin = await LoginAsync(companyId, [], fullAccess: true);
        var accounts = new Dictionary<string, long>(StringComparer.Ordinal);
        async Task AccountAsync(string code, string name, string? parent, string? type)
        {
            using var response = await admin.PostAsJsonAsync("/api/v1/md/accounts", new
            {
                code, name, parentId = parent is null ? (long?)null : accounts[parent], accountType = type
            }, Ct);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            accounts[code] = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        }
        await AccountAsync("1", "Assets", null, "Asset");
        await AccountAsync("1102", "Bank", "1", null);
        await AccountAsync("1191", "Prepayment clearing", "1", null);
        await AccountAsync("2", "Liabilities", null, "Liability");
        await AccountAsync("2141", "Accounts payable", "2", null);
        long bank;
        using (var response = await admin.PostAsJsonAsync("/api/v1/md/fund-accounts", new
               {
                   code = "BANK1", name = "Mega TWD", currencyId = twdId, fundType = "Bank", bankName = "Mega",
                   bankAccountNo = "BANK1", ledgerAccountId = accounts["1102"]
               }, Ct))
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            bank = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        }
        long period;
        using (var response = await admin.PostAsJsonAsync("/api/v1/gl/periods",
                   new { startDate = "2026-11-01", endDate = "2026-11-30" }, Ct))
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            period = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("period")
                .GetProperty("id").GetInt64();
        }
        using (var map = await admin.PutAsJsonAsync("/api/v1/gl/purchase-payment-account-map",
                   new { version = 0, unappliedPaymentAccountCode = "1191", payableAccountCode = "2141" }, Ct))
            Assert.Equal(HttpStatusCode.OK, map.StatusCode);
        return new Setup(companyId, supplierId, bank, period, admin);
    }

    /// <summary>付款經真實 API 建立並零步驟送審過帳（Posted、未核銷＝金額）；回傳付款單據 ID。</summary>
    private static async Task<long> PostPaymentAsync(Setup setup, string reference, decimal amount)
    {
        long id;
        using (var response = await setup.Admin.PostAsJsonAsync("/api/v1/ap/purchase-payments", new
               {
                   supplierId = setup.Supplier, bankAccountId = setup.Bank, bankReference = reference,
                   businessDate = "2026-11-10", amount, remark = (string?)null
               }, Ct))
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            id = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        }
        using var submit = await setup.Admin.PostAsJsonAsync($"/api/v1/ap/purchase-payments/{id}/submit",
            new { version = 1 }, Ct);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        Assert.Equal("Posted", (await submit.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString());
        return id;
    }

    /// <summary>已過帳應付（測試直接寫入採購來源、空傳票與應付列；本位幣 TWD、11/5 過帳）。</summary>
    private async Task<long> AddPayableAsync(Setup setup, decimal amount)
    {
        await using var db = CreateCompanyContext(setup.Company);
        var sourceId = Interlocked.Increment(ref nextSourceId);
        var key = new GlSourceKey { CompanyId = setup.Company, SourceModule = "AP", SourceType = "PurchaseInvoice",
            SourceId = sourceId, SourceVersion = 1, Fingerprint = $"test-PurchaseInvoice-{sourceId}" };
        db.Add(key);
        await db.SaveChangesAsync(Ct);
        var journal = new GlJournal { CompanyId = setup.Company, PeriodId = setup.Period, SourceKeyId = key.Id,
            BusinessDate = Nov5, BaseCurrency = "TWD", TotalDebit = amount, TotalCredit = amount };
        db.Add(journal);
        await db.SaveChangesAsync(Ct);
        var source = new PurchaseSource { CompanyId = setup.Company, SupplierId = setup.Supplier,
            SourceType = PurchaseSourceType.PurchaseInvoice, SourceId = sourceId, SourceVersion = 1,
            Fingerprint = "test-purchase", GlJournalId = journal.Id, BusinessDate = Nov5, Currency = "TWD",
            BaseCurrency = "TWD", ExchangeRate = 1m, NetAmount = amount, TaxAmount = 0m, GrossAmount = amount,
            BaseNetAmount = amount, BaseTaxAmount = 0m, BaseGrossAmount = amount };
        db.Add(source);
        await db.SaveChangesAsync(Ct);
        var payable = new PostedPayable { CompanyId = setup.Company, SupplierId = setup.Supplier,
            PurchaseSourceId = source.Id, PostingDate = Nov5, Currency = "TWD", BaseCurrency = "TWD",
            OriginalAmount = amount, OpenAmount = amount, OriginalBaseAmount = amount, OpenBaseAmount = amount };
        db.Add(payable);
        await db.SaveChangesAsync(Ct);
        return payable.Id;
    }

    /// <summary>Test-only setup context: stamps audit columns but writes no sys_audit_log rows.</summary>
    private MyErpDbContext CreateCompanyContext(long companyId)
    {
        var company = new FixedCompany(companyId);
        var stamper = new AuditStamper(new FixedClock(new DateTime(2026, 11, 9)), new FixedUser(7), company);
        return new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString)
                .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new SystemOrganizationDbModel(), new CurrencyDbModel(), new FundSetupDbModel(),
                new SupplierDbModel(), new SupplierCategoryDbModel(), new AccountDbModel(),
                new GlPeriodDbModel(), new GlJournalDbModel(), new PurchaseSourceDbModel(),
                new PurchasePaymentDbModel(), new PurchasePaymentDocumentDbModel()], company);
    }

    private static async Task FlowAsync(Setup setup, long approverId)
    {
        using var response = await setup.Admin.PostAsJsonAsync("/api/v1/sys/approval-flows", new
        {
            documentType = "AP.SETTLEMENT", name = "Payment write-off", allowSelfApproval = false,
            steps = new object[] { new { name = "Finance manager", approverType = "User", userId = approverId } }
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<HttpClient> LoginAsync(long companyId, string[] permissions, bool fullAccess = false) =>
        (await LoginWithIdAsync(companyId, permissions, fullAccess)).Client;

    private async Task<(long UserId, HttpClient Client)> LoginWithIdAsync(long companyId, string[] permissions,
        bool fullAccess = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var roles = services.GetRequiredService<RoleService>();
        var role = await roles.CreateAsync(new RoleInput("R" + Guid.NewGuid().ToString("N")[..12],
            "Payment write-off workflow role", null, DataScope.Company, fullAccess, permissions), Ct);
        var username = "sw" + Guid.NewGuid().ToString("N")[..20];
        var user = await services.GetRequiredService<SystemUserService>().CreateAsync(username, Password, Ct);
        await roles.AssignAsync(user.Id, companyId, new UserCompanyAssignment(null, null, true, true, [role.Id]), Ct);
        var challenge = await services.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        var client = factory.CreateClient();
        clients.Add(client);
        using var login = await client.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password = Password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await login.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!);
        client.DefaultRequestHeaders.Add("X-Company-Id", companyId.ToString(CultureInfo.InvariantCulture));
        return (user.Id, client);
    }

    private sealed class ApiFactory(TestDatabase database) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            database.UseTestDatabase(builder);
            builder.UseSetting("App:Logging:FileEnabled", "false");
        }
    }
}
