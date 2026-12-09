using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.MasterData.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// FI-OC-POST-001～008（WU-FI-007a4，ADR-258）：<see cref="IOtherCollectionPostingService"/> 在呼叫者交易內以真實 SQL
/// 把已存其他收款（Draft／Pending）過帳：借資金帳戶對應科目、貸對照收入科目同額，寫 <c>ar_other_collection_source</c>
/// 與現金帳借方 <c>fi_cash_book_line</c>（WU-FI-010a2o2），並把單據轉 Posted。不建立 AR 應收、收款分配、未分配收款或信用占用。
/// 重放、指紋／版本衝突、類別／資金帳戶／對照／科目／期間拒絕、呼叫者回滾、雙連線競態與鎖逾時。
/// 對照列以 EF 直接寫入（維護 API 屬 007b 以後）。
/// </summary>
public sealed partial class FinancePostingServiceTests
{
    private ServiceProvider OtherCollectionPostingProvider(long companyId, int lockTimeoutMilliseconds = 15_000) =>
        Provider(companyId, mapping: null, services =>
        {
            services.AddSingleton(new OtherCollectionActor());
            services.AddScoped<MyERP.Shared.Security.ICurrentAuthorization, OtherCollectionAuthorization>();
            services.AddScoped<MyERP.Shared.Numbering.INumberGenerator, OtherCollectionNumbers>();
            services.AddScoped<IOtherCollectionPostingService>(sp =>
            {
                var service = ActivatorUtilities.CreateInstance<OtherCollectionPostingService>(sp);
                service.LockTimeoutMilliseconds = lockTimeoutMilliseconds;
                return service;
            });
        });

    /// <summary>其他收款種子＋MISCINC → 4901 對照；回傳 setup。</summary>
    private static async Task<OtherCollectionSetup> SeedOtherCollectionPostingAsync(ServiceProvider provider,
        long companyId, CancellationToken token, bool withMap = true)
    {
        var setup = await SeedOtherCollectionAsync(provider, companyId, token);
        if (withMap)
            await SaveOtherCollectionMapAsync(provider, setup.MiscId, setup.IncomeLedgerId, token);
        return setup;
    }

