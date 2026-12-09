using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Shared.Infrastructure.Persistence;

// 本檔的原始 SQL 片段全由測試常數與 Random 產生的公司 ID 組成，沒有外部輸入。
#pragma warning disable EF1002

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// FI-AP-PAY-WO-001～011（WU-FI-006a4c，ADR-253）：<see cref="IPurchasePaymentWriteOffPostingService"/> 在呼叫者交易內以真實
/// SQL 把已核准付款核銷過帳：借映射應付控制、貸未核銷付款暫付（合計），寫 <c>ap_payment_settlement</c>／
/// <c>ap_payment_allocation</c>，遞減付款未核銷與應付未付，單據轉 Posted。鎖序：供應商鍵 → 重放 → UPDLOCK 重讀 →
/// 付款鍵 → 應付鍵（升冪）→ 核銷鍵；以已提交餘額重跑 Draft 規則。付款以 006a4b 正式服務過帳；應付以 EF 直接寫入
/// （來源、傳票、應付三列）；核銷單據以 EF 直接寫入 Approved（審批流程屬 006b）。
/// </summary>
public sealed partial class FinancePostingServiceTests
{
    private ServiceProvider WriteOffPostingProvider(long companyId, int lockTimeoutMilliseconds = 15_000) =>
        Provider(companyId, mapping: null, services =>
        {
            services.AddScoped<IPurchasePaymentPostingService>(sp =>
                ActivatorUtilities.CreateInstance<PurchasePaymentPostingService>(sp));
            services.AddScoped<IPurchasePaymentWriteOffPostingService>(sp =>
            {
                var service = ActivatorUtilities.CreateInstance<PurchasePaymentWriteOffPostingService>(sp);
                service.LockTimeoutMilliseconds = lockTimeoutMilliseconds;
                return service;
            });
        });

    /// <summary>付款過帳種子＋以正式服務過帳一張 1,000 的採購付款（供應商 901），回傳付款單據 ID。</summary>
    private static async Task<long> SeedWriteOffPostingAsync(ServiceProvider provider, long companyId,
        CancellationToken token, decimal amount = 1_000m)
    {
        var setup = await SeedPurchasePaymentPostingAsync(provider, companyId, token);
        return await PostedPaymentAsync(provider, setup.BankId, "WOP-1", amount, null, token);
    }

