using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Numbering;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// FI-OC-DOC-001～007（WU-FI-007a3）：其他收款 Draft <c>ar_other_collection_doc</c> 與
/// <see cref="OtherCollectionDocumentService"/> 的建立／修改／軟刪除／明細，對真實 SQL。MD 收入類別、資金帳戶與科目為真實種子
/// （經 MD 公開契約核對）；SYS 單號與授權以測試替身注入。Draft 不建立任何 GL、AR 應收或信用曝險（BR-FI-051/055）。
/// </summary>
public sealed partial class FinancePostingServiceTests
{
    private static readonly string[] AllOtherCollectionPermissions =
        ["AR.OTHER_COLLECTION.VIEW", "AR.OTHER_COLLECTION.CREATE", "AR.OTHER_COLLECTION.EDIT", "AR.OTHER_COLLECTION.DELETE"];

    private sealed class OtherCollectionActor
    {
        public string[] Permissions = AllOtherCollectionPermissions;
        public int Numbers;
    }

    private sealed class OtherCollectionAuthorization(OtherCollectionActor actor, ICurrentCompany company)
        : ICurrentAuthorization
    {
        public Task<UserCompanyAuthorization?> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult<UserCompanyAuthorization?>(new UserCompanyAuthorization(7, company.CompanyId ?? 0, null, null,
                false, actor.Permissions.ToDictionary(x => x, _ => DataScope.Company)));
    }

    private sealed class OtherCollectionNumbers(OtherCollectionActor actor) : INumberGenerator
    {
        public Task<string> NextAsync(string documentType, DateOnly documentDate, CancellationToken cancellationToken = default)
        {
            Assert.Equal(OtherCollectionDocumentService.DocumentType, documentType);
            return Task.FromResult($"OC{documentDate:yyyyMM}{Interlocked.Increment(ref actor.Numbers):0000}");
        }
    }

    private sealed record OtherCollectionSetup(long BankId, long UsdBankId, long MiscId, long InsuranceId, long CourierId,
        long IncomeLedgerId);

    private ServiceProvider OtherCollectionProvider(long companyId, OtherCollectionActor actor) =>
        Provider(companyId, mapping: null, services =>
        {
            services.AddSingleton(actor);
            services.AddScoped<ICurrentAuthorization, OtherCollectionAuthorization>();
            services.AddScoped<INumberGenerator, OtherCollectionNumbers>();
        });

    /// <summary>收款種子（BANK1／CASHBOX／BANKUSD、4 Revenue）＋收入科目 4901 與 MD 類別 MISCINC（Income，對應 4901）、
    /// INSREF（Income）、COURIER（Expense）。</summary>
    private static async Task<OtherCollectionSetup> SeedOtherCollectionAsync(ServiceProvider provider, long companyId,
        CancellationToken token)
    {
        var collection = await SeedCollectionAsync(provider, companyId, token, withMap: false);
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var revenue = (await sp.GetRequiredService<IChartOfAccounts>().FindAsync("4", token))!;
        var miscLedger = await sp.GetRequiredService<AccountService>()
            .CreateAsync("4901", "雜項收入", revenue.Id, null, null, token);
        var categories = sp.GetRequiredService<IncomeExpenseCategoryService>();
        var misc = await categories.CreateAsync("MISCINC", "雜項收入", IncomeExpenseDirection.Income, miscLedger.Id, token);
        var insurance = await categories.CreateAsync("INSREF", "保險理賠", IncomeExpenseDirection.Income, null, token);
        var courier = await categories.CreateAsync("COURIER", "快遞費", IncomeExpenseDirection.Expense, null, token);
        return new(collection.BankId, collection.UsdBankId, misc.Id, insurance.Id, courier.Id, miscLedger.Id);
    }

    private static OtherCollectionDocumentInput OtherCollectionInput(OtherCollectionSetup setup, string? reference = "DP-0001",
        decimal amount = 300m, string? payer = "富邦產險", long? categoryId = null, long? bankId = null,
        string? remark = null) =>
        new(payer, categoryId ?? setup.MiscId, bankId ?? setup.BankId, reference, BusinessDate, amount, remark);