    /// <summary>新增或改寫（版本遞增）一個收入類別對照列。</summary>
    private static async Task SaveOtherCollectionMapAsync(ServiceProvider provider, long categoryId, long accountId,
        CancellationToken token)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var row = await db.Set<OtherCollectionAccountMapping>()
            .SingleOrDefaultAsync(x => x.IncomeCategoryId == categoryId, token);
        if (row is null)
            db.Add(new OtherCollectionAccountMapping { IncomeCategoryId = categoryId, IncomeAccountId = accountId });
        else
            row.IncomeAccountId = accountId;
        await db.SaveChangesAsync(token);
    }

    /// <summary>依目前已存單據組成呼叫者主張（版本＋指紋）。</summary>
    private static async Task<OtherCollectionPostingCommand> OtherCollectionClaimAsync(ServiceProvider provider, long id,
        CancellationToken token)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var document = await db.Set<OtherCollectionDocument>().AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(x => x.Id == id, token);
        return new(document.CompanyId, document.Id, document.Version, OtherCollectionFingerprint.Create(document));
    }

    private static async Task<OtherCollectionPostingResult> PostOtherCollectionAsync(ServiceProvider provider,
        OtherCollectionPostingCommand? command, bool commit, CancellationToken token)
    {
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<MyErpDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        var result = await sp.GetRequiredService<IOtherCollectionPostingService>()
            .PostInCurrentTransactionAsync(command, token);
        if (db.Database.CurrentTransaction is null)
            return result;
        if (commit)
            await transaction.CommitAsync(token);
        else
            await transaction.RollbackAsync(token);
        return result;
    }

    /// <summary>其他收款來源、GL 傳票、分錄、來源鍵與現金帳列數。</summary>
    private async Task<(int Sources, int Journals, int Lines, int Keys, int Cash)> OtherCollectionPostingCountsAsync(
        long companyId, CancellationToken token)
    {
        await using var db = database.CreateRawContext();
        var sources = await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.ar_other_collection_source WHERE company_id={companyId}").SingleAsync(token);
        var (keys, journals, lines) = await CountsAsync(companyId, token);
        return (sources, journals, lines, keys, await CashLineCountAsync(companyId, token));
    }

    private async Task<(string Status, int Version)> OtherCollectionStateAsync(long id, CancellationToken token)
    {
        await using var db = database.CreateRawContext();
        var status = await db.Database.SqlQuery<string>(
            $"SELECT status AS [Value] FROM dbo.ar_other_collection_doc WHERE id={id}").SingleAsync(token);
        var version = await db.Database.SqlQuery<int>(
            $"SELECT version AS [Value] FROM dbo.ar_other_collection_doc WHERE id={id}").SingleAsync(token);
        return (status, version);
    }

    private static void AssertOtherCollectionRejected(OtherCollectionPostingResult result, int status, string? code,
        int? line = null)
    {
        Assert.Equal((OtherCollectionPostingOutcomeKind.Rejected, false, status, code, line),
            (result.Kind, result.Changed, result.HttpStatus, result.ErrorCode, result.InvalidLine));
        Assert.Null(result.Receipt);
    }

    private static async Task SetAccountActiveAsync(ServiceProvider provider, long accountId, bool active,
        CancellationToken token)
    {
        await using var scope = provider.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var row = await db.Set<Account>().AsNoTracking().SingleAsync(x => x.Id == accountId, token);
        await accounts.UpdateAsync(row.Id, row.Name, BalanceDirection.Credit, active, row.Version, token);
    }

    [Fact]
    public async Task OtherCollectionPostsBankDebitIncomeCreditSourceCashLineAndPostedStatusOnlyWhenTheCallerCommits()
    {
        // FI-OC-POST-001（正常，BR-FI-053／055）：借 1102／貸 4901 同額；來源列快照類別、收入科目 ID、對照版本、存入參考；
        // 現金帳借方一列；單據 Posted；呼叫者回滾不留列；不產生 AR 應收、收款分配、收款（未分配）或信用占用。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionPostingProvider(companyId);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var draft = await OtherCollectionAsync(provider,
            s => s.CreateAsync(OtherCollectionInput(setup, amount: 12_345.6789m), token));
        var claim = await OtherCollectionClaimAsync(provider, draft.Id, token);
        Assert.StartsWith(OtherCollectionFingerprint.Prefix, claim.Fingerprint, StringComparison.Ordinal);

        var rolledBack = await PostOtherCollectionAsync(provider, claim, commit: false, token);
        Assert.Equal((OtherCollectionPostingOutcomeKind.Posted, true, 200),
            (rolledBack.Kind, rolledBack.Changed, rolledBack.HttpStatus));
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));
        Assert.Equal(("Draft", 1), await OtherCollectionStateAsync(draft.Id, token));

        var posted = await PostOtherCollectionAsync(provider, claim, commit: true, token);
        Assert.Equal((OtherCollectionPostingOutcomeKind.Posted, true, 200, (string?)null),
            (posted.Kind, posted.Changed, posted.HttpStatus, posted.ErrorCode));
        var receipt = Assert.IsType<OtherCollectionPostingReceipt>(posted.Receipt);
        Assert.Equal((companyId, draft.Id, 1, claim.Fingerprint, BusinessDate, setup.MiscId, setup.IncomeLedgerId, 1,
                setup.BankId, "DP-0001", "TWD", 12_345.6789m),
            (receipt.CompanyId, receipt.CollectionId, receipt.SourceVersion, receipt.Fingerprint, receipt.BusinessDate,
                receipt.IncomeCategoryId, receipt.IncomeAccountId, receipt.MappingVersion, receipt.BankAccountId,
                receipt.BankReference, receipt.BaseCurrency, receipt.Amount));
        Assert.Equal((1, 1, 2, 1, 1), await OtherCollectionPostingCountsAsync(companyId, token));
        Assert.Equal(("Posted", 2), await OtherCollectionStateAsync(draft.Id, token));

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var row = await db.Set<OtherCollectionSource>().AsNoTracking().SingleAsync(token);
        Assert.Equal((receipt.SourceRowId, "OtherCollection", draft.Id, receipt.JournalId, 12_345.6789m, "TWD"),
            (row.Id, row.SourceType, row.SourceId, row.GlJournalId, row.Amount, row.BaseCurrency));
        var lines = await db.Set<GlJournalLine>().AsNoTracking().OrderBy(x => x.Sequence).ToListAsync(token);
        Assert.Equal([("1102", 12_345.6789m, 0m), ("4901", 0m, 12_345.6789m)],
            lines.Select(x => (x.AccountCode, x.Debit, x.Credit)).ToArray());
        Assert.All(lines, x => Assert.Equal((receipt.JournalId, 1), (x.JournalId, x.MappingVersion)));
        var key = await db.Set<GlSourceKey>().AsNoTracking().SingleAsync(token);
        Assert.Equal(("FI", "OtherCollection", draft.Id, 1, claim.Fingerprint),
            (key.SourceModule, key.SourceType, key.SourceId, key.SourceVersion, key.Fingerprint));
        var journal = await db.Set<GlJournal>().AsNoTracking().SingleAsync(token);
        Assert.Equal(("TWD", 12_345.6789m, 12_345.6789m, BusinessDate),
            (journal.BaseCurrency, journal.TotalDebit, journal.TotalCredit, journal.BusinessDate));
        var cash = await db.Set<FiCashBookLine>().AsNoTracking().SingleAsync(token);
        Assert.Equal((setup.BankId, lines[0].AccountId, journal.Id, lines[0].Id, key.Id,
                BusinessDate, journal.CreatedAt, 12_345.6789m, 0m, "TWD"),
            (cash.FundAccountId, cash.GlAccountId, cash.JournalId, cash.JournalLineId, cash.SourceKeyId,
                cash.BusinessDate, cash.PostedAt, cash.Debit, cash.Credit, cash.BaseCurrency));
        // 只有傳票與來源（第 1、6 欄），AR 應收、分配、收款、信用占用皆 0（BR-FI-055）。
        Assert.Equal((1, 0, 0, 0, 0, 1), await OtherCollectionLedgerAsync(companyId, token));

        var detail = await OtherCollectionAsync(provider, s => s.GetAsync(draft.Id, token));
        Assert.Equal((OtherCollectionDocumentStatus.Posted, (long?)receipt.JournalId), (detail.Status, detail.JournalId));
    }

    [Fact]
    public async Task SameOtherCollectionClaimReplaysUnchangedAndAnotherVersionOrFingerprintConflicts()
    {
        // FI-OC-POST-002（BR-FI-054／056）：同版本／指紋重放 changed=false、回原 ID、不新增 GL／現金帳、不改單據；
        // 其他版本或指紋 409 SOURCE_CONFLICT；已過帳單據不可再修改或刪除（422）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionPostingProvider(companyId);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup), token));
        var claim = await OtherCollectionClaimAsync(provider, draft.Id, token);
        var first = await PostOtherCollectionAsync(provider, claim, true, token);
        Assert.Equal(OtherCollectionPostingOutcomeKind.Posted, first.Kind);
        var state = await OtherCollectionStateAsync(draft.Id, token);

        var replay = await PostOtherCollectionAsync(provider, claim, true, token);
        Assert.Equal(new OtherCollectionPostingResult(OtherCollectionPostingOutcomeKind.Unchanged, false, 200,
            Receipt: first.Receipt), replay);
        Assert.Equal(state, await OtherCollectionStateAsync(draft.Id, token));
        Assert.Equal((1, 1, 2, 1, 1), await OtherCollectionPostingCountsAsync(companyId, token));

        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider,
            claim with { Fingerprint = "FI-OTHER-COLLECTION-v1:x" }, true, token), 409,
            OtherCollectionPostingErrors.SourceConflict);
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider, claim with { SourceVersion = 2 }, true,
            token), 409, OtherCollectionPostingErrors.SourceConflict);
        var edit = await Assert.ThrowsAsync<BusinessRuleException>(() => OtherCollectionAsync(provider,
            s => s.ReplaceAsync(draft.Id, state.Version, OtherCollectionInput(setup, amount: 1m), token)));
        Assert.Equal(OtherCollectionDocumentErrors.InvalidStatus, edit.ErrorCode);
        var delete = await Assert.ThrowsAsync<BusinessRuleException>(() => OtherCollectionAsync(provider,
            s => s.DeleteAsync(draft.Id, state.Version, token)));
        Assert.Equal(OtherCollectionDocumentErrors.InvalidStatus, delete.ErrorCode);
        Assert.Equal((1, 1, 2, 1, 1), await OtherCollectionPostingCountsAsync(companyId, token));
    }

    [Fact]
    public async Task OtherCollectionStateClaimIdentityAndInputAreCheckedBeforeAnyRowIsWritten()
    {
        // FI-OC-POST-003（狀態／主張／身分）：Pending 可過帳；舊版本或指紋 409 SOURCE_MISMATCH；Rejected 與已刪除 422；
        // 不存在、其他公司的單據或命令 404；格式錯誤 400；全部零列。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionPostingProvider(companyId);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);

        var stale = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "S-1"), token));
        var staleClaim = await OtherCollectionClaimAsync(provider, stale.Id, token);
        await OtherCollectionAsync(provider, s => s.ReplaceAsync(stale.Id, 1, OtherCollectionInput(setup, "S-1", 301m), token));
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider, staleClaim, true, token), 409,
            OtherCollectionPostingErrors.SourceMismatch);
        var fresh = await OtherCollectionClaimAsync(provider, stale.Id, token);
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider,
            fresh with { Fingerprint = staleClaim.Fingerprint }, true, token), 409,
            OtherCollectionPostingErrors.SourceMismatch);

        var rejected = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "S-2"), token));
        await SetOtherCollectionStatusAsync(rejected.Id, "Rejected");
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider,
            await OtherCollectionClaimAsync(provider, rejected.Id, token), true, token), 422,
            OtherCollectionPostingErrors.SourceNotPostable);
        var deleted = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "S-3"), token));
        await OtherCollectionAsync(provider, s => s.DeleteAsync(deleted.Id, 1, token));
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider,
            await OtherCollectionClaimAsync(provider, deleted.Id, token), true, token), 422,
            OtherCollectionPostingErrors.SourceNotPostable);

        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider, fresh with { CollectionId = 987_654_321 },
            true, token), 404, OtherCollectionPostingErrors.SourceNotFound);
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider, fresh with { CompanyId = companyId + 1 },
            true, token), 404, OtherCollectionPostingErrors.SourceNotFound);
        var otherCompany = NewCompany();
        await using (var other = OtherCollectionPostingProvider(otherCompany))
        {
            var otherSetup = await SeedOtherCollectionPostingAsync(other, otherCompany, token);
            var foreign = await OtherCollectionAsync(other, s => s.CreateAsync(OtherCollectionInput(otherSetup, "F-1"), token));
            var foreignClaim = await OtherCollectionClaimAsync(other, foreign.Id, token);
            AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider,
                foreignClaim with { CompanyId = companyId }, true, token), 404, OtherCollectionPostingErrors.SourceNotFound);
        }
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider, fresh with { Fingerprint = " x" }, true,
            token), 400, OtherCollectionPostingErrors.InvalidInput);
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider, fresh with { SourceVersion = 0 }, true,
            token), 400, OtherCollectionPostingErrors.InvalidInput);
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider, null, true, token), 400,
            OtherCollectionPostingErrors.InvalidInput);
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));

        // Pending（SYS 最終審批的呼叫點）可過帳。
        await SetOtherCollectionStatusAsync(stale.Id, "Pending");
        var pending = await PostOtherCollectionAsync(provider, await OtherCollectionClaimAsync(provider, stale.Id, token),
            true, token);
        Assert.Equal((OtherCollectionPostingOutcomeKind.Posted, 301m), (pending.Kind, pending.Receipt!.Amount));
        Assert.Equal("Posted", (await OtherCollectionStateAsync(stale.Id, token)).Status);
    }

    [Fact]
    public async Task IncomeCategoryFundMappingAndExcludedAccountsAreNamedRejectionsThatKeepTheCallerTransaction()
    {
        // FI-OC-POST-004（BR-FI-052／055）：缺對照 422 MAPPING_MISSING；對照到 AR 控制（資產）、未分配收款清算（負債）、
        // 有子科目、停用收入科目、不存在科目 422 ACCOUNT_INVALID 第 2 行（貸方）；類別停用或改成費用類別 422 CATEGORY_INVALID；
        // 資金帳戶停用 422；呼叫者交易仍開啟、零列。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionPostingProvider(companyId);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token, withMap: false);
        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup), token));
        var claim = await OtherCollectionClaimAsync(provider, draft.Id, token);

        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider, claim, true, token), 422,
            OtherCollectionPostingErrors.MappingMissing);

        var inactiveIncome = await CreateAccountAsync(provider, "4902", "4", token);
        await SetAccountActiveAsync(provider, inactiveIncome, false, token);
        long arControl, unapplied, parentRevenue;
        await using (var scope = provider.CreateAsyncScope())
        {
            var chart = scope.ServiceProvider.GetRequiredService<IChartOfAccounts>();
            arControl = (await chart.FindAsync("1131", token))!.Id;
            unapplied = (await chart.FindAsync("2191", token))!.Id;
            parentRevenue = (await chart.FindAsync("4", token))!.Id;
        }
        foreach (var account in new[] { arControl, unapplied, parentRevenue, inactiveIncome, 987_654_321L })
        {
            await SaveOtherCollectionMapAsync(provider, setup.MiscId, account, token);
            AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider, claim, true, token), 422,
                OtherCollectionPostingErrors.AccountInvalid, 2);
        }
        await SaveOtherCollectionMapAsync(provider, setup.MiscId, setup.IncomeLedgerId, token);

        await using (var scope = provider.CreateAsyncScope())
        {
            var categories = scope.ServiceProvider.GetRequiredService<IncomeExpenseCategoryService>();
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            var category = await db.Set<IncomeExpenseCategory>().AsNoTracking().SingleAsync(x => x.Id == setup.MiscId, token);
            await categories.UpdateAsync(category.Id, category.Name, category.LedgerAccountId, false, category.Version, token);
        }
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider, claim, true, token), 422,
            OtherCollectionPostingErrors.CategoryInvalid);
        await using (var scope = provider.CreateAsyncScope())
        {
            var categories = scope.ServiceProvider.GetRequiredService<IncomeExpenseCategoryService>();
            var funds = scope.ServiceProvider.GetRequiredService<FundAccountService>();
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            var category = await db.Set<IncomeExpenseCategory>().AsNoTracking().SingleAsync(x => x.Id == setup.MiscId, token);
            await categories.UpdateAsync(category.Id, category.Name, category.LedgerAccountId, true, category.Version, token);
            var fund = await db.Set<FundAccount>().AsNoTracking().SingleAsync(x => x.Id == setup.BankId, token);
            await funds.UpdateAsync(fund.Id, fund.Name, new(FundAccountType.Bank, "Mega", "001", fund.LedgerAccountId),
                false, fund.Version, token);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<MyErpDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
            AssertOtherCollectionRejected(await sp.GetRequiredService<IOtherCollectionPostingService>()
                .PostInCurrentTransactionAsync(claim, token), 422, OtherCollectionPostingErrors.FundAccountInvalid);
            Assert.Same(transaction, db.Database.CurrentTransaction);
            await transaction.CommitAsync(token);
        }
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));
        Assert.Equal(("Draft", 1), await OtherCollectionStateAsync(draft.Id, token));

        await using (var scope = provider.CreateAsyncScope())
        {
            var funds = scope.ServiceProvider.GetRequiredService<FundAccountService>();
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            var fund = await db.Set<FundAccount>().AsNoTracking().SingleAsync(x => x.Id == setup.BankId, token);
            await funds.UpdateAsync(fund.Id, fund.Name, new(FundAccountType.Bank, "Mega", "001", fund.LedgerAccountId),
                true, fund.Version, token);
        }

        // 已存 Draft 的類別被改成費用類別（繞過 Draft 服務）→ 422 CATEGORY_INVALID，不借用費用對照。
        var expense = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "EXP-1"), token));
        await using (var raw = database.CreateRawContext())
            await raw.Database.ExecuteSqlAsync(
                $"UPDATE dbo.ar_other_collection_doc SET income_category_id={setup.CourierId} WHERE id={expense.Id}", token);
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider,
            await OtherCollectionClaimAsync(provider, expense.Id, token), true, token), 422,
            OtherCollectionPostingErrors.CategoryInvalid);
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));

        var posted = await PostOtherCollectionAsync(provider, claim, true, token);
        Assert.Equal((OtherCollectionPostingOutcomeKind.Posted, 6), (posted.Kind, posted.Receipt!.MappingVersion));
    }

    [Fact]
    public async Task ClosedOrMissingPeriodRejectsOtherCollectionAndLaterMappingChangesDoNotRewriteHistory()
    {
        // FI-OC-POST-005（BR-FI-053／056）：保存日期無期間 422 PERIOD_MISSING、期間關閉 422 PERIOD_CLOSED，零列；
        // 過帳後改對照（新版本）不改已存來源快照、現金帳與傳票；已存來源不可改寫（觸發器 51073）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionPostingProvider(companyId);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var future = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "P-1") with { BusinessDate = new DateOnly(2027, 1, 5) }, token));
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider,
            await OtherCollectionClaimAsync(provider, future.Id, token), true, token), 422, GlPostingErrors.PeriodMissing);

        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "P-2"), token));
        var claim = await OtherCollectionClaimAsync(provider, draft.Id, token);
        await using (var scope = provider.CreateAsyncScope())
        {
            var periods = scope.ServiceProvider.GetRequiredService<GlPeriodWriteService>();
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            var period = await db.Set<GlPeriod>().AsNoTracking().SingleAsync(token);
            await periods.UpdateAsync(companyId, period.Id, period.Version, period.StartDate, period.EndDate, false, token);
        }
        AssertOtherCollectionRejected(await PostOtherCollectionAsync(provider, claim, true, token), 422,
            GlPostingErrors.PeriodClosed);
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));
        await using (var scope = provider.CreateAsyncScope())
        {
            var periods = scope.ServiceProvider.GetRequiredService<GlPeriodWriteService>();
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            var period = await db.Set<GlPeriod>().AsNoTracking().SingleAsync(token);
            await periods.UpdateAsync(companyId, period.Id, period.Version, period.StartDate, period.EndDate, true, token);
        }

        var posted = await PostOtherCollectionAsync(provider, claim, true, token);
        Assert.Equal(OtherCollectionPostingOutcomeKind.Posted, posted.Kind);
        var otherIncome = await CreateAccountAsync(provider, "4903", "4", token);
        await SaveOtherCollectionMapAsync(provider, setup.MiscId, otherIncome, token);

        await using var check = provider.CreateAsyncScope();
        var dbCheck = check.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var row = await dbCheck.Set<OtherCollectionSource>().AsNoTracking().SingleAsync(token);
        Assert.Equal((setup.IncomeLedgerId, 1), (row.IncomeAccountId, row.MappingVersion));
        Assert.Equal(setup.BankId, (await dbCheck.Set<FiCashBookLine>().AsNoTracking().SingleAsync(token)).FundAccountId);
        Assert.Equal(2, (await dbCheck.Set<OtherCollectionAccountMapping>().AsNoTracking().SingleAsync(token)).Version);
        Assert.Equal("4901", (await dbCheck.Set<GlJournalLine>().AsNoTracking().OrderBy(x => x.Sequence).LastAsync(token)).AccountCode);
        await using var raw = database.CreateRawContext();
        var error = await Assert.ThrowsAsync<SqlException>(() => raw.Database.ExecuteSqlAsync(
            $"UPDATE dbo.ar_other_collection_source SET income_account_id={otherIncome} WHERE id={row.Id}", token));
        Assert.Equal(51073, error.Number);
    }

    [Fact]
    public async Task OtherCollectionPostingNeedsACallerTransactionAndACallerFailureRollsEverythingBack()
    {
        // FI-OC-POST-006（BR-FI-053）：無交易是程式錯誤；過帳後呼叫者（SYS／稽核）失敗回滾 → 來源、傳票、GL 來源鍵、
        // 現金帳、Posted 狀態全部還原，之後以同一主張可再過帳。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionPostingProvider(companyId);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup), token));
        var claim = await OtherCollectionClaimAsync(provider, draft.Id, token);

        await using (var scope = provider.CreateAsyncScope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider
                .GetRequiredService<IOtherCollectionPostingService>().PostInCurrentTransactionAsync(claim, token));
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<MyErpDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
            var result = await sp.GetRequiredService<IOtherCollectionPostingService>().PostInCurrentTransactionAsync(claim, token);
            Assert.Equal(OtherCollectionPostingOutcomeKind.Posted, result.Kind);
            // 呼叫者後續寫入失敗（模擬 SYS 審批記錄違反約束）→ 整筆回滾。
            await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync(
                "UPDATE dbo.ar_other_collection_doc SET amount = -1 WHERE id = {0}", [draft.Id], token));
            await transaction.RollbackAsync(token);
        }
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));
        Assert.Equal(("Draft", 1), await OtherCollectionStateAsync(draft.Id, token));

        var again = await PostOtherCollectionAsync(provider, claim, true, token);
        Assert.Equal((OtherCollectionPostingOutcomeKind.Posted, true), (again.Kind, again.Changed));
        Assert.Equal((1, 1, 2, 1, 1), await OtherCollectionPostingCountsAsync(companyId, token));
    }

    [Fact]
    public async Task TwoConnectionsPostingTheSameOtherCollectionSerializeIntoOnePostingAndOneUnchangedReplay()
    {
        // FI-OC-POST-007（雙連線競態，BR-FI-053／054）：外部連線先持有存入參考鍵（大小寫不敏感），兩條連線同時以同一主張
        // 過帳並在鍵上等待；釋放後一條 Posted、另一條在鎖後看見已提交來源 → Unchanged，只有一張傳票、一個來源列、一列現金帳。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionPostingProvider(companyId);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "RACE-1"), token));
        var claim = await OtherCollectionClaimAsync(provider, draft.Id, token);

        var (holder, held) = await HoldAppLockAsync(
            OtherCollectionPostingService.BankLockResource(companyId, setup.BankId, "race-1"), token);
        var a = Task.Run(() => PostOtherCollectionAsync(provider, claim, true, token), token);
        var b = Task.Run(() => PostOtherCollectionAsync(provider, claim, true, token), token);
        await Task.WhenAny(Task.WhenAll(a, b), Task.Delay(TimeSpan.FromMilliseconds(700), token));
        Assert.False(a.IsCompleted || b.IsCompleted, "both connections must wait on the deposit-reference key");
        await held.RollbackAsync(token);
        await holder.DisposeAsync();

        var results = new[] { await a.WaitAsync(RaceTimeout, token), await b.WaitAsync(RaceTimeout, token) };
        Assert.Equal([OtherCollectionPostingOutcomeKind.Posted, OtherCollectionPostingOutcomeKind.Unchanged],
            results.Select(x => x.Kind).Order().ToArray());
        Assert.Equal(results[0].Receipt, results[1].Receipt);
        Assert.Equal((1, 1, 2, 1, 1), await OtherCollectionPostingCountsAsync(companyId, token));
        Assert.Equal("Posted", (await OtherCollectionStateAsync(draft.Id, token)).Status);
    }

    [Fact]
    public async Task HeldDepositReferenceOrSourceKeyTimesOutAs409AndKeepsTheCallerTransaction()
    {
        // FI-OC-POST-008（鎖逾時）：另一交易持有存入參考鍵或來源鍵 → 409 LOCK_TIMEOUT、呼叫者交易仍開啟、零列；釋放後可過帳。
        // 其他付款的提款參考鍵（同資金帳戶、同參考）不阻擋其他收款。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionPostingProvider(companyId, lockTimeoutMilliseconds: 300);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "LOCK-1"), token));
        var claim = await OtherCollectionClaimAsync(provider, draft.Id, token);

        foreach (var resource in new[]
                 {
                     OtherCollectionPostingService.BankLockResource(companyId, setup.BankId, "LOCK-1"),
                     OtherCollectionPostingService.SourceLockResource(companyId, draft.Id),
                 })
        {
            var (holder, held) = await HoldAppLockAsync(resource, token);
            await using (var scope = provider.CreateAsyncScope())
            {
                var sp = scope.ServiceProvider;
                var db = sp.GetRequiredService<MyErpDbContext>();
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
                AssertOtherCollectionRejected(await sp.GetRequiredService<IOtherCollectionPostingService>()
                    .PostInCurrentTransactionAsync(claim, token), 409, OtherCollectionPostingErrors.LockTimeout);
                Assert.Same(transaction, db.Database.CurrentTransaction);
                await transaction.RollbackAsync(token);
            }
            await held.RollbackAsync(token);
            await holder.DisposeAsync();
        }
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));

        var (paymentHolder, paymentHeld) = await HoldAppLockAsync(
            OtherPaymentPostingService.BankLockResource(companyId, setup.BankId, "LOCK-1"), token);
        try
        {
            Assert.Equal(OtherCollectionPostingOutcomeKind.Posted,
                (await PostOtherCollectionAsync(provider, claim, true, token)).Kind);
        }
        finally
        {
            await paymentHeld.RollbackAsync(token);
            await paymentHolder.DisposeAsync();
        }
    }
}
