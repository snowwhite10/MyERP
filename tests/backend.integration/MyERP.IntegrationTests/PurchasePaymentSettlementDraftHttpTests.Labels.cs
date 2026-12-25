using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Modules.Purchasing.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests;

/// <summary>WU-FI-SETTLE-PICKER-LABEL-T: PUR supplier invoice numbers on the payable picker and saved write-off lines.</summary>
public sealed partial class PurchasePaymentSettlementDraftHttpTests
{
    private const string Sources = "/api/v1/ap/purchase-sources";

    [Fact]
    public async Task FI_SETLBL_001_004_005_007_PayablePickerLabelsOwnInvoicesOnly()
    {
        var recorder = await UseRecorderAsync();
        var f = await SetupAsync();
        var foreign = await SetupAsync();
        var own = (await SeedPurchaseInvoicesAsync(f.Company, f.Supplier, "AP-OWN-1"))[0];
        var foreignInvoice = (await SeedPurchaseInvoicesAsync(foreign.Company, f.Supplier, "AP-FOREIGN-1"))[0];
        var deleted = (await SeedPurchaseInvoicesAsync(f.Company, f.Supplier, "AP-DELETED-1"))[0];
        await SoftDeleteInvoiceAsync(deleted);
        var missing = deleted + 1_000_000;
        var payables = new Dictionary<long, long>();
        foreach (var (invoice, amount) in new[] { (own, 200m), (foreignInvoice, 150.1234m), (deleted, 60m), (missing, 40m) })
            payables[invoice] = await AddPayableForInvoiceAsync(f, invoice, amount);
        var reader = await LoginAsync(f.Company, ["AP.PURCHASE_SOURCE.VIEW"]);
        recorder.Take();

        // Every row is listed with its own payable, source ID and amount; only the own, live invoice carries a number.
        var page = await GetJsonAsync(reader, $"{Sources}?supplierId={f.Supplier}&openOnly=true&pageSize=200");
        Assert.Equal(4, page.GetProperty("totalCount").GetInt64());
        var rows = page.GetProperty("items").EnumerateArray().ToDictionary(x => x.GetProperty("sourceId").GetInt64(),
            x => (x.GetProperty("payableId").GetInt64(), x.GetProperty("openBaseAmount").GetDecimal(),
                x.GetProperty("sourceDocumentNo").GetString()));
        Assert.Equal(new Dictionary<long, (long, decimal, string?)>
        {
            [own] = (payables[own], 200m, "AP-OWN-1"), [foreignInvoice] = (payables[foreignInvoice], 150.1234m, null),
            [deleted] = (payables[deleted], 60m, null), [missing] = (payables[missing], 40m, null),
        }, rows);
        var call = Assert.Single(recorder.Take());
        Assert.Equal(f.Company, call.Company);
        Assert.Equal(new[] { own, foreignInvoice, deleted, missing }.Order(), call.Ids.Order());

        // An empty page asks PUR for nothing; without the FI read permission the port is never reached.
        var empty = await GetJsonAsync(reader, $"{Sources}?supplierId={f.Supplier2}&openOnly=true");
        Assert.Equal(0, empty.GetProperty("items").GetArrayLength());
        var settlementOnly = await LoginAsync(f.Company, All);
        using (var denied = await settlementOnly.GetAsync($"{Sources}?supplierId={f.Supplier}", Ct))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Empty(recorder.Take());

        // The other company sees neither these payables nor a label for them.
        var outsider = await LoginAsync(foreign.Company, ["AP.PURCHASE_SOURCE.VIEW"]);
        Assert.Equal(0, (await GetJsonAsync(outsider, $"{Sources}?supplierId={f.Supplier}"))
            .GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task FI_SETLBL_003_005_006_007_SavedLineLabelsAreDisplayOnlyInEveryState()
    {
        var recorder = await UseRecorderAsync();
        var f = await SetupAsync();
        var other = await SetupAsync();
        var invoices = await SeedPurchaseInvoicesAsync(f.Company, f.Supplier, "AP-LINE-1", "AP-LINE-2");
        var first = await AddPayableForInvoiceAsync(f, invoices[0], 200m);
        var second = await AddPayableForInvoiceAsync(f, invoices[1], 150m);
        var unlabelled = await AddPayableAsync(f, f.Supplier, Nov10, 50m);
        var (paymentId, _) = await AddPaymentAsync(f, f.Supplier, Nov10, 300m);
        var writer = await LoginAsync(f.Company, All);
        object Body(int? version, string amount) => new
        {
            version, paymentId, businessDate = "2026-11-25", remark = (string?)null,
            lines = new[] { new { payableId = second, amount = "30.5" }, new { payableId = first, amount },
                new { payableId = unlabelled, amount = "5" } },
        };
        using var create = await writer.PostAsJsonAsync(Root, Body(null, "100"), Ct);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        var before = await SnapshotAsync(f.Company);

        async Task ExpectAsync(string status, string? secondLabel)
        {
            var detail = await GetJsonAsync(writer, $"{Root}/{id}");
            Assert.Equal((status, 1), (detail.GetProperty("status").GetString(), detail.GetProperty("version").GetInt32()));
            var lines = detail.GetProperty("lines").EnumerateArray().Select(x => (x.GetProperty("payableId").GetInt64(),
                x.GetProperty("amount").GetDecimal(), x.GetProperty("sourceDocumentNo").GetString())).ToArray();
            Assert.Equal([(first, 100m, "AP-LINE-1"), (second, 30.5m, secondLabel), (unlabelled, 5m, null)], lines);
        }

        await ExpectAsync("Draft", "AP-LINE-2");
        // A stale save stays 409; a label never makes a locked write-off editable.
        using (var stale = await writer.PutAsJsonAsync($"{Root}/{id}", Body(0, "90"), Ct))
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        await ExpectAsync("Draft", "AP-LINE-2");
        foreach (var status in new[] { "Rejected", "Pending", "Posted" })
        {
            await SetStatusAsync(f.Company, id, status);
            await ExpectAsync(status, "AP-LINE-2");
            if (status == "Rejected") continue;
            using var locked = await writer.PutAsJsonAsync($"{Root}/{id}", Body(1, "90"), Ct);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, locked.StatusCode);
            Assert.Contains(PurchasePaymentSettlementErrors.InvalidStatus, await locked.Content.ReadAsStringAsync(Ct));
        }

        // The owner row disappears later: only its label goes; line, balances and ledger stay as saved.
        await SoftDeleteInvoiceAsync(invoices[1]);
        await ExpectAsync("Posted", null);
        Assert.Equal(before, await SnapshotAsync(f.Company));

        // Permission and company filter run before PUR is asked.
        recorder.Take();
        var noView = await LoginAsync(f.Company, ["AP.PURCHASE_SOURCE.VIEW"]);
        using (var denied = await noView.GetAsync($"{Root}/{id}", Ct))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var outsider = await LoginAsync(other.Company, All);
        using (var hidden = await outsider.GetAsync($"{Root}/{id}", Ct))
            Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Empty(recorder.Take());
    }

    [Fact]
    public async Task FI_SETLBL_002_ThousandPayableLinesAreLabelledByOneLookup()
    {
        var recorder = await UseRecorderAsync();
        var f = await SetupAsync();
        // 1000 distinct invoices; every tenth is then gone from PUR, so its line has no number.
        var names = Enumerable.Range(0, 1000).Select(i => $"AP-BULK-{i}").ToArray();
        var invoiceIds = await SeedPurchaseInvoicesAsync(f.Company, f.Supplier, names);
        var created = await AddThousandPayablesAsync(f, invoiceIds);
        await using (var db = database.CreateRawContext())
            Assert.Equal(100, await db.Database.ExecuteSqlRawAsync(
                "UPDATE dbo.pur_purchase_invoice SET is_deleted = 1, deleted_at = '2026-11-26' WHERE company_id = {0} " +
                "AND supplier_invoice_number LIKE 'AP-BULK-%0'", [f.Company], Ct));
        var numbers = created.Zip(names).Where(x => !x.Second.EndsWith('0')).ToDictionary(x => x.First, x => x.Second);
        var payableIds = created.Order().ToArray();
        var (paymentId, _) = await AddPaymentAsync(f, f.Supplier, Nov10, 1000m);
        var writer = await LoginAsync(f.Company, [.. All, "AP.PURCHASE_SOURCE.VIEW"]);
        recorder.Take();
        using var create = await writer.PostAsJsonAsync(Root, new
        {
            paymentId, businessDate = "2026-11-25",
            lines = payableIds.Reverse().Select(payableId => new { payableId, amount = "1" }).ToArray(),
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetInt64();
        recorder.Take();

        var detail = await GetJsonAsync(writer, $"{Root}/{id}");
        Assert.Equal(1000m, detail.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(payableIds.Select((payableId, i) => (i + 1, payableId, 1m, numbers.GetValueOrDefault(payableId))),
            detail.GetProperty("lines").EnumerateArray().Select(x => (x.GetProperty("lineNo").GetInt32(),
                x.GetProperty("payableId").GetInt64(), x.GetProperty("amount").GetDecimal(),
                x.GetProperty("sourceDocumentNo").GetString())));
        Assert.Equal(1000, Assert.Single(recorder.Take()).Ids.Distinct().Count());

        // The largest picker page (200) keeps order, amounts and labels as well.
        var page = await GetJsonAsync(writer,
            $"{Sources}?supplierId={f.Supplier}&openOnly=true&sort=id&page=5&pageSize=200");
        var rows = page.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal((1000L, 200), (page.GetProperty("totalCount").GetInt64(), rows.Length));
        Assert.Equal(payableIds.Skip(800).Select(payableId => (payableId, 1m, numbers.GetValueOrDefault(payableId))),
            rows.Select(x => (x.GetProperty("payableId").GetInt64(), x.GetProperty("openBaseAmount").GetDecimal(),
                x.GetProperty("sourceDocumentNo").GetString())));
        Assert.Equal(200, Assert.Single(recorder.Take()).Ids.Length);
    }

    [Fact]
    public async Task FI_SETLBL_003_005_PurchaseNumberPortReturnsOnlyTheCurrentCompanysLiveInvoices()
    {
        var companyId = TestCompanies.Next();
        var otherCompanyId = TestCompanies.Next();
        var own = await SeedPurchaseInvoicesAsync(companyId, 7, "PORT-1", "PORT-2", "PORT-3");
        var foreign = (await SeedPurchaseInvoicesAsync(otherCompanyId, 7, "PORT-F"))[0];
        await SoftDeleteInvoiceAsync(own[2]);
        await using var db = PurchasingContext(companyId);
        var port = new PurchaseInvoiceNumberSource(db);

        var numbers = await port.GetInvoiceNumbersAsync(companyId,
            [own[0], own[1], own[0], own[2], foreign, foreign + 1_000_000, 0, -5], Ct);
        Assert.Equal(new Dictionary<long, string> { [own[0]] = "PORT-1", [own[1]] = "PORT-2" },
            numbers.ToDictionary(x => x.Key, x => x.Value));
        Assert.Empty(await port.GetInvoiceNumbersAsync(otherCompanyId, [foreign, own[0]], Ct));
        Assert.Empty(await port.GetInvoiceNumbersAsync(companyId, [], Ct));
        Assert.Empty(await port.GetInvoiceNumbersAsync(0, [own[0]], Ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => port.GetInvoiceNumbersAsync(companyId, null!, Ct));
    }

    private async Task<InvoiceNumberPortRecorder> UseRecorderAsync()
    {
        await factory.DisposeAsync();
        var recorder = new InvoiceNumberPortRecorder();
        factory = new ApiFactory(database, recorder);
        return recorder;
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private MyErpDbContext PurchasingContext(long companyId) => new(
        new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
        [new PurchaseInvoiceDraftDbModel(), new PurchaseInvoiceSourceDbModel()], new FixedCompany(companyId));

    /// <summary>PUR-owned order and invoice headers, for the number label only (posting has its own tests).</summary>
    private async Task<long[]> SeedPurchaseInvoicesAsync(long companyId, long supplierId, params string[] numbers)
    {
        await using var db = PurchasingContext(companyId);
        var order = new PurchaseOrderSource { CompanyId = companyId, SupplierId = supplierId, Currency = "TWD",
            Status = "Approved" };
        db.Add(order);
        await db.SaveChangesAsync(Ct);
        var invoices = numbers.Select(number => new PurchaseInvoice
        {
            CompanyId = companyId, SupplierId = supplierId, PurchaseOrderId = order.Id, Currency = "TWD",
            BusinessDate = Nov10, SupplierInvoiceNumber = number, NumberKey = number, TotalNet = 1m, TotalGross = 1m,
        }).ToArray();
        db.AddRange(invoices);
        await db.SaveChangesAsync(Ct);
        return [.. invoices.Select(x => x.Id)];
    }

    private async Task SoftDeleteInvoiceAsync(long invoiceId)
    {
        await using var db = database.CreateRawContext();
        Assert.Equal(1, await db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.pur_purchase_invoice SET is_deleted = 1, deleted_at = '2026-11-26' WHERE id = {0}", [invoiceId], Ct));
    }

    private async Task<long> AddPayableForInvoiceAsync(Fixture f, long invoiceId, decimal amount) =>
        (await AddPayableWithInvoiceAsync(f, f.Supplier, Nov10, amount, invoiceId: invoiceId)).PayableId;
}