    private static async Task<long> PostedPaymentAsync(ServiceProvider provider, long bankId, string reference,
        decimal amount, DateOnly? date, CancellationToken token)
    {
        var id = await SavePurchasePaymentAsync(provider, bankId, reference, amount, businessDate: date, token: token);
        var posted = await PostPurchasePaymentAsync(provider, await PurchasePaymentClaimAsync(provider, id, token), true,
            token);
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted, posted.Kind);
        return id;
    }

    /// <summary>以 EF 寫入一筆 FI 已過帳應付（採購來源＋來源傳票＋應付），回傳應付 ID。</summary>
    private static async Task<long> AddPostedPayableAsync(ServiceProvider provider, decimal baseAmount,
        long supplierId = PaymentSupplierId, DateOnly? date = null, string currency = "TWD", decimal? amount = null,
        CancellationToken token = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var postingDate = date ?? BusinessDate;
        var period = await db.Set<GlPeriod>().AsNoTracking()
            .Where(x => x.StartDate <= postingDate && x.EndDate >= postingDate).Select(x => x.Id).SingleAsync(token);
        var sourceId = Random.Shared.NextInt64(10_000_000, 90_000_000);
        var key = new GlSourceKey { SourceModule = "AP", SourceType = "PurchaseInvoice", SourceId = sourceId,
            SourceVersion = 1, Fingerprint = $"test-purchase-{sourceId}" };
        db.Add(key);
        await db.SaveChangesAsync(token);
        var journal = new GlJournal { PeriodId = period, SourceKeyId = key.Id, BusinessDate = postingDate,
            BaseCurrency = "TWD", TotalDebit = baseAmount, TotalCredit = baseAmount };
        db.Add(journal);
        await db.SaveChangesAsync(token);
        var original = amount ?? baseAmount;
        var source = new PurchaseSource { SupplierId = supplierId, SourceType = PurchaseSourceType.PurchaseInvoice,
            SourceId = sourceId, SourceVersion = 1, Fingerprint = "test-purchase", GlJournalId = journal.Id,
            BusinessDate = postingDate, Currency = currency, BaseCurrency = "TWD",
            ExchangeRate = decimal.Round(baseAmount / original, 6), NetAmount = original, TaxAmount = 0m,
            GrossAmount = original, BaseNetAmount = baseAmount, BaseTaxAmount = 0m, BaseGrossAmount = baseAmount };
        db.Add(source);
        await db.SaveChangesAsync(token);
        var payable = new PostedPayable { SupplierId = supplierId, PurchaseSourceId = source.Id, PostingDate = postingDate,
            Currency = currency, BaseCurrency = "TWD", OriginalAmount = original, OpenAmount = original,
            OriginalBaseAmount = baseAmount, OpenBaseAmount = baseAmount };
        db.Add(payable);
        await db.SaveChangesAsync(token);
        return payable.Id;
    }

    /// <summary>以 EF 寫入一張付款核銷單據（預設 Approved，合計＝行合計，行號按應付 ID 升冪），回傳 ID。</summary>
    private static async Task<long> SaveWriteOffAsync(ServiceProvider provider, long paymentId,
        (long PayableId, decimal Amount)[] lines,
        PurchasePaymentSettlementDocumentStatus status = PurchasePaymentSettlementDocumentStatus.Approved,
        long supplierId = PaymentSupplierId, DateOnly? businessDate = null, string currency = "TWD",
        decimal? total = null, CancellationToken token = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var document = new PurchasePaymentSettlementDocument
        {
            DocumentNo = "PS-" + Guid.NewGuid().ToString("N")[..12],
            SupplierId = supplierId,
            BusinessDate = businessDate ?? BusinessDate,
            Currency = currency,
            PaymentId = paymentId,
            TotalAmount = total ?? lines.Sum(x => x.Amount),
            Status = status
        };
        db.Add(document);
        await db.SaveChangesAsync(token);
        var ordered = lines.OrderBy(x => x.PayableId).ToArray();
        for (var i = 0; i < ordered.Length; i++)
            db.Add(new PurchasePaymentSettlementDocumentLine
            {
                SettlementDocumentId = document.Id, LineNo = i + 1, PayableId = ordered[i].PayableId,
                Amount = ordered[i].Amount
            });
        await db.SaveChangesAsync(token);
        return document.Id;
    }

    private static async Task<PurchasePaymentWriteOffPostingCommand> WriteOffClaimAsync(ServiceProvider provider, long id,
        CancellationToken token)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var document = await db.Set<PurchasePaymentSettlementDocument>().AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(x => x.Id == id, token);
        var lines = await db.Set<PurchasePaymentSettlementDocumentLine>().AsNoTracking()
            .Where(x => x.SettlementDocumentId == id).ToListAsync(token);
        return new(document.CompanyId, document.Id, document.SupplierId, document.Version,
            PurchasePaymentWriteOffFingerprint.Create(document, lines));
    }

    private static async Task<PurchasePaymentWriteOffPostingResult> PostPaymentWriteOffAsync(ServiceProvider provider,
        PurchasePaymentWriteOffPostingCommand? command, bool commit, CancellationToken token)
    {
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<MyErpDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        var result = await sp.GetRequiredService<IPurchasePaymentWriteOffPostingService>()
            .PostInCurrentTransactionAsync(command, token);
        if (db.Database.CurrentTransaction is null)
            return result;
        if (commit)
            await transaction.CommitAsync(token);
        else
            await transaction.RollbackAsync(token);
        return result;
    }

    /// <summary>核銷列數、分配列數、FI/PaymentWriteOff 傳票數、付款 <paramref name="paymentId"/> 的未核銷金額。</summary>
    private async Task<(int Settlements, int Allocations, int Journals, decimal Unapplied)> PaymentWriteOffStateAsync(
        long companyId, long paymentId, CancellationToken token)
    {
        await using var db = database.CreateRawContext();
        var settlements = await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_settlement WHERE company_id={companyId}").SingleAsync(token);
        var allocations = await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_allocation WHERE company_id={companyId}").SingleAsync(token);
        var journals = await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.gl_source_key WHERE company_id={companyId} AND source_module='FI' AND source_type='PaymentWriteOff'").SingleAsync(token);
        var unapplied = await db.Database.SqlQuery<decimal>(
            $"SELECT unapplied_amount AS [Value] FROM dbo.ap_payment_source WHERE company_id={companyId} AND source_id={paymentId}").SingleAsync(token);
        return (settlements, allocations, journals, unapplied);
    }

    /// <summary>各應付的（原幣未付, 本位幣未付）。</summary>
    private async Task<(decimal Open, decimal OpenBase)[]> PayableOpenAsync(CancellationToken token, params long[] ids)
    {
        await using var db = database.CreateRawContext();
        var result = new (decimal, decimal)[ids.Length];
        for (var i = 0; i < ids.Length; i++)
        {
            var open = await db.Database.SqlQuery<decimal>(
                $"SELECT open_amount AS [Value] FROM dbo.ap_posted_payable WHERE id={ids[i]}").SingleAsync(token);
            var openBase = await db.Database.SqlQuery<decimal>(
                $"SELECT open_base_amount AS [Value] FROM dbo.ap_posted_payable WHERE id={ids[i]}").SingleAsync(token);
            result[i] = (open, openBase);
        }
        return result;
    }

    private async Task<string> WriteOffStatusAsync(long id, CancellationToken token)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQuery<string>(
            $"SELECT status AS [Value] FROM dbo.ap_payment_settlement_doc WHERE id={id}").SingleAsync(token);
    }

    private static void AssertWriteOffRejected(PurchasePaymentWriteOffPostingResult result, int status, string? code,
        int? line = null)
    {
        Assert.Equal((PurchasePaymentPostingOutcomeKind.Rejected, false, status, code, line),
            (result.Kind, result.Changed, result.HttpStatus, result.ErrorCode, result.InvalidLine));
        Assert.Null(result.Receipt);
    }

    [Fact]
    public async Task PaymentWriteOffPostsApDebitClearingCreditAndReducesBalancesOnlyWhenTheCallerCommits()
    {
        // FI-AP-PAY-WO-001（正常，BR-FI-043／046）：部分核銷＋剛好用完應付餘額；借 2141／貸 1191 合計；settlement 參照付款來源列；
        // 付款未核銷 1,000→500；應付 A 500→300、B 300→0（原幣同步）；單據 Posted；呼叫者回滾不留任何列；
        // 第二張超過剩餘未核銷 0.0001 → 422 PAYMENT_INSUFFICIENT；剛好用完 → Posted、未核銷 200。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = WriteOffPostingProvider(companyId);
        var paymentId = await SeedWriteOffPostingAsync(provider, companyId, token);
        var a = await AddPostedPayableAsync(provider, 500m, token: token);
        var b = await AddPostedPayableAsync(provider, 300m, token: token);
        var id = await SaveWriteOffAsync(provider, paymentId, [(b, 300m), (a, 200m)], token: token);
        var claim = await WriteOffClaimAsync(provider, id, token);
        Assert.StartsWith(PurchasePaymentWriteOffFingerprint.Prefix, claim.Fingerprint, StringComparison.Ordinal);

        var rolledBack = await PostPaymentWriteOffAsync(provider, claim, commit: false, token);
        Assert.Equal((PurchasePaymentPostingOutcomeKind.Posted, true, 200),
            (rolledBack.Kind, rolledBack.Changed, rolledBack.HttpStatus));
        Assert.Equal((0, 0, 0, 1_000m), await PaymentWriteOffStateAsync(companyId, paymentId, token));
        Assert.Equal([(500m, 500m), (300m, 300m)], await PayableOpenAsync(token, a, b));
        Assert.Equal("Approved", await WriteOffStatusAsync(id, token));

        var posted = await PostPaymentWriteOffAsync(provider, claim, commit: true, token);
        Assert.Equal((PurchasePaymentPostingOutcomeKind.Posted, true, 200, (string?)null),
            (posted.Kind, posted.Changed, posted.HttpStatus, posted.ErrorCode));
        var receipt = Assert.IsType<PurchasePaymentWriteOffPostingReceipt>(posted.Receipt);
        Assert.Equal((companyId, id, PaymentSupplierId, claim.SourceVersion, claim.Fingerprint, "TWD", 500m, paymentId,
                500m), (receipt.CompanyId, receipt.SettlementId, receipt.SupplierId, receipt.SourceVersion,
                receipt.Fingerprint, receipt.BaseCurrency, receipt.TotalAmount, receipt.PaymentId,
                receipt.PaymentUnappliedAmount));
        Assert.Equal(new[] { new PurchasePaymentWriteOffAllocationReceipt(a, 200m, 300m), new(b, 300m, 0m) }, receipt.Allocations);
        Assert.Equal((1, 2, 1, 500m), await PaymentWriteOffStateAsync(companyId, paymentId, token));
        Assert.Equal([(300m, 300m), (0m, 0m)], await PayableOpenAsync(token, a, b));
        Assert.Equal("Posted", await WriteOffStatusAsync(id, token));

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            var source = await db.Set<PurchasePaymentSource>().AsNoTracking().SingleAsync(token);
            var settlement = await db.Set<PurchasePaymentSettlement>().AsNoTracking().SingleAsync(token);
            Assert.Equal((receipt.SettlementRowId, "PaymentWriteOff", id, PaymentSupplierId, source.Id, receipt.JournalId,
                    500m, "TWD", BusinessDate, claim.Fingerprint),
                (settlement.Id, settlement.SourceType, settlement.SourceId, settlement.SupplierId, settlement.PaymentId,
                    settlement.GlJournalId, settlement.TotalAmount, settlement.BaseCurrency, settlement.BusinessDate,
                    settlement.Fingerprint));
            Assert.Equal(source.Id, receipt.PaymentSourceRowId);
            var allocations = await db.Set<PurchasePaymentAllocation>().AsNoTracking().OrderBy(x => x.PayableId)
                .Select(x => new { x.SettlementId, x.PaymentId, x.PayableId, x.Amount }).ToListAsync(token);
            Assert.Equal([(settlement.Id, source.Id, a, 200m), (settlement.Id, source.Id, b, 300m)],
                allocations.Select(x => (x.SettlementId, x.PaymentId, x.PayableId, x.Amount)).ToArray());
            var lines = await db.Set<GlJournalLine>().AsNoTracking().Where(x => x.JournalId == receipt.JournalId)
                .OrderBy(x => x.Sequence).ToListAsync(token);
            Assert.Equal([("2141", 500m, 0m), ("1191", 0m, 500m)],
                lines.Select(x => (x.AccountCode, x.Debit, x.Credit)).ToArray());
            Assert.All(lines, x => Assert.Equal(1, x.MappingVersion));
            var key = await db.Set<GlSourceKey>().AsNoTracking()
                .SingleAsync(x => x.SourceModule == "FI" && x.SourceType == "PaymentWriteOff", token);
            Assert.Equal((id, claim.SourceVersion, claim.Fingerprint), (key.SourceId, key.SourceVersion, key.Fingerprint));
        }

        var over = await SaveWriteOffAsync(provider, paymentId, [(a, 300m), (b, 200.0001m)], token: token);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, await WriteOffClaimAsync(provider, over, token),
            true, token), 422, PurchasePaymentWriteOffPostingErrors.PaymentInsufficient);
        var exact = await SaveWriteOffAsync(provider, paymentId, [(a, 300m)], token: token);
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted, (await PostPaymentWriteOffAsync(provider,
            await WriteOffClaimAsync(provider, exact, token), true, token)).Kind);
        Assert.Equal((2, 3, 2, 200m), await PaymentWriteOffStateAsync(companyId, paymentId, token));
        Assert.Equal([(0m, 0m), (0m, 0m)], await PayableOpenAsync(token, a, b));
        // WU-FI-010a2p：核銷不動資金，現金帳只有付款過帳那一筆貸方。
        Assert.Equal(1, await CashLineCountAsync(companyId, token));
    }

    [Fact]
    public async Task SameWriteOffClaimReplaysUnchangedAndAnotherSupplierVersionOrFingerprintConflicts()
    {
        // FI-AP-PAY-WO-002（BR-FI-047）：同版本／指紋重放 changed=false、回原 ID 與目前餘額、不新增 GL 或分配；
        // 其他供應商、版本或指紋 409 SOURCE_CONFLICT，皆不寫列。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = WriteOffPostingProvider(companyId);
        var paymentId = await SeedWriteOffPostingAsync(provider, companyId, token);
        var a = await AddPostedPayableAsync(provider, 500m, token: token);
        var id = await SaveWriteOffAsync(provider, paymentId, [(a, 100m)], token: token);
        var claim = await WriteOffClaimAsync(provider, id, token);
        var first = await PostPaymentWriteOffAsync(provider, claim, commit: true, token);
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted, first.Kind);

        var replay = await PostPaymentWriteOffAsync(provider, claim, commit: true, token);
        Assert.Equal((PurchasePaymentPostingOutcomeKind.Unchanged, false, 200), (replay.Kind, replay.Changed, replay.HttpStatus));
        Assert.Equal(first.Receipt! with { Allocations = Array.Empty<PurchasePaymentWriteOffAllocationReceipt>() }, replay.Receipt! with { Allocations = Array.Empty<PurchasePaymentWriteOffAllocationReceipt>() });
        Assert.Equal(first.Receipt!.Allocations, replay.Receipt!.Allocations);

        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, claim with { SourceVersion = claim.SourceVersion + 1 }, true, token),
            409, PurchasePaymentWriteOffPostingErrors.SourceConflict);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider,
            claim with { Fingerprint = PurchasePaymentWriteOffFingerprint.Prefix + new string('a', 64) }, true, token),
            409, PurchasePaymentWriteOffPostingErrors.SourceConflict);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, claim with { SupplierId = 902 }, true, token),
            409, PurchasePaymentWriteOffPostingErrors.SourceConflict);
        Assert.Equal((1, 1, 1, 900m), await PaymentWriteOffStateAsync(companyId, paymentId, token));
        Assert.Equal([(400m, 400m)], await PayableOpenAsync(token, a));
    }

    [Fact]
    public async Task UnapprovedStaleForeignMalformedAndMissingWriteOffsAreRejectedWithoutRows()
    {
        // FI-AP-PAY-WO-003（狀態／衝突／內容／跨公司／格式）：Draft／Pending／Rejected／已刪除 422 NOT_POSTABLE；舊指紋、其他供應商或版本
        // 409 MISMATCH；外幣單據或合計≠行合計 422 INVALID_SOURCE；其他公司命令與不存在 ID 404；非正 ID 或非標準指紋 400。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = WriteOffPostingProvider(companyId);
        var paymentId = await SeedWriteOffPostingAsync(provider, companyId, token);
        var a = await AddPostedPayableAsync(provider, 500m, token: token);
        foreach (var status in new[]
                 {
                     PurchasePaymentSettlementDocumentStatus.Draft, PurchasePaymentSettlementDocumentStatus.Pending,
                     PurchasePaymentSettlementDocumentStatus.Rejected
                 })
        {
            var draftId = await SaveWriteOffAsync(provider, paymentId, [(a, 100m)], status, token: token);
            AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider,
                await WriteOffClaimAsync(provider, draftId, token), true, token),
                422, PurchasePaymentWriteOffPostingErrors.SourceNotPostable);
        }
        var deletedId = await SaveWriteOffAsync(provider, paymentId, [(a, 100m)],
            PurchasePaymentSettlementDocumentStatus.Rejected, token: token);
        var deletedClaim = await WriteOffClaimAsync(provider, deletedId, token);
        await using (var raw = database.CreateRawContext())
            await raw.Database.ExecuteSqlRawAsync(
                $"UPDATE dbo.ap_payment_settlement_doc SET is_deleted=1, deleted_at=SYSDATETIME() WHERE id={deletedId}", token);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, deletedClaim with { SourceVersion = deletedClaim.SourceVersion + 1 },
            true, token), 422, PurchasePaymentWriteOffPostingErrors.SourceNotPostable);

        var id = await SaveWriteOffAsync(provider, paymentId, [(a, 100m)], token: token);
        var claim = await WriteOffClaimAsync(provider, id, token);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider,
            claim with { Fingerprint = PurchasePaymentWriteOffFingerprint.Prefix + new string('b', 64) }, true, token),
            409, PurchasePaymentWriteOffPostingErrors.SourceMismatch);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, claim with { SupplierId = 902 }, true, token),
            409, PurchasePaymentWriteOffPostingErrors.SourceMismatch);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, claim with { SourceVersion = claim.SourceVersion + 1 }, true, token),
            409, PurchasePaymentWriteOffPostingErrors.SourceMismatch);

        var usdId = await SaveWriteOffAsync(provider, paymentId, [(a, 100m)], currency: "USD", token: token);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, await WriteOffClaimAsync(provider, usdId, token),
            true, token), 422, PurchasePaymentWriteOffPostingErrors.InvalidSource);
        var badTotalId = await SaveWriteOffAsync(provider, paymentId, [(a, 100m)], total: 100.0001m, token: token);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, await WriteOffClaimAsync(provider, badTotalId, token),
            true, token), 422, PurchasePaymentWriteOffPostingErrors.InvalidSource);

        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, claim with { CompanyId = companyId + 1 }, true, token),
            404, PurchasePaymentWriteOffPostingErrors.SourceNotFound);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, claim with { SettlementId = id + 100_000 }, true, token),
            404, PurchasePaymentWriteOffPostingErrors.SourceNotFound);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, null, true, token),
            400, PurchasePaymentWriteOffPostingErrors.InvalidInput);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, claim with { SettlementId = 0 }, true, token),
            400, PurchasePaymentWriteOffPostingErrors.InvalidInput);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, claim with { SupplierId = 0 }, true, token),
            400, PurchasePaymentWriteOffPostingErrors.InvalidInput);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, claim with { Fingerprint = " fp" }, true, token),
            400, PurchasePaymentWriteOffPostingErrors.InvalidInput);

        Assert.Equal((0, 0, 0, 1_000m), await PaymentWriteOffStateAsync(companyId, paymentId, token));
        Assert.Equal("Approved", await WriteOffStatusAsync(id, token));
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted,
            (await PostPaymentWriteOffAsync(provider, claim, true, token)).Kind);
    }

    [Fact]
    public async Task UnpostedLaterOrOtherSupplierPaymentsCannotFundAWriteOff()
    {
        // FI-AP-PAY-WO-004（BR-FI-043／044）：付款未過帳（Approved 未過帳）422 PAYMENT_NOT_POSTED；付款日晚於核銷日或核銷單據供應商
        // 與付款不同 422 PAYMENT_MISMATCH；皆不寫列、付款未核銷不變。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = WriteOffPostingProvider(companyId);
        var paymentId = await SeedWriteOffPostingAsync(provider, companyId, token);
        var a = await AddPostedPayableAsync(provider, 500m, token: token);
        var b = await AddPostedPayableAsync(provider, 500m, supplierId: 902, token: token);
        var bankId = (await PurchasePaymentBankAsync(provider, token));
        var unposted = await SavePurchasePaymentAsync(provider, bankId, "UNPOSTED-1", token: token);
        var latePayment = await PostedPaymentAsync(provider, bankId, "LATE-PAY", 500m, BusinessDate.AddDays(5), token);

        var notPosted = await SaveWriteOffAsync(provider, unposted, [(a, 100m)], token: token);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, await WriteOffClaimAsync(provider, notPosted, token),
            true, token), 422, PurchasePaymentWriteOffPostingErrors.PaymentNotPosted);
        var early = await SaveWriteOffAsync(provider, latePayment, [(a, 100m)], token: token);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, await WriteOffClaimAsync(provider, early, token),
            true, token), 422, PurchasePaymentWriteOffPostingErrors.PaymentMismatch);
        var otherSupplier = await SaveWriteOffAsync(provider, paymentId, [(b, 100m)], supplierId: 902, token: token);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, await WriteOffClaimAsync(provider, otherSupplier, token),
            true, token), 422, PurchasePaymentWriteOffPostingErrors.PaymentMismatch);

        Assert.Equal((0, 0, 0, 1_000m), await PaymentWriteOffStateAsync(companyId, paymentId, token));
    }

    [Fact]
    public async Task EveryInvalidPayableLineIsNamedAndNothingIsPostedWhenAnyLineFails()
    {
        // FI-AP-PAY-WO-005（BR-FI-044：逐行原因、無部分成功）：他供應商、晚於核銷日、超過未付各自具名，正常行也不過帳
        //（不存在的應付已由單據行外鍵排除；PAYABLE_NOT_FOUND 見 Draft 規則單元測試）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = WriteOffPostingProvider(companyId);
        var paymentId = await SeedWriteOffPostingAsync(provider, companyId, token);
        var valid = await AddPostedPayableAsync(provider, 100m, token: token);
        var otherSupplier = await AddPostedPayableAsync(provider, 100m, supplierId: 902, token: token);
        var later = await AddPostedPayableAsync(provider, 100m, date: BusinessDate.AddDays(3), token: token);
        var small = await AddPostedPayableAsync(provider, 10m, token: token);
        var id = await SaveWriteOffAsync(provider, paymentId,
            [(valid, 50m), (otherSupplier, 50m), (later, 50m), (small, 10.0001m)], token: token);

        var result = await PostPaymentWriteOffAsync(provider, await WriteOffClaimAsync(provider, id, token), true, token);
        AssertWriteOffRejected(result, 422, PurchasePaymentWriteOffPostingErrors.AllocationInvalid);
        Assert.Equal(new[]
            {
                new PurchasePaymentSettlementLineError(2, otherSupplier, PurchasePaymentSettlementLineReasons.PayableMismatch),
                new PurchasePaymentSettlementLineError(3, later, PurchasePaymentSettlementLineReasons.PayableAfterSettlement),
                new PurchasePaymentSettlementLineError(4, small, PurchasePaymentSettlementLineReasons.ExceedsOpen)
            },
            result.LineErrors);
        Assert.Equal((0, 0, 0, 1_000m), await PaymentWriteOffStateAsync(companyId, paymentId, token));
        Assert.Equal([(100m, 100m), (10m, 10m)], await PayableOpenAsync(token, valid, small));
    }

    [Fact]
    public async Task ForeignCurrencyPayableKeepsItsOpenRatioAndClosesBothAmountsTogether()
    {
        // FI-AP-PAY-WO-006（ADR-253 邊界）：USD 100／本位幣 3,000 的應付，核銷 1,000 → 原幣 66.6667、本位幣 2,000；
        // 再核銷剛好 2,000 → 兩者同時為 0（符合 ck_ap_posted_payable_amounts）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = WriteOffPostingProvider(companyId);
        var paymentId = await SeedWriteOffPostingAsync(provider, companyId, token, amount: 3_000m);
        var usd = await AddPostedPayableAsync(provider, 3_000m, currency: "USD", amount: 100m, token: token);

        var first = await SaveWriteOffAsync(provider, paymentId, [(usd, 1_000m)], token: token);
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted, (await PostPaymentWriteOffAsync(provider,
            await WriteOffClaimAsync(provider, first, token), true, token)).Kind);
        Assert.Equal([(66.6667m, 2_000m)], await PayableOpenAsync(token, usd));
        var rest = await SaveWriteOffAsync(provider, paymentId, [(usd, 2_000m)], token: token);
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted, (await PostPaymentWriteOffAsync(provider,
            await WriteOffClaimAsync(provider, rest, token), true, token)).Kind);
        Assert.Equal([(0m, 0m)], await PayableOpenAsync(token, usd));
        Assert.Equal((2, 2, 2, 0m), await PaymentWriteOffStateAsync(companyId, paymentId, token));

        Assert.Equal(66.6667m, PurchasePaymentWriteOffPostingRules.NextOpenAmount(100m, 3_000m, 1_000m, false));
        Assert.Equal(0.0001m, PurchasePaymentWriteOffPostingRules.NextOpenAmount(0.0001m, 3_000m, 1_000m, false));
        Assert.Equal(0m, PurchasePaymentWriteOffPostingRules.NextOpenAmount(100m, 3_000m, 3_000m, false));
        Assert.Equal(40m, PurchasePaymentWriteOffPostingRules.NextOpenAmount(100m, 100m, 60m, true));
    }

    [Fact]
    public async Task MissingAccountsOrPeriodAreNamedRejectionsThatKeepTheCallerTransaction()
    {
        // FI-AP-PAY-WO-007（關聯／主檔，BR-FI-046）：映射應付科目不存在 422 ACCOUNT_INVALID line 1；暫付科目不存在 line 2；
        // 核銷日無期間由 GL 422 PERIOD_MISSING；呼叫者交易仍開啟、無列；修正後可過帳。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = WriteOffPostingProvider(companyId);
        var paymentId = await SeedWriteOffPostingAsync(provider, companyId, token);
        var a = await AddPostedPayableAsync(provider, 500m, token: token);
        var id = await SaveWriteOffAsync(provider, paymentId, [(a, 100m)], token: token);
        var claim = await WriteOffClaimAsync(provider, id, token);

        await SavePaymentMapAsync(provider, "1191", "2999", token);
        await using (var scope = provider.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<MyErpDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
            AssertWriteOffRejected(await sp.GetRequiredService<IPurchasePaymentWriteOffPostingService>()
                .PostInCurrentTransactionAsync(claim, token), 422, PurchasePaymentWriteOffPostingErrors.AccountInvalid, 1);
            Assert.Same(transaction, db.Database.CurrentTransaction);
            Assert.Equal(1, await TranCountAsync(db, token));
            await transaction.RollbackAsync(token);
        }
        await SavePaymentMapAsync(provider, "1999", "2141", token);
        AssertWriteOffRejected(await PostPaymentWriteOffAsync(provider, claim, true, token),
            422, PurchasePaymentWriteOffPostingErrors.AccountInvalid, 2);
        await SavePaymentMapAsync(provider, "1191", "2141", token);

        var lateId = await SaveWriteOffAsync(provider, paymentId, [(a, 100m)], businessDate: new DateOnly(2027, 1, 5),
            token: token);
        var late = await PostPaymentWriteOffAsync(provider, await WriteOffClaimAsync(provider, lateId, token), true, token);
        Assert.Equal((PurchasePaymentPostingOutcomeKind.Rejected, 422, GlPostingErrors.PeriodMissing),
            (late.Kind, late.HttpStatus, late.ErrorCode));

        Assert.Equal((0, 0, 0, 1_000m), await PaymentWriteOffStateAsync(companyId, paymentId, token));
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted, (await PostPaymentWriteOffAsync(provider, claim, true, token)).Kind);
    }

    [Fact]
    public async Task WriteOffRequiresACallerTransactionAndAGlFaultRollsBackEveryRow()
    {
        // FI-AP-PAY-WO-008（程式錯誤／逐行回滾，BR-FI-046）：無交易 → InvalidOperationException；GL 寫入失敗 → Fault 且整個呼叫者交易
        // 回滾：無 settlement／allocation／傳票，付款未核銷、應付未付、單據狀態不變；之後可重新過帳。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = WriteOffPostingProvider(companyId);
        var paymentId = await SeedWriteOffPostingAsync(provider, companyId, token);
        var a = await AddPostedPayableAsync(provider, 500m, token: token);
        var b = await AddPostedPayableAsync(provider, 500m, token: token);
        var id = await SaveWriteOffAsync(provider, paymentId, [(a, 100m), (b, 200m)], token: token);
        var claim = await WriteOffClaimAsync(provider, id, token);

        await using (var scope = provider.CreateAsyncScope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider
                .GetRequiredService<IPurchasePaymentWriteOffPostingService>().PostInCurrentTransactionAsync(claim, token));
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<MyErpDbContext>();
            var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
            db.Set<PurchasePaymentSource>().Add(new PurchasePaymentSource()); // 違反 ck_ap_payment_source_identity → GL 寫入失敗
            var fault = await sp.GetRequiredService<IPurchasePaymentWriteOffPostingService>()
                .PostInCurrentTransactionAsync(claim, token);
            Assert.Equal((PurchasePaymentPostingOutcomeKind.Fault, false, 500, GlPostingErrors.WriteFailed),
                (fault.Kind, fault.Changed, fault.HttpStatus, fault.ErrorCode));
            Assert.Null(db.Database.CurrentTransaction);
            db.ChangeTracker.Clear();
            await transaction.DisposeAsync();
        }
        Assert.Equal((0, 0, 0, 1_000m), await PaymentWriteOffStateAsync(companyId, paymentId, token));
        Assert.Equal([(500m, 500m), (500m, 500m)], await PayableOpenAsync(token, a, b));
        Assert.Equal("Approved", await WriteOffStatusAsync(id, token));

        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted, (await PostPaymentWriteOffAsync(provider, claim, true, token)).Kind);
        Assert.Equal((1, 2, 1, 700m), await PaymentWriteOffStateAsync(companyId, paymentId, token));
    }

    [Fact]
    public async Task SupplierPaymentPayableAndWriteOffKeysAreHeldExclusivelyAfterPosting()
    {
        // FI-AP-PAY-WO-009（鎖序，BR-FI-045）：過帳後在提交前，供應商鍵（與付款過帳共用）、付款鍵、各應付鍵與核銷鍵皆由呼叫者交易持有。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = WriteOffPostingProvider(companyId);
        var paymentId = await SeedWriteOffPostingAsync(provider, companyId, token);
        var a = await AddPostedPayableAsync(provider, 500m, token: token);
        var b = await AddPostedPayableAsync(provider, 500m, token: token);
        var id = await SaveWriteOffAsync(provider, paymentId, [(a, 100m), (b, 100m)], token: token);
        var claim = await WriteOffClaimAsync(provider, id, token);
        string[] resources =
        [
            $"ap_supplier:{companyId}:{PaymentSupplierId}", $"ap_payment:{companyId}:{paymentId}",
            $"ap_payable:{companyId}:{a}", $"ap_payable:{companyId}:{b}", $"ap_payment_writeoff:{companyId}:{id}"
        ];
        Assert.Equal(resources, new[]
        {
            PurchasePaymentPostingService.SupplierLockResource(companyId, PaymentSupplierId),
            PurchasePaymentPostingService.SourceLockResource(companyId, paymentId),
            PurchasePaymentWriteOffPostingService.PayableLockResource(companyId, a),
            PurchasePaymentWriteOffPostingService.PayableLockResource(companyId, b),
            PurchasePaymentWriteOffPostingService.SettlementLockResource(companyId, id)
        });

        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<MyErpDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted, (await sp.GetRequiredService<IPurchasePaymentWriteOffPostingService>()
            .PostInCurrentTransactionAsync(claim, token)).Kind);
        var modes = new List<string?>();
        foreach (var resource in resources)
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = "SELECT APPLOCK_MODE('public', @resource, 'Transaction')";
            command.Parameters.Add(new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = resource });
            modes.Add((string?)await command.ExecuteScalarAsync(token));
        }
        Assert.All(modes, x => Assert.Equal("Exclusive", x));
        await transaction.RollbackAsync(token);
    }

    [Fact]
    public async Task HeldSupplierPaymentOrPayableKeyTimesOutAsANamedConflictWithoutRows()
    {
        // FI-AP-PAY-WO-010（競態）：另一連線持有供應商鍵、付款鍵或應付鍵 → 409 LOCK_TIMEOUT、無列、呼叫者交易仍開啟；釋放後可過帳。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = WriteOffPostingProvider(companyId, lockTimeoutMilliseconds: 300);
        var paymentId = await SeedWriteOffPostingAsync(provider, companyId, token);
        var a = await AddPostedPayableAsync(provider, 500m, token: token);
        var id = await SaveWriteOffAsync(provider, paymentId, [(a, 100m)], token: token);
        var claim = await WriteOffClaimAsync(provider, id, token);
        foreach (var heldKey in new[]
                 {
                     PurchasePaymentPostingService.SupplierLockResource(companyId, PaymentSupplierId),
                     PurchasePaymentPostingService.SourceLockResource(companyId, paymentId),
                     PurchasePaymentWriteOffPostingService.PayableLockResource(companyId, a)
                 })
        {
            var (holderConnection, holder) = await HoldAppLockAsync(heldKey, token);
            await using (holderConnection)
            await using (holder)
            {
                await using var scope = provider.CreateAsyncScope();
                var sp = scope.ServiceProvider;
                var db = sp.GetRequiredService<MyErpDbContext>();
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
                AssertWriteOffRejected(await sp.GetRequiredService<IPurchasePaymentWriteOffPostingService>()
                    .PostInCurrentTransactionAsync(claim, token), 409, PurchasePaymentWriteOffPostingErrors.LockTimeout);
                Assert.Same(transaction, db.Database.CurrentTransaction);
                Assert.Equal(1, await TranCountAsync(db, token));
                await transaction.CommitAsync(token);
                await holder.RollbackAsync(token);
            }
        }
        Assert.Equal((0, 0, 0, 1_000m), await PaymentWriteOffStateAsync(companyId, paymentId, token));
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted, (await PostPaymentWriteOffAsync(provider, claim, true, token)).Kind);
    }

    [Fact]
    public async Task TwoConnectionsRacingForTheSameBalancesPostOnlyWhatTheCommittedBalancesAllow()
    {
        // FI-AP-PAY-WO-011（雙連線競態，BR-FI-045）：同一核銷兩條連線 → 一筆 Posted、一筆 Unchanged；兩張不同核銷合計超過付款未核銷
        // → 一筆 Posted、另一筆在鎖後重讀已提交餘額得 422 PAYMENT_INSUFFICIENT；未核銷不會小於 0。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = WriteOffPostingProvider(companyId);
        var paymentId = await SeedWriteOffPostingAsync(provider, companyId, token);
        var a = await AddPostedPayableAsync(provider, 2_000m, token: token);
        var same = await SaveWriteOffAsync(provider, paymentId, [(a, 200m)], token: token);
        var sameClaim = await WriteOffClaimAsync(provider, same, token);
        var results = await Task.WhenAll(
            Task.Run(() => PostPaymentWriteOffAsync(provider, sameClaim, commit: true, token), token),
            Task.Run(() => PostPaymentWriteOffAsync(provider, sameClaim, commit: true, token), token));
        Assert.Equal([PurchasePaymentPostingOutcomeKind.Posted, PurchasePaymentPostingOutcomeKind.Unchanged],
            results.Select(x => x.Kind).Order().ToArray());
        Assert.Equal((1, 1, 1, 800m), await PaymentWriteOffStateAsync(companyId, paymentId, token));

        var x = await WriteOffClaimAsync(provider, await SaveWriteOffAsync(provider, paymentId, [(a, 500m)], token: token), token);
        var y = await WriteOffClaimAsync(provider, await SaveWriteOffAsync(provider, paymentId, [(a, 600m)], token: token), token);
        var raced = await Task.WhenAll(
            Task.Run(() => PostPaymentWriteOffAsync(provider, x, commit: true, token), token),
            Task.Run(() => PostPaymentWriteOffAsync(provider, y, commit: true, token), token));
        Assert.Single(raced, r => r.Kind == PurchasePaymentPostingOutcomeKind.Posted);
        var loser = Assert.Single(raced, r => r.Kind == PurchasePaymentPostingOutcomeKind.Rejected);
        Assert.Equal((422, PurchasePaymentWriteOffPostingErrors.PaymentInsufficient), (loser.HttpStatus, loser.ErrorCode));
        var state = await PaymentWriteOffStateAsync(companyId, paymentId, token);
        Assert.True(state.Unapplied is 300m or 200m, $"unapplied {state.Unapplied}");
        Assert.Equal((2, 2, 2), (state.Settlements, state.Allocations, state.Journals));
        Assert.Equal(2_000m - 200m - (800m - state.Unapplied), (await PayableOpenAsync(token, a))[0].OpenBase);
    }

    private static async Task<long> PurchasePaymentBankAsync(ServiceProvider provider, CancellationToken token)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        return await db.Set<MyERP.Modules.MasterData.Domain.FundAccount>().AsNoTracking()
            .Where(x => x.Code == "BANK1").Select(x => x.Id).SingleAsync(token);
    }
}