    private static async Task<T> OtherCollectionAsync<T>(ServiceProvider provider,
        Func<OtherCollectionDocumentService, Task<T>> action)
    {
        await using var scope = provider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<OtherCollectionDocumentService>());
    }

    private static async Task OtherCollectionAsync(ServiceProvider provider,
        Func<OtherCollectionDocumentService, Task> action)
    {
        await using var scope = provider.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<OtherCollectionDocumentService>());
    }

    private async Task<int> OtherCollectionCountAsync(long companyId, bool includeDeleted = false)
    {
        await using var db = database.CreateRawContext();
        var deleted = includeDeleted ? 1 : 0;
        return await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.ar_other_collection_doc WHERE company_id={companyId} AND is_deleted <= {deleted}")
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task SetOtherCollectionStatusAsync(long id, string status)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(
            "UPDATE dbo.ar_other_collection_doc SET status=@s, version=version+1 WHERE id=@id", connection);
        command.Parameters.AddWithValue("@s", status);
        command.Parameters.AddWithValue("@id", id);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>GL 分錄、AR 已過帳應收、收款分配、收款（未分配）、信用占用與其他收款來源的列數（Draft 必須全為 0）。</summary>
    private async Task<(int Journals, int Receivables, int Allocations, int Receipts, int Credit, int Sources)>
        OtherCollectionLedgerAsync(
        long companyId, CancellationToken token)
    {
        await using var db = database.CreateRawContext();
        async Task<int> Count(FormattableString sql) => await db.Database.SqlQuery<int>(sql).SingleAsync(token);
        return (await Count($"SELECT COUNT(*) AS [Value] FROM dbo.gl_journal WHERE company_id={companyId}"),
            await Count($"SELECT COUNT(*) AS [Value] FROM dbo.ar_posted_receivable WHERE company_id={companyId}"),
            await Count($"SELECT COUNT(*) AS [Value] FROM dbo.ar_collection_allocation WHERE company_id={companyId}"),
            await Count($"SELECT COUNT(*) AS [Value] FROM dbo.ar_collection_receipt WHERE company_id={companyId}"),
            await Count($"SELECT COUNT(*) AS [Value] FROM dbo.ar_credit_allocation WHERE company_id={companyId}"),
            await Count($"SELECT COUNT(*) AS [Value] FROM dbo.ar_other_collection_source WHERE company_id={companyId}"));
    }

    [Fact]
    public async Task OtherCollectionDraftIsSavedWithBaseCurrencyNumberTrimmedTextLabelsAndNoLedgerEffect()
    {
        // FI-OC-DOC-001（正常）：Draft、版本 1、單號經 SYS 在交易內取得、幣別取 MD 本位幣、付款人／參考／備註修剪、
        // 明細帶 MD 類別與資金帳戶標籤；Draft 不產生 GL、AR 應收、收款分配、未分配收款或過帳來源（FI-AR-OTHER-001/016）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionProvider(companyId, new OtherCollectionActor());
        var setup = await SeedOtherCollectionAsync(provider, companyId, token);

        var created = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "  DP-0001 ", 1234.5678m, "  富邦產險 ", remark: "  車損理賠 "), token));

        Assert.Equal(("OC2026110001", OtherCollectionDocumentStatus.Draft, 1, "TWD", 1234.5678m, "DP-0001", "富邦產險", "車損理賠"),
            (created.DocumentNo, created.Status, created.Version, created.Currency, created.Amount, created.BankReference,
                created.PayerDescription, created.Remark));
        Assert.Equal((setup.MiscId, "MISCINC", "雜項收入", setup.BankId, "BANK1", "Mega TWD", BusinessDate),
            (created.IncomeCategoryId, created.IncomeCategoryCode, created.IncomeCategoryName, created.BankAccountId,
                created.BankAccountCode, created.BankAccountName, created.BusinessDate));
        Assert.Equal((7L, (long?)null, (long?)null), (created.CreatedBy, created.UpdatedBy, created.JournalId));
        Assert.Equal(created, await OtherCollectionAsync(provider, s => s.GetAsync(created.Id, token)));

        var noLedger = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "DP-0002", categoryId: setup.InsuranceId, remark: "   "), token));
        Assert.Equal(("OC2026110002", (string?)null), (noLedger.DocumentNo, noLedger.Remark));
        Assert.Equal(2, await OtherCollectionCountAsync(companyId));
        Assert.Equal((0, 0, 0, 0, 0, 0), await OtherCollectionLedgerAsync(companyId, token));
    }

    [Fact]
    public async Task InvalidOtherCollectionFieldsAre400WithEveryFieldAndSaveNothing()
    {
        // FI-OC-DOC-002（邊界）：付款人、類別、資金帳戶、參考、日期、金額、備註逐欄位回報；0、負、5 位小數、溢位、
        // 201 字付款人、51 字／控制字元參考各自 400；不取號、不存列。最大金額與 50 字參考／200 字付款人精確保存（FI-AR-OTHER-004）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        var actor = new OtherCollectionActor();
        await using var provider = OtherCollectionProvider(companyId, actor);
        var setup = await SeedOtherCollectionAsync(provider, companyId, token);

        var all = await Assert.ThrowsAsync<RequestValidationException>(() => OtherCollectionAsync(provider, s =>
            s.CreateAsync(new("  ", 0, 0, " ", default, 0m, new string('x', 501)), token)));
        Assert.Equal(["amount", "bankAccountId", "bankReference", "businessDate", "incomeCategoryId", "payerDescription",
                "remark"], all.Errors.Keys.Order(StringComparer.Ordinal));

        foreach (var input in new[]
                 {
                     OtherCollectionInput(setup, amount: -1m), OtherCollectionInput(setup, amount: 0.00001m),
                     OtherCollectionInput(setup, amount: 1_000_000_000_000_000m),
                     OtherCollectionInput(setup, payer: new string('P', 201)), OtherCollectionInput(setup, payer: null),
                     OtherCollectionInput(setup, payer: "A\u0007B"),
                     OtherCollectionInput(setup, reference: new string('R', 51)),
                     OtherCollectionInput(setup, reference: "R\u0001X"), OtherCollectionInput(setup, reference: null),
                 })
        {
            var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
                OtherCollectionAsync(provider, s => s.CreateAsync(input, token)));
            Assert.Single(error.Errors);
        }
        Assert.Equal(0, actor.Numbers);
        Assert.Equal(0, await OtherCollectionCountAsync(companyId, includeDeleted: true));

        var max = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, new string('R', 50),
            999_999_999_999_999.9999m, new string('P', 200), remark: new string('M', 500)), token));
        await using var db = database.CreateRawContext();
        Assert.Equal("999999999999999.9999", await db.Database.SqlQuery<string>(
            $"SELECT CONVERT(varchar(40), amount) AS [Value] FROM dbo.ar_other_collection_doc WHERE id={max.Id}").SingleAsync(token));
        Assert.Equal((200, 50, 500), (max.PayerDescription.Length, max.BankReference.Length, max.Remark!.Length));
    }

    [Fact]
    public async Task OtherCollectionCategoryAndFundAccountAreCheckedThroughMasterDataContracts()
    {
        // FI-OC-DOC-003（關聯）：類別不存在／屬其他公司 422 NOT_FOUND、費用類別 422 NOT_INCOME、停用 422 INACTIVE；
        // 資金帳戶不存在／其他公司 422 NOT_FOUND、USD 422 CURRENCY_MISMATCH、停用 422 INACTIVE；全部不取號、不存列（FI-AR-OTHER-015）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        var actor = new OtherCollectionActor();
        await using var provider = OtherCollectionProvider(companyId, actor);
        var setup = await SeedOtherCollectionAsync(provider, companyId, token);
        var otherCompany = NewCompany();
        await using var other = OtherCollectionProvider(otherCompany, new OtherCollectionActor());
        var otherSetup = await SeedOtherCollectionAsync(other, otherCompany, token);

        async Task Expect(string code, long? categoryId = null, long? bankId = null)
        {
            var error = await Assert.ThrowsAsync<BusinessRuleException>(() => OtherCollectionAsync(provider, s =>
                s.CreateAsync(OtherCollectionInput(setup, categoryId: categoryId, bankId: bankId), token)));
            Assert.Equal(code, error.ErrorCode);
        }

        await Expect(OtherCollectionDocumentErrors.IncomeCategoryNotFound, categoryId: 999_999_999);
        await Expect(OtherCollectionDocumentErrors.IncomeCategoryNotFound, categoryId: otherSetup.MiscId);
        await Expect(OtherCollectionDocumentErrors.IncomeCategoryNotIncome, categoryId: setup.CourierId);
        await Expect(OtherCollectionDocumentErrors.FundAccountNotFound, bankId: 999_999_999);
        await Expect(OtherCollectionDocumentErrors.FundAccountNotFound, bankId: otherSetup.BankId);
        await Expect(OtherCollectionDocumentErrors.FundAccountCurrencyMismatch, bankId: setup.UsdBankId);

        await using (var scope = provider.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IncomeExpenseCategoryService>()
                .UpdateAsync(setup.InsuranceId, "保險理賠", null, isActive: false, version: 1, token);
        await Expect(OtherCollectionDocumentErrors.IncomeCategoryInactive, categoryId: setup.InsuranceId);
        var bank = await FundAsync(provider, setup.BankId, token);
        await using (var scope = provider.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<FundAccountService>().UpdateAsync(bank.Id, bank.Name,
                new(FundAccountType.Bank, "Mega", "001", bank.LedgerAccountId), isActive: false, bank.Version, token);
        await Expect(OtherCollectionDocumentErrors.FundAccountInactive);
        Assert.Equal(0, actor.Numbers);
        Assert.Equal(0, await OtherCollectionCountAsync(companyId, includeDeleted: true));
    }

    [Fact]
    public async Task DepositReferenceIsUniquePerBankAmongLiveDraftsIgnoringCase()
    {
        // FI-OC-DOC-004（重複／已刪除）：同公司同資金帳戶的未刪除 Draft 不得重複（不分大小寫）409；不同帳戶、其他公司可同參考；
        // 修改自己保留原參考不算重複；軟刪除 Draft 後參考釋放可再用（FI-AR-OTHER-006）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionProvider(companyId, new OtherCollectionActor());
        var setup = await SeedOtherCollectionAsync(provider, companyId, token);
        var first = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "DP-DUP"), token));

        var duplicate = await Assert.ThrowsAsync<ConflictException>(() => OtherCollectionAsync(provider, s =>
            s.CreateAsync(OtherCollectionInput(setup, "dp-dup"), token)));
        Assert.Equal(OtherCollectionDocumentErrors.BankReferenceDuplicate, duplicate.ErrorCode);
        var cash = await FundIdAsync(provider, "CASHBOX", token);
        var second = await OtherCollectionAsync(provider, s =>
            s.CreateAsync(OtherCollectionInput(setup, "DP-DUP", bankId: cash), token));
        var moved = await Assert.ThrowsAsync<ConflictException>(() => OtherCollectionAsync(provider, s =>
            s.ReplaceAsync(second.Id, second.Version, OtherCollectionInput(setup, "DP-DUP"), token)));
        Assert.Equal(OtherCollectionDocumentErrors.BankReferenceDuplicate, moved.ErrorCode);

        var kept = await OtherCollectionAsync(provider, s => s.ReplaceAsync(first.Id, first.Version,
            OtherCollectionInput(setup, "DP-DUP", 301m), token));
        Assert.Equal((2, 301m), (kept.Version, kept.Amount));
        await OtherCollectionAsync(provider, s => s.DeleteAsync(first.Id, kept.Version, token));
        var reused = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "dp-dup"), token));
        Assert.Equal("dp-dup", reused.BankReference);

        var otherCompany = NewCompany();
        await using var other = OtherCollectionProvider(otherCompany, new OtherCollectionActor());
        var otherSetup = await SeedOtherCollectionAsync(other, otherCompany, token);
        await OtherCollectionAsync(other, s => s.CreateAsync(OtherCollectionInput(otherSetup, "DP-DUP"), token));
        Assert.Equal(2, await OtherCollectionCountAsync(companyId));
        Assert.Equal(3, await OtherCollectionCountAsync(companyId, includeDeleted: true));
    }

    [Fact]
    public async Task PostedSourceKeepsDepositReferenceReservedAfterItsDraftRowIsReleased()
    {
        // FI-OC-DOC-005（重複／已刪除歷史）：已過帳來源 ar_other_collection_source 保留的參考（即使其 Draft 列已釋放）在建立與修改時
        // 均 409；SQL 觸發器 51073 與唯一索引衝突（不經預先檢查的並行寫入）都轉為同一具名 409（FI-AR-OTHER-006/019）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionProvider(companyId, new OtherCollectionActor());
        var setup = await SeedOtherCollectionAsync(provider, companyId, token);
        var posted = await OtherCollectionAsync(provider, s =>
            s.CreateAsync(OtherCollectionInput(setup, "DP-HIST", 10m), token));
        await using (var db = database.CreateRawContext())
        {
            var period = await db.Database.SqlQuery<long>(
                $"SELECT id AS [Value] FROM dbo.gl_period WHERE company_id={companyId}").SingleAsync(token);
            await db.Database.ExecuteSqlAsync(
                $"INSERT dbo.gl_source_key (company_id,source_module,source_type,source_id,source_version,fingerprint,created_at,created_by,version) VALUES ({companyId},'FI','OtherCollection',{posted.Id},1,'fp','2026-11-06',1,1)", token);
            var key = await db.Database.SqlQuery<long>(
                $"SELECT id AS [Value] FROM dbo.gl_source_key WHERE company_id={companyId} AND source_type='OtherCollection'").SingleAsync(token);
            await db.Database.ExecuteSqlAsync(
                $"INSERT dbo.gl_journal (company_id,period_id,source_key_id,business_date,base_currency,status,total_debit,total_credit,created_at,created_by,version) VALUES ({companyId},{period},{key},'2026-11-06','TWD','Posted',10,10,'2026-11-06',1,1)", token);
            var journal = await db.Database.SqlQuery<long>(
                $"SELECT id AS [Value] FROM dbo.gl_journal WHERE company_id={companyId} AND source_key_id={key}").SingleAsync(token);
            await db.Database.ExecuteSqlAsync(
                $"INSERT dbo.ar_other_collection_source (company_id,source_type,source_id,source_version,fingerprint,gl_journal_id,business_date,income_category_id,income_account_id,mapping_version,bank_account_id,bank_reference,base_currency,amount,created_at,created_by,version) VALUES ({companyId},'OtherCollection',{posted.Id},1,'sha256:fp',{journal},'2026-11-06',{setup.MiscId},{setup.IncomeLedgerId},1,{setup.BankId},N'DP-HIST','TWD',CAST(10 AS decimal(19,4)),'2026-11-06',1,1)", token);
            // 模擬 Draft 列已釋放的歷史：未刪除篩選唯一索引不再保護此參考，只剩過帳來源。
            await db.Database.ExecuteSqlAsync(
                $"UPDATE dbo.ar_other_collection_doc SET is_deleted=1, deleted_at=SYSDATETIME() WHERE id={posted.Id}", token);
        }

        var create = await Assert.ThrowsAsync<ConflictException>(() => OtherCollectionAsync(provider, s =>
            s.CreateAsync(OtherCollectionInput(setup, "dp-hist"), token)));
        Assert.Equal(OtherCollectionDocumentErrors.BankReferenceDuplicate, create.ErrorCode);
        var cash = await FundIdAsync(provider, "CASHBOX", token);
        var otherBank = await OtherCollectionAsync(provider, s =>
            s.CreateAsync(OtherCollectionInput(setup, "DP-HIST", bankId: cash), token));
        Assert.Equal("DP-HIST", otherBank.BankReference);
        var free = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "DP-FREE"), token));
        var edit = await Assert.ThrowsAsync<ConflictException>(() => OtherCollectionAsync(provider, s =>
            s.ReplaceAsync(free.Id, free.Version, OtherCollectionInput(setup, "DP-HIST"), token)));
        Assert.Equal(OtherCollectionDocumentErrors.BankReferenceDuplicate, edit.ErrorCode);
        Assert.Equal(2, await OtherCollectionCountAsync(companyId));

        // 並行寫入繞過預先檢查時由 SQL 決定：觸發器 51073（過帳來源）與篩選唯一索引 2601（未刪除 Draft）。
        foreach (var (reference, number) in new[] { ("DP-HIST", 51073), ("DP-FREE", 2601) })
        {
            await using var raw = database.CreateRawContext();
            var sql = await Assert.ThrowsAsync<SqlException>(() => raw.Database.ExecuteSqlAsync(
                $"INSERT INTO dbo.ar_other_collection_doc (document_no,payer_description,income_category_id,bank_account_id,bank_reference,business_date,currency,amount,status,is_deleted,company_id,created_at,created_by,version) VALUES ('RACE-1',N'Race',{setup.MiscId},{setup.BankId},{reference},'2026-11-06','TWD',CAST(1 AS decimal(19,4)),'Draft',0,{companyId},SYSDATETIME(),1,1)", token));
            Assert.Equal(number, sql.Number);
            var translated = OtherCollectionDocumentService.Translate(new DbUpdateException("race", sql));
            Assert.Equal(OtherCollectionDocumentErrors.BankReferenceDuplicate,
                Assert.IsType<ConflictException>(translated).ErrorCode);
        }
        Assert.IsType<ConflictException>(OtherCollectionDocumentService.Translate(new DbUpdateConcurrencyException("stale")));
        var unrelated = new InvalidOperationException("other");
        Assert.Same(unrelated, OtherCollectionDocumentService.Translate(unrelated));
    }

    [Fact]
    public async Task OnlyCurrentDraftOrRejectedOtherCollectionsCanBeEditedOrDeleted()
    {
        // FI-OC-DOC-006（狀態／並行）：舊版本 409；Pending／Approved／Posted 修改與刪除 422 INVALID_STATUS；Rejected 修改後回 Draft
        // 版本遞增，零變更儲存仍遞增版本；Rejected 可軟刪除；軟刪除後讀取／修改／刪除 404，列仍保留 deleted_at（FI-AR-OTHER-013）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionProvider(companyId, new OtherCollectionActor());
        var setup = await SeedOtherCollectionAsync(provider, companyId, token);
        var doc = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "DP-S1"), token));

        await Assert.ThrowsAsync<ConflictException>(() => OtherCollectionAsync(provider, s =>
            s.ReplaceAsync(doc.Id, 2, OtherCollectionInput(setup, "DP-S1"), token)));
        await Assert.ThrowsAsync<ConflictException>(() => OtherCollectionAsync(provider, s => s.DeleteAsync(doc.Id, 0, token)));

        var version = doc.Version;
        foreach (var status in new[] { "Pending", "Approved", "Posted" })
        {
            await SetOtherCollectionStatusAsync(doc.Id, status);
            version++;
            var edit = await Assert.ThrowsAsync<BusinessRuleException>(() => OtherCollectionAsync(provider, s =>
                s.ReplaceAsync(doc.Id, version, OtherCollectionInput(setup, "DP-S1"), token)));
            var delete = await Assert.ThrowsAsync<BusinessRuleException>(() => OtherCollectionAsync(provider, s =>
                s.DeleteAsync(doc.Id, version, token)));
            Assert.Equal((OtherCollectionDocumentErrors.InvalidStatus, OtherCollectionDocumentErrors.InvalidStatus),
                (edit.ErrorCode, delete.ErrorCode));
        }

        await SetOtherCollectionStatusAsync(doc.Id, "Rejected");
        version++;
        var revised = await OtherCollectionAsync(provider, s => s.ReplaceAsync(doc.Id, version,
            OtherCollectionInput(setup, "DP-S1", 88.5m, "國泰產險", setup.InsuranceId, remark: "改列理賠"), token));
        Assert.Equal((OtherCollectionDocumentStatus.Draft, version + 1, 88.5m, "國泰產險", "改列理賠", 7L, setup.InsuranceId),
            (revised.Status, revised.Version, revised.Amount, revised.PayerDescription, revised.Remark, revised.UpdatedBy,
                revised.IncomeCategoryId));
        var unchanged = await OtherCollectionAsync(provider, s => s.ReplaceAsync(doc.Id, revised.Version,
            OtherCollectionInput(setup, "DP-S1", 88.5m, "國泰產險", setup.InsuranceId, remark: "改列理賠"), token));
        Assert.Equal(revised.Version + 1, unchanged.Version);

        await SetOtherCollectionStatusAsync(doc.Id, "Rejected");
        await OtherCollectionAsync(provider, s => s.DeleteAsync(doc.Id, unchanged.Version + 1, token));
        Assert.Equal(OtherCollectionDocumentErrors.NotFound, (await Assert.ThrowsAsync<NotFoundException>(() =>
            OtherCollectionAsync(provider, s => s.GetAsync(doc.Id, token)))).ErrorCode);
        await Assert.ThrowsAsync<NotFoundException>(() => OtherCollectionAsync(provider, s =>
            s.ReplaceAsync(doc.Id, unchanged.Version + 2, OtherCollectionInput(setup, "DP-S1"), token)));
        await Assert.ThrowsAsync<NotFoundException>(() => OtherCollectionAsync(provider, s =>
            s.DeleteAsync(doc.Id, unchanged.Version + 2, token)));
        await using var db = database.CreateRawContext();
        Assert.Equal(1, await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS [Value] FROM dbo.ar_other_collection_doc WHERE id={doc.Id} AND is_deleted=1 AND deleted_at IS NOT NULL")
            .SingleAsync(token));
    }

    [Fact]
    public async Task OtherCollectionActionsNeedTheirOwnPermissionAndHideOtherCompanyDocuments()
    {
        // FI-OC-DOC-007（權限）：只有 VIEW 時建立／修改／刪除 403；無 VIEW 讀取 403；其他公司的單據以 404 隱藏（FI-AR-OTHER-011/012）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        var actor = new OtherCollectionActor();
        await using var provider = OtherCollectionProvider(companyId, actor);
        var setup = await SeedOtherCollectionAsync(provider, companyId, token);
        var doc = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "DP-P1"), token));

        actor.Permissions = ["AR.OTHER_COLLECTION.VIEW"];
        await Assert.ThrowsAsync<ForbiddenException>(() => OtherCollectionAsync(provider, s =>
            s.CreateAsync(OtherCollectionInput(setup, "DP-P2"), token)));
        await Assert.ThrowsAsync<ForbiddenException>(() => OtherCollectionAsync(provider, s =>
            s.ReplaceAsync(doc.Id, doc.Version, OtherCollectionInput(setup, "DP-P1"), token)));
        await Assert.ThrowsAsync<ForbiddenException>(() => OtherCollectionAsync(provider, s =>
            s.DeleteAsync(doc.Id, doc.Version, token)));
        Assert.Equal(doc.Id, (await OtherCollectionAsync(provider, s => s.GetAsync(doc.Id, token))).Id);
        actor.Permissions = ["AR.OTHER_COLLECTION.CREATE"];
        await Assert.ThrowsAsync<ForbiddenException>(() => OtherCollectionAsync(provider, s => s.GetAsync(doc.Id, token)));
        actor.Permissions = ["AP.OTHER_PAYMENT.VIEW", "AP.OTHER_PAYMENT.CREATE"];
        await Assert.ThrowsAsync<ForbiddenException>(() => OtherCollectionAsync(provider, s =>
            s.CreateAsync(OtherCollectionInput(setup, "DP-P3"), token)));

        var otherCompany = NewCompany();
        await using var other = OtherCollectionProvider(otherCompany, new OtherCollectionActor());
        var otherSetup = await SeedOtherCollectionAsync(other, otherCompany, token);
        await Assert.ThrowsAsync<NotFoundException>(() => OtherCollectionAsync(other, s => s.GetAsync(doc.Id, token)));
        await Assert.ThrowsAsync<NotFoundException>(() => OtherCollectionAsync(other, s =>
            s.ReplaceAsync(doc.Id, doc.Version, OtherCollectionInput(otherSetup, "DP-P1"), token)));
        await Assert.ThrowsAsync<NotFoundException>(() => OtherCollectionAsync(other, s =>
            s.DeleteAsync(doc.Id, doc.Version, token)));
        Assert.Equal(1, await OtherCollectionCountAsync(companyId));
    }
}
