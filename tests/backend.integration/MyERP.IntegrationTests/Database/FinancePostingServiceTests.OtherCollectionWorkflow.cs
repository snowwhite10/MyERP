using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Application;
using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Numbering;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// FI-OC-WF-001～008（WU-FI-007b1，ADR-259）：其他收款送審／撤回（<see cref="OtherCollectionSubmissionService"/>）與 SYS
/// 最終審批結果處理器（同交易以已存版本＋<see cref="OtherCollectionFingerprint"/> 呼叫 <see cref="IOtherCollectionPostingService"/>），
/// 對真實 SQL。SYS 審批引擎沿用收款流程的替身（送審在呼叫者 DbContext 上保存、一張單據只可有一個審批中輪次）；處理器以 SYS 的方式
/// 在交易內、SaveChanges 之前呼叫。核准只產生收入傳票＋現金帳借方，不產生 AR 應收、收款分配、未分配收款或信用占用（BR-FI-055）。
/// HTTP 端到端在 007b2。
/// </summary>
public sealed partial class FinancePostingServiceTests
{
    private static readonly string[] AllOtherCollectionWorkflowPermissions =
        [.. AllOtherCollectionPermissions, "AR.OTHER_COLLECTION.SUBMIT"];

    private ServiceProvider OtherCollectionWorkflowProvider(long companyId, OtherCollectionActor actor,
        FakeApprovalEngine engine) =>
        Provider(companyId, mapping: null, services =>
        {
            services.AddSingleton(actor);
            services.AddSingleton(engine);
            services.AddScoped<ICurrentAuthorization, OtherCollectionAuthorization>();
            services.AddScoped<INumberGenerator, OtherCollectionNumbers>();
            services.AddScoped<IApprovalWorkflowService, FakeApprovalWorkflow>();
        });

    private static OtherCollectionActor OtherCollectionWorkflowActor() =>
        new() { Permissions = AllOtherCollectionWorkflowPermissions };

