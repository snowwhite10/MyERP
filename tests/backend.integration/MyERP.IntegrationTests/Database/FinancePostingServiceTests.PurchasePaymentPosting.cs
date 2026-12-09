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
/// FI-AP-PAY-POST-001～008（WU-FI-006a4b，ADR-252）：<see cref="IPurchasePaymentPostingService"/> 在呼叫者交易內以真實 SQL
/// 把已核准採購付款過帳：借映射未核銷付款暫付、貸 MD 資金帳戶對應科目同額，寫 <c>ap_payment_source</c>（未核銷＝金額）
/// 並把單據轉 Posted。鎖序：供應商鍵 → 付款來源鍵 → 重放 → UPDLOCK 重讀 → 銀行參考鍵。重放、衝突、拒絕、呼叫者回滾、
/// 雙連線同付款只一筆與鎖逾時。單據以 EF 直接寫入 Approved（審批流程屬 006b）；MD 科目與資金帳戶為真實種子。
/// </summary>
public sealed partial class FinancePostingServiceTests
{
    private const long PaymentSupplierId = 901;

    private ServiceProvider PurchasePaymentPostingProvider(long companyId, int lockTimeoutMilliseconds = 15_000) =>
        Provider(companyId, mapping: null, services =>
            services.AddScoped<IPurchasePaymentPostingService>(sp =>
            {
                var service = ActivatorUtilities.CreateInstance<PurchasePaymentPostingService>(sp);
                service.LockTimeoutMilliseconds = lockTimeoutMilliseconds;
                return service;
            }));

    /// <summary>收款種子（1102、BANK1／CASHBOX／BANKUSD）＋暫付 1191（資產）、應付 2141（負債）＋映射 1191／2141。</summary>
    private static async Task<CollectionSetup> SeedPurchasePaymentPostingAsync(ServiceProvider provider, long companyId,
        CancellationToken token, bool withMap = true)
    {
        var setup = await SeedCollectionAsync(provider, companyId, token, withMap: false);
        await CreateAccountAsync(provider, "1191", "1", token);
        await CreateAccountAsync(provider, "2141", "2", token);
        if (withMap)
            await SavePaymentMapAsync(provider, "1191", "2141", token);
        return setup;
    }

    /// <summary>以 EF 寫入一張採購付款單據（預設 Approved），回傳 ID。</summary>
    private static async Task<long> SavePurchasePaymentAsync(ServiceProvider provider, long bankId, string reference,
        decimal amount = 5_000m, PurchasePaymentDocumentStatus status = PurchasePaymentDocumentStatus.Approved,
        string currency = "TWD", DateOnly? businessDate = null, CancellationToken token = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var document = new PurchasePaymentDocument
        {
            DocumentNo = "PAY-" + reference,
            SupplierId = PaymentSupplierId,
            BusinessDate = businessDate ?? BusinessDate,
            Currency = currency,
            Amount = amount,
            BankAccountId = bankId,
            BankReference = reference,
            Status = status
        };
        db.Add(document);
        await db.SaveChangesAsync(token);
        return document.Id;
    }