    private static async Task<T> OtherCollectionSubmitAsync<T>(ServiceProvider provider,
        Func<OtherCollectionSubmissionService, Task<T>> action)
    {
        await using var scope = provider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<OtherCollectionSubmissionService>());
    }

    /// <summary>以 SYS 的方式交付最終決定：交易內、SaveChanges 之前呼叫處理器，成功才提交。</summary>
    private static async Task DecideOtherCollectionAsync(ServiceProvider provider, long documentId,
        ApprovalStatus status, CancellationToken token)
    {
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<MyErpDbContext>();
        var handler = sp.GetServices<IApprovalResultHandler>().Single(x => x.DocumentType == "AR.OTHER_COLLECTION");
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await handler.HandleAsync(new ApprovalCompleted(601, "AR.OTHER_COLLECTION", documentId, status, 9,
            status == ApprovalStatus.Rejected ? "缺少存款單" : null), token);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    [Fact]
    public async Task OtherCollectionSubmitMovesDraftToPendingAndFinalApprovalPostsIncomeInTheSameTransaction()
    {
        // FI-OC-WF-001／002（正常，BR-FI-053／055／056）：送審 → Pending（v2），SYS 收到 AR.OTHER_COLLECTION、單號、金額、
        // 截斷至 200 字的備註；未過帳。最終核准 → 同交易過帳（借 1102／貸 4901），單據 Posted（v4）；來源版本＝核准時版本 3、
        // 指紋＝已存指紋；現金帳借方一列；無 AR 應收／分配／收款／信用占用。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        var engine = new FakeApprovalEngine();
        await using var provider = OtherCollectionWorkflowProvider(companyId, OtherCollectionWorkflowActor(), engine);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var remark = new string('收', 260);
        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "WF-OC-1", 750.25m, remark: remark), token));

        var submitted = await OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, draft.Version, token));
        Assert.Equal((OtherCollectionDocumentStatus.Pending, 2, ApprovalStatus.Pending,
                (OtherCollectionPostingReceipt?)null),
            (submitted.Status, submitted.Version, submitted.Approval.Status, submitted.Posting));
        Assert.Equal(draft.DocumentNo, submitted.DocumentNo);
        Assert.Equal(new ApprovalSubmission("AR.OTHER_COLLECTION", draft.Id, draft.DocumentNo, 750.25m, remark[..200]),
            Assert.Single(engine.Submissions));
        Assert.Equal(("Pending", 2), await OtherCollectionStateAsync(draft.Id, token));
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));

        await DecideOtherCollectionAsync(provider, draft.Id, ApprovalStatus.Approved, token);

        Assert.Equal(("Posted", 4), await OtherCollectionStateAsync(draft.Id, token));
        Assert.Equal((1, 1, 2, 1, 1), await OtherCollectionPostingCountsAsync(companyId, token));
        Assert.Equal((1, 0, 0, 0, 0, 1), await OtherCollectionLedgerAsync(companyId, token));
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var source = await db.Set<OtherCollectionSource>().AsNoTracking().SingleAsync(token);
        Assert.Equal((draft.Id, 3, 750.25m, setup.IncomeLedgerId, "WF-OC-1"),
            (source.SourceId, source.SourceVersion, source.Amount, source.IncomeAccountId, source.BankReference));
        Assert.StartsWith(OtherCollectionFingerprint.Prefix, source.Fingerprint, StringComparison.Ordinal);
        var lines = await db.Set<GlJournalLine>().AsNoTracking().OrderBy(x => x.Sequence).ToListAsync(token);
        Assert.Equal([("1102", 750.25m, 0m), ("4901", 0m, 750.25m)],
            lines.Select(x => (x.AccountCode, x.Debit, x.Credit)).ToArray());
        var detail = await OtherCollectionAsync(provider, s => s.GetAsync(draft.Id, token));
        Assert.Equal((OtherCollectionDocumentStatus.Posted, (long?)source.GlJournalId), (detail.Status, detail.JournalId));
    }

    [Fact]
    public async Task OtherCollectionRejectionReturnsTheDocumentForEditingOrResubmissionWithoutLedgerEffect()
    {
        // FI-OC-WF-003（駁回，BR-FI-056）：駁回 → Rejected（v3）、無 GL／來源／現金帳列（原因留在 SYS 審批歷程）；
        // Rejected 可直接再送審（新輪次），也可先修改回 Draft 再送審（新金額送到 SYS）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        var engine = new FakeApprovalEngine();
        await using var provider = OtherCollectionWorkflowProvider(companyId, OtherCollectionWorkflowActor(), engine);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup, "WF-OC-R"), token));
        await OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, 1, token));
        engine.Pending.Clear(); // SYS 完成該輪

        await DecideOtherCollectionAsync(provider, draft.Id, ApprovalStatus.Rejected, token);

        Assert.Equal(("Rejected", 3), await OtherCollectionStateAsync(draft.Id, token));
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));
        var resubmitted = await OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, 3, token));
        Assert.Equal((OtherCollectionDocumentStatus.Pending, 4, 2),
            (resubmitted.Status, resubmitted.Version, engine.Submissions.Count));

        engine.Pending.Clear();
        await DecideOtherCollectionAsync(provider, draft.Id, ApprovalStatus.Rejected, token);
        var edited = await OtherCollectionAsync(provider, s => s.ReplaceAsync(draft.Id, 5,
            OtherCollectionInput(setup, "WF-OC-R", 520m), token));
        Assert.Equal(OtherCollectionDocumentStatus.Draft, edited.Status);
        var again = await OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, edited.Version, token));
        Assert.Equal((OtherCollectionDocumentStatus.Pending, 3, 520m),
            (again.Status, engine.Submissions.Count, engine.Submissions[^1].Amount));
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));
    }

    [Fact]
    public async Task OtherCollectionZeroStepWorkflowPostsDuringSubmit()
    {
        // FI-OC-WF-004（零步驟）：SYS 立即核准 → 送審交易內過帳，回傳 Posted（v4）與過帳結果（來源版本 3）。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        var engine = new FakeApprovalEngine { SubmitStatus = ApprovalStatus.Approved };
        await using var provider = OtherCollectionWorkflowProvider(companyId, OtherCollectionWorkflowActor(), engine);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "WF-OC-0", 99m), token));

        var result = await OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, 1, token));

        Assert.Equal((OtherCollectionDocumentStatus.Posted, 4, ApprovalStatus.Approved),
            (result.Status, result.Version, result.Approval.Status));
        Assert.NotNull(result.Posting);
        Assert.Equal((draft.Id, 99m, 3, setup.MiscId, setup.BankId), (result.Posting.CollectionId,
            result.Posting.Amount, result.Posting.SourceVersion, result.Posting.IncomeCategoryId,
            result.Posting.BankAccountId));
        Assert.Equal(("Posted", 4), await OtherCollectionStateAsync(draft.Id, token));
        Assert.Equal((1, 1, 2, 1, 1), await OtherCollectionPostingCountsAsync(companyId, token));
    }

    [Fact]
    public async Task OtherCollectionPostingFailureOnFinalApprovalRollsBackTheWholeDecision()
    {
        // FI-OC-WF-005（錯誤／回滾，BR-FI-057）：類別無收入科目對照 → 過帳 422 MAPPING_MISSING，處理器拋出；審批交易回滾：
        // 單據仍 Pending v2、無 GL／來源／現金帳列。零步驟時送審整筆回滾，單據仍 Draft v1。補對照後同一輪最終核准成功。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        var engine = new FakeApprovalEngine();
        await using var provider = OtherCollectionWorkflowProvider(companyId, OtherCollectionWorkflowActor(), engine);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token, withMap: false);
        var pending = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "WF-OC-F"), token));
        await OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(pending.Id, 1, token));

        var failure = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            DecideOtherCollectionAsync(provider, pending.Id, ApprovalStatus.Approved, token));
        Assert.Equal(OtherCollectionPostingErrors.MappingMissing, failure.ErrorCode);
        Assert.Equal(("Pending", 2), await OtherCollectionStateAsync(pending.Id, token));
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));

        engine.SubmitStatus = ApprovalStatus.Approved;
        var zero = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "WF-OC-F0"), token));
        var zeroFailure = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(zero.Id, 1, token)));
        Assert.Equal(OtherCollectionPostingErrors.MappingMissing, zeroFailure.ErrorCode);
        Assert.Equal(("Draft", 1), await OtherCollectionStateAsync(zero.Id, token));
        Assert.Equal((0, 0, 0, 0, 0), await OtherCollectionPostingCountsAsync(companyId, token));

        await SaveOtherCollectionMapAsync(provider, setup.MiscId, setup.IncomeLedgerId, token);
        await DecideOtherCollectionAsync(provider, pending.Id, ApprovalStatus.Approved, token);
        Assert.Equal(("Posted", 4), await OtherCollectionStateAsync(pending.Id, token));
        Assert.Equal((1, 1, 2, 1, 1), await OtherCollectionPostingCountsAsync(companyId, token));
    }

    [Fact]
    public async Task OtherCollectionWithdrawCancelsThePendingRoundAndReturnsToDraft()
    {
        // FI-OC-WF-006（撤回／狀態限制／版本）：Draft 撤回 422；舊版本 409（不呼叫 SYS）；Pending 撤回 → SYS 輪次取消、
        // 單據 Draft v3；撤回後可修改、可再送審。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        var engine = new FakeApprovalEngine();
        await using var provider = OtherCollectionWorkflowProvider(companyId, OtherCollectionWorkflowActor(), engine);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "WF-OC-W"), token));

        var notPending = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.WithdrawAsync(draft.Id, 1, token)));
        Assert.Equal(OtherCollectionDocumentErrors.InvalidStatus, notPending.ErrorCode);
        await OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, 1, token));
        await Assert.ThrowsAsync<ConflictException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.WithdrawAsync(draft.Id, 1, token)));
        Assert.Empty(engine.Cancels);

        var withdrawn = await OtherCollectionSubmitAsync(provider, s => s.WithdrawAsync(draft.Id, 2, token));
        Assert.Equal((OtherCollectionDocumentStatus.Draft, 3, ApprovalStatus.Cancelled,
                (OtherCollectionPostingReceipt?)null),
            (withdrawn.Status, withdrawn.Version, withdrawn.Approval.Status, withdrawn.Posting));
        Assert.Equal([draft.Id], engine.Cancels);
        Assert.Equal(("Draft", 3), await OtherCollectionStateAsync(draft.Id, token));
        var edited = await OtherCollectionAsync(provider, s => s.ReplaceAsync(draft.Id, 3,
            OtherCollectionInput(setup, "WF-OC-W2"), token));
        Assert.Equal(OtherCollectionDocumentStatus.Pending,
            (await OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, edited.Version, token))).Status);
    }

    [Fact]
    public async Task OtherCollectionSubmitGuardsPermissionCompanyVersionStatusAndMasterData()
    {
        // FI-OC-WF-007（權限／公司／版本／狀態／關聯，BR-FI-057）：缺 SUBMIT 403（送審與撤回）、其他公司 404、舊版本 409、
        // SYS 回傳不屬於本單的狀態 409 且整筆回滾；送審時收入類別已停用 422（不送 SYS、不改單）；Pending 再送審 422；
        // 已刪除 404；Posted 不可送審或撤回 422。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        var engine = new FakeApprovalEngine();
        var actor = OtherCollectionWorkflowActor();
        await using var provider = OtherCollectionWorkflowProvider(companyId, actor, engine);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "WF-OC-G"), token));

        actor.Permissions = AllOtherCollectionPermissions;
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, 1, token)));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.WithdrawAsync(draft.Id, 1, token)));
        actor.Permissions = AllOtherCollectionWorkflowPermissions;
        await using (var other = OtherCollectionWorkflowProvider(NewCompany(), OtherCollectionWorkflowActor(), engine))
            await Assert.ThrowsAsync<NotFoundException>(() =>
                OtherCollectionSubmitAsync(other, s => s.SubmitAsync(draft.Id, 1, token)));
        await Assert.ThrowsAsync<ConflictException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, 7, token)));
        Assert.Empty(engine.Submissions);

        engine.ReturnForeignDocument = true;
        var invalid = await Assert.ThrowsAsync<ConflictException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, 1, token)));
        Assert.Equal(OtherCollectionWorkflowErrors.ApprovalResultInvalid, invalid.ErrorCode);
        Assert.Equal(("Draft", 1), await OtherCollectionStateAsync(draft.Id, token));
        engine.ReturnForeignDocument = false;
        engine.Pending.Clear();
        engine.Submissions.Clear();

        await using (var scope = provider.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IncomeExpenseCategoryService>()
                .UpdateAsync(setup.MiscId, "雜項收入", setup.IncomeLedgerId, isActive: false, version: 1, token);
        var inactive = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, 1, token)));
        Assert.Equal(OtherCollectionDocumentErrors.IncomeCategoryInactive, inactive.ErrorCode);
        Assert.Empty(engine.Submissions);
        Assert.Equal(("Draft", 1), await OtherCollectionStateAsync(draft.Id, token));

        var insurance = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "WF-OC-G2", categoryId: setup.InsuranceId), token));
        await OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(insurance.Id, 1, token));
        var pending = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(insurance.Id, 2, token)));
        Assert.Equal(OtherCollectionDocumentErrors.InvalidStatus, pending.ErrorCode);

        var deleted = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "WF-OC-G3", categoryId: setup.InsuranceId), token));
        await OtherCollectionAsync(provider, s => s.DeleteAsync(deleted.Id, 1, token));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(deleted.Id, 1, token)));

        var posted = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "WF-OC-G4", categoryId: setup.InsuranceId), token));
        await SetOtherCollectionStatusAsync(posted.Id, "Posted");
        var postedSubmit = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(posted.Id, 2, token)));
        Assert.Equal(OtherCollectionDocumentErrors.InvalidStatus, postedSubmit.ErrorCode);
        var postedWithdraw = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            OtherCollectionSubmitAsync(provider, s => s.WithdrawAsync(posted.Id, 2, token)));
        Assert.Equal(OtherCollectionDocumentErrors.InvalidStatus, postedWithdraw.ErrorCode);
    }

    [Fact]
    public async Task OtherCollectionResultHandlerOnlyActsOnAPendingDocumentInsideATransaction()
    {
        // FI-OC-WF-008（狀態限制）：處理器類型 AR.OTHER_COLLECTION；單據非 Pending（Draft、已 Posted 再次核准）409 且不改；
        // 不存在 404；無交易 InvalidOperation；撤回等非最終狀態 ArgumentOutOfRange。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        var engine = new FakeApprovalEngine();
        await using var provider = OtherCollectionWorkflowProvider(companyId, OtherCollectionWorkflowActor(), engine);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token);
        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, "WF-OC-H"), token));

        var changed = await Assert.ThrowsAsync<ConflictException>(() =>
            DecideOtherCollectionAsync(provider, draft.Id, ApprovalStatus.Approved, token));
        Assert.Equal(OtherCollectionWorkflowErrors.ApprovalStateChanged, changed.ErrorCode);
        Assert.Equal(("Draft", 1), await OtherCollectionStateAsync(draft.Id, token));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            DecideOtherCollectionAsync(provider, 999_999, ApprovalStatus.Rejected, token));
        await OtherCollectionSubmitAsync(provider, s => s.SubmitAsync(draft.Id, 1, token));
        await DecideOtherCollectionAsync(provider, draft.Id, ApprovalStatus.Approved, token);
        await Assert.ThrowsAsync<ConflictException>(() =>
            DecideOtherCollectionAsync(provider, draft.Id, ApprovalStatus.Approved, token));
        Assert.Equal(("Posted", 4), await OtherCollectionStateAsync(draft.Id, token));
        Assert.Equal((1, 1, 2, 1, 1), await OtherCollectionPostingCountsAsync(companyId, token));

        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetServices<IApprovalResultHandler>()
            .Single(x => x.DocumentType == "AR.OTHER_COLLECTION");
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(
            new(601, "AR.OTHER_COLLECTION", draft.Id, ApprovalStatus.Approved, 9, null), token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => handler.HandleAsync(
            new(601, "AR.OTHER_COLLECTION", draft.Id, ApprovalStatus.Cancelled, 9, null), token));
    }
}