    private static async Task<PurchasePaymentPostingCommand> PurchasePaymentClaimAsync(ServiceProvider provider, long id,
        CancellationToken token)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var document = await db.Set<PurchasePaymentDocument>().AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(x => x.Id == id, token);
        return new(document.CompanyId, document.Id, document.SupplierId, document.Version,
            PurchasePaymentFingerprint.Create(document));
    }

    private static async Task<PurchasePaymentPostingResult> PostPurchasePaymentAsync(ServiceProvider provider,
        PurchasePaymentPostingCommand? command, bool commit, CancellationToken token)
    {
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<MyErpDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        var result = await sp.GetRequiredService<IPurchasePaymentPostingService>()
            .PostInCurrentTransactionAsync(command, token);
        if (db.Database.CurrentTransaction is null)
            return result;
        if (commit)
            await transaction.CommitAsync(token);
        else
            await transaction.RollbackAsync(token);
        return result;
    }

    private async Task<(int Sources, int Journals, int Lines, int Keys)> PurchasePaymentPostingCountsAsync(
        long companyId, CancellationToken token)
    {
        await using var db = database.CreateRawContext();
        var sources = await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.ap_payment_source WHERE company_id={companyId}").SingleAsync(token);
        var (keys, journals, lines) = await CountsAsync(companyId, token);
        return (sources, journals, lines, keys);
    }

    private async Task<string> PurchasePaymentStatusAsync(long id, CancellationToken token)
    {
        await using var db = database.CreateRawContext();
        return await db.Database.SqlQuery<string>(
            $"SELECT status AS [Value] FROM dbo.ap_purchase_payment_doc WHERE id={id}").SingleAsync(token);
    }

    private static void AssertPurchasePaymentRejected(PurchasePaymentPostingResult result, int status, string? code,
        int? line = null)
    {
        Assert.Equal((PurchasePaymentPostingOutcomeKind.Rejected, false, status, code, line),
            (result.Kind, result.Changed, result.HttpStatus, result.ErrorCode, result.InvalidLine));
        Assert.Null(result.Receipt);
    }

    [Fact]
    public async Task PurchasePaymentPostsClearingDebitBankCreditFullUnappliedSourceAndPostedOnlyWhenTheCallerCommits()
    {
        // FI-AP-PAY-POST-001（正常，BR-FI-166）：借 1191／貸 1102 同額；ap_payment_source 未核銷＝金額；GL 鍵 FI/PurchasePayment；
        // 單據 Posted；同交易保存一筆現金帳貸方（FI-CASH-026，WU-FI-010a2p：資金帳戶、原 GL 貸方行、來源鍵、日期、本位幣）；
        // 呼叫者回滾不留任何列（含現金帳）；不新增應付、核銷或分配。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = PurchasePaymentPostingProvider(companyId);
        var setup = await SeedPurchasePaymentPostingAsync(provider, companyId, token);
        var id = await SavePurchasePaymentAsync(provider, setup.BankId, "PAY-0001", 12_345.6789m, token: token);
        var claim = await PurchasePaymentClaimAsync(provider, id, token);
        Assert.StartsWith(PurchasePaymentFingerprint.Prefix, claim.Fingerprint, StringComparison.Ordinal);

        var rolledBack = await PostPurchasePaymentAsync(provider, claim, commit: false, token);
        Assert.Equal((PurchasePaymentPostingOutcomeKind.Posted, true, 200),
            (rolledBack.Kind, rolledBack.Changed, rolledBack.HttpStatus));
        Assert.Equal((0, 0, 0, 0), await PurchasePaymentPostingCountsAsync(companyId, token));
        Assert.Equal(0, await CashLineCountAsync(companyId, token));
        Assert.Equal("Approved", await PurchasePaymentStatusAsync(id, token));

        var posted = await PostPurchasePaymentAsync(provider, claim, commit: true, token);
        Assert.Equal((PurchasePaymentPostingOutcomeKind.Posted, true, 200, (string?)null),
            (posted.Kind, posted.Changed, posted.HttpStatus, posted.ErrorCode));
        var receipt = Assert.IsType<PurchasePaymentPostingReceipt>(posted.Receipt);
        Assert.Equal((companyId, id, PaymentSupplierId, claim.SourceVersion, claim.Fingerprint, BusinessDate,
                setup.BankId, "PAY-0001", "TWD", 12_345.6789m, 12_345.6789m),
            (receipt.CompanyId, receipt.PaymentId, receipt.SupplierId, receipt.SourceVersion, receipt.Fingerprint,
                receipt.BusinessDate, receipt.BankAccountId, receipt.BankReference, receipt.BaseCurrency,
                receipt.Amount, receipt.UnappliedAmount));
        Assert.Equal((1, 1, 2, 1), await PurchasePaymentPostingCountsAsync(companyId, token));
        Assert.Equal("Posted", await PurchasePaymentStatusAsync(id, token));
        Assert.Equal(1, await CashLineCountAsync(companyId, token));

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var row = await db.Set<PurchasePaymentSource>().AsNoTracking().SingleAsync(token);
        Assert.Equal((receipt.SourceRowId, "PurchasePayment", id, PaymentSupplierId, receipt.JournalId,
                12_345.6789m, 12_345.6789m, "TWD", setup.BankId, "PAY-0001"),
            (row.Id, row.SourceType, row.SourceId, row.SupplierId, row.GlJournalId, row.Amount, row.UnappliedAmount,
                row.BaseCurrency, row.BankAccountId, row.BankReference));
        var lines = await db.Set<GlJournalLine>().AsNoTracking().OrderBy(x => x.Sequence).ToListAsync(token);
        Assert.Equal([("1191", 12_345.6789m, 0m), ("1102", 0m, 12_345.6789m)],
            lines.Select(x => (x.AccountCode, x.Debit, x.Credit)).ToArray());
        Assert.All(lines, x => Assert.Equal((receipt.JournalId, 1), (x.JournalId, x.MappingVersion)));
        var key = await db.Set<GlSourceKey>().AsNoTracking().SingleAsync(token);
        Assert.Equal(("FI", "PurchasePayment", id, claim.SourceVersion, claim.Fingerprint),
            (key.SourceModule, key.SourceType, key.SourceId, key.SourceVersion, key.Fingerprint));
        var journal = await db.Set<GlJournal>().AsNoTracking().SingleAsync(token);
        var cash = await db.Set<FiCashBookLine>().AsNoTracking().SingleAsync(token);
        Assert.Equal((companyId, setup.BankId, lines[1].AccountId, journal.Id, lines[1].Id, key.Id,
                BusinessDate, journal.CreatedAt, 0m, 12_345.6789m, "TWD"),
            (cash.CompanyId, cash.FundAccountId, cash.GlAccountId, cash.JournalId, cash.JournalLineId, cash.SourceKeyId,
                cash.BusinessDate, cash.PostedAt, cash.Debit, cash.Credit, cash.BaseCurrency));
        await using var raw = database.CreateRawContext();
        foreach (var table in new[] { "ap_posted_payable", "ap_payment_settlement", "ap_payment_allocation" })
            Assert.Equal(0, await raw.Database.SqlQueryRaw<int>(
                $"SELECT COUNT(*) AS [Value] FROM dbo.{table} WHERE company_id={companyId}").SingleAsync(token));
    }

    [Fact]
    public async Task SamePurchasePaymentClaimReplaysUnchangedAndAnotherSupplierVersionOrFingerprintConflicts()
    {
        // FI-AP-PAY-POST-002（BR-FI-167）：同版本／指紋重放 changed=false、回原 ID、不新增 GL；
        // 其他供應商、版本或指紋 409 SOURCE_CONFLICT，皆不寫列。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = PurchasePaymentPostingProvider(companyId);
        var setup = await SeedPurchasePaymentPostingAsync(provider, companyId, token);
        var id = await SavePurchasePaymentAsync(provider, setup.BankId, "PAY-0002", token: token);
        var claim = await PurchasePaymentClaimAsync(provider, id, token);
        var first = await PostPurchasePaymentAsync(provider, claim, commit: true, token);
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted, first.Kind);

        var replay = await PostPurchasePaymentAsync(provider, claim, commit: true, token);
        Assert.Equal((PurchasePaymentPostingOutcomeKind.Unchanged, false, 200), (replay.Kind, replay.Changed, replay.HttpStatus));
        Assert.Equal(first.Receipt, replay.Receipt);

        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider, claim with { SourceVersion = claim.SourceVersion + 1 }, true, token),
            409, PurchasePaymentPostingErrors.SourceConflict);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider,
            claim with { Fingerprint = PurchasePaymentFingerprint.Prefix + new string('a', 64) }, true, token),
            409, PurchasePaymentPostingErrors.SourceConflict);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider, claim with { SupplierId = 902 }, true, token),
            409, PurchasePaymentPostingErrors.SourceConflict);
        Assert.Equal((1, 1, 2, 1), await PurchasePaymentPostingCountsAsync(companyId, token));
        Assert.Equal(1, await CashLineCountAsync(companyId, token));
    }

    [Fact]
    public async Task UnapprovedStaleForeignMalformedAndMissingPaymentsAreRejectedWithoutRows()
    {
        // FI-AP-PAY-POST-003（狀態／衝突／權限／非法輸入）：Draft／Pending／Rejected 422 NOT_POSTABLE；舊指紋或其他供應商 409 MISMATCH；
        // 外幣單據 422 INVALID_SOURCE；其他公司命令與不存在 ID 404；非正 ID 或非標準指紋 400；呼叫者交易保持開啟、無列。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = PurchasePaymentPostingProvider(companyId);
        var setup = await SeedPurchasePaymentPostingAsync(provider, companyId, token);
        foreach (var (status, reference) in new[]
                 {
                     (PurchasePaymentDocumentStatus.Draft, "D-1"), (PurchasePaymentDocumentStatus.Pending, "P-1"),
                     (PurchasePaymentDocumentStatus.Rejected, "R-1")
                 })
        {
            var draftId = await SavePurchasePaymentAsync(provider, setup.BankId, reference, status: status, token: token);
            AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider,
                await PurchasePaymentClaimAsync(provider, draftId, token), true, token),
                422, PurchasePaymentPostingErrors.SourceNotPostable);
        }

        var id = await SavePurchasePaymentAsync(provider, setup.BankId, "A-1", token: token);
        var claim = await PurchasePaymentClaimAsync(provider, id, token);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider,
            claim with { Fingerprint = PurchasePaymentFingerprint.Prefix + new string('b', 64) }, true, token),
            409, PurchasePaymentPostingErrors.SourceMismatch);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider, claim with { SupplierId = 902 }, true, token),
            409, PurchasePaymentPostingErrors.SourceMismatch);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider, claim with { SourceVersion = claim.SourceVersion + 1 }, true, token),
            409, PurchasePaymentPostingErrors.SourceMismatch);

        var usdId = await SavePurchasePaymentAsync(provider, setup.UsdBankId, "USD-1", currency: "USD", token: token);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider,
            await PurchasePaymentClaimAsync(provider, usdId, token), true, token),
            422, PurchasePaymentPostingErrors.InvalidSource);

        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider, claim with { CompanyId = companyId + 1 }, true, token),
            404, PurchasePaymentPostingErrors.SourceNotFound);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider, claim with { PaymentId = id + 100_000 }, true, token),
            404, PurchasePaymentPostingErrors.SourceNotFound);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider, null, true, token),
            400, PurchasePaymentPostingErrors.InvalidInput);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider, claim with { PaymentId = 0 }, true, token),
            400, PurchasePaymentPostingErrors.InvalidInput);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider, claim with { SupplierId = 0 }, true, token),
            400, PurchasePaymentPostingErrors.InvalidInput);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider, claim with { Fingerprint = " fp" }, true, token),
            400, PurchasePaymentPostingErrors.InvalidInput);

        Assert.Equal((0, 0, 0, 0), await PurchasePaymentPostingCountsAsync(companyId, token));
        Assert.Equal(0, await CashLineCountAsync(companyId, token));
        Assert.Equal(0, await CashLineCountAsync(companyId + 1, token));
        Assert.Equal("Approved", await PurchasePaymentStatusAsync(id, token));
    }

    [Fact]
    public async Task MissingMappingFundLedgerOrPeriodAreNamedRejectionsThatKeepTheCallerTransaction()
    {
        // FI-AP-PAY-POST-004（關聯／主檔）：無映射 422 MAPPING_MISSING；資金帳戶無對應科目 422 FUND_ACCOUNT_INVALID；
        // 映射暫付科目與資金帳戶科目相同 422 ACCOUNT_INVALID line 2；無期間由 GL 422；呼叫者交易仍開啟、無列。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = PurchasePaymentPostingProvider(companyId);
        var setup = await SeedPurchasePaymentPostingAsync(provider, companyId, token, withMap: false);
        var id = await SavePurchasePaymentAsync(provider, setup.BankId, "M-1", token: token);
        var claim = await PurchasePaymentClaimAsync(provider, id, token);

        await using (var scope = provider.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<MyErpDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
            AssertPurchasePaymentRejected(await sp.GetRequiredService<IPurchasePaymentPostingService>()
                .PostInCurrentTransactionAsync(claim, token), 422, PurchasePaymentPostingErrors.MappingMissing);
            Assert.Same(transaction, db.Database.CurrentTransaction);
            Assert.Equal(1, await TranCountAsync(db, token));
            await transaction.RollbackAsync(token);
        }

        await SavePaymentMapAsync(provider, "1102", "2141", token);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider, claim, true, token),
            422, PurchasePaymentPostingErrors.AccountInvalid, 2);
        await SavePaymentMapAsync(provider, "1191", "2141", token);

        var cashBoxId = await SavePurchasePaymentAsync(provider, setup.CashBoxId, "CB-1", token: token);
        AssertPurchasePaymentRejected(await PostPurchasePaymentAsync(provider,
            await PurchasePaymentClaimAsync(provider, cashBoxId, token), true, token),
            422, PurchasePaymentPostingErrors.FundAccountInvalid);

        var lateId = await SavePurchasePaymentAsync(provider, setup.BankId, "LATE-1",
            businessDate: new DateOnly(2027, 1, 5), token: token);
        var late = await PostPurchasePaymentAsync(provider, await PurchasePaymentClaimAsync(provider, lateId, token), true, token);
        Assert.Equal((PurchasePaymentPostingOutcomeKind.Rejected, 422, GlPostingErrors.PeriodMissing),
            (late.Kind, late.HttpStatus, late.ErrorCode));

        Assert.Equal((0, 0, 0, 0), await PurchasePaymentPostingCountsAsync(companyId, token));
        Assert.Equal(0, await CashLineCountAsync(companyId, token));
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted,
            (await PostPurchasePaymentAsync(provider, claim, true, token)).Kind);
    }

    [Fact]
    public async Task PurchasePaymentPostingRequiresACallerTransaction()
    {
        // FI-AP-PAY-POST-005（程式錯誤）：沒有呼叫者交易 → InvalidOperationException，無列。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = PurchasePaymentPostingProvider(companyId);
        var setup = await SeedPurchasePaymentPostingAsync(provider, companyId, token);
        var id = await SavePurchasePaymentAsync(provider, setup.BankId, "NT-1", token: token);
        var claim = await PurchasePaymentClaimAsync(provider, id, token);
        await using var scope = provider.CreateAsyncScope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider
            .GetRequiredService<IPurchasePaymentPostingService>().PostInCurrentTransactionAsync(claim, token));
        Assert.Equal((0, 0, 0, 0), await PurchasePaymentPostingCountsAsync(companyId, token));
    }

    [Fact]
    public async Task SupplierAndPaymentKeysAreHeldExclusivelyByTheCallerTransactionAfterPosting()
    {
        // FI-AP-PAY-POST-006（鎖序，ADR-252）：過帳後在提交前，供應商鍵、付款來源鍵、銀行參考鍵（大寫）皆由呼叫者交易持有。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = PurchasePaymentPostingProvider(companyId);
        var setup = await SeedPurchasePaymentPostingAsync(provider, companyId, token);
        var id = await SavePurchasePaymentAsync(provider, setup.BankId, "Lock-1", token: token);
        var claim = await PurchasePaymentClaimAsync(provider, id, token);
        Assert.Equal(
            [$"ap_supplier:{companyId}:{PaymentSupplierId}", $"ap_payment:{companyId}:{id}",
                $"ap_payment_bank:{companyId}:{setup.BankId}:LOCK-1"],
            new[]
            {
                PurchasePaymentPostingService.SupplierLockResource(companyId, PaymentSupplierId),
                PurchasePaymentPostingService.SourceLockResource(companyId, id),
                PurchasePaymentPostingService.BankLockResource(companyId, setup.BankId, "Lock-1")
            });

        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<MyErpDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted, (await sp.GetRequiredService<IPurchasePaymentPostingService>()
            .PostInCurrentTransactionAsync(claim, token)).Kind);
        var modes = new List<string?>();
        foreach (var resource in new[]
                 {
                     $"ap_supplier:{companyId}:{PaymentSupplierId}", $"ap_payment:{companyId}:{id}",
                     $"ap_payment_bank:{companyId}:{setup.BankId}:LOCK-1"
                 })
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = "SELECT APPLOCK_MODE('public', @resource, 'Transaction')";
            command.Parameters.Add(new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = resource });
            modes.Add((string?)await command.ExecuteScalarAsync(token));
        }
        Assert.Equal(["Exclusive", "Exclusive", "Exclusive"], modes);
        await transaction.RollbackAsync(token);
    }

    [Fact]
    public async Task HeldSupplierOrPaymentKeyTimesOutAsANamedConflictWithoutRowsAndKeepsTheCallerTransaction()
    {
        // FI-AP-PAY-POST-007（競態）：另一連線持有供應商鍵或付款來源鍵 → 409 LOCK_TIMEOUT、無列、呼叫者交易仍開啟；釋放後可過帳。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = PurchasePaymentPostingProvider(companyId, lockTimeoutMilliseconds: 300);
        var setup = await SeedPurchasePaymentPostingAsync(provider, companyId, token);
        var id = await SavePurchasePaymentAsync(provider, setup.BankId, "HELD-1", token: token);
        var claim = await PurchasePaymentClaimAsync(provider, id, token);
        foreach (var heldKey in new[]
                 {
                     PurchasePaymentPostingService.SupplierLockResource(companyId, PaymentSupplierId),
                     PurchasePaymentPostingService.SourceLockResource(companyId, id)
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
                AssertPurchasePaymentRejected(await sp.GetRequiredService<IPurchasePaymentPostingService>()
                    .PostInCurrentTransactionAsync(claim, token), 409, PurchasePaymentPostingErrors.LockTimeout);
                Assert.Same(transaction, db.Database.CurrentTransaction);
                Assert.Equal(1, await TranCountAsync(db, token));
                await transaction.CommitAsync(token);
                await holder.RollbackAsync(token);
            }
        }
        Assert.Equal((0, 0, 0, 0), await PurchasePaymentPostingCountsAsync(companyId, token));
        Assert.Equal(0, await CashLineCountAsync(companyId, token));
        Assert.Equal(PurchasePaymentPostingOutcomeKind.Posted,
            (await PostPurchasePaymentAsync(provider, claim, true, token)).Kind);
    }

    [Fact]
    public async Task TwoConnectionsPostingTheSamePaymentCreateOneSourceAndTheOtherReplays()
    {
        // FI-AP-PAY-POST-008（雙連線競態）：同一付款兩條連線同時過帳 → 一筆 Posted、一筆 Unchanged；只有一個來源列、一張傳票。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = PurchasePaymentPostingProvider(companyId);
        var setup = await SeedPurchasePaymentPostingAsync(provider, companyId, token);
        var id = await SavePurchasePaymentAsync(provider, setup.BankId, "RACE-1", token: token);
        var claim = await PurchasePaymentClaimAsync(provider, id, token);

        var results = await Task.WhenAll(
            Task.Run(() => PostPurchasePaymentAsync(provider, claim, commit: true, token), token),
            Task.Run(() => PostPurchasePaymentAsync(provider, claim, commit: true, token), token));
        Assert.Equal([PurchasePaymentPostingOutcomeKind.Posted, PurchasePaymentPostingOutcomeKind.Unchanged],
            results.Select(x => x.Kind).Order().ToArray());
        Assert.Equal(results[0].Receipt, results[1].Receipt);
        Assert.Equal((1, 1, 2, 1), await PurchasePaymentPostingCountsAsync(companyId, token));
        Assert.Equal(1, await CashLineCountAsync(companyId, token));
    }
}
