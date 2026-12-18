using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

public sealed record PurchaseCreditPostingReceipt(long SourceId, long JournalId, decimal TotalAmount,
    IReadOnlyList<PurchaseCreditAllocation> Allocations);

public sealed record PurchaseCreditWorkflowResult(long Id, string DocumentNo, PurchaseCreditDocumentStatus Status,
    int Version, ApprovalState Approval, PurchaseCreditPostingReceipt? Posting);

/// <summary>Final SYS approval writes GL, permanent credit evidence and AP balances in its caller's transaction.</summary>
public sealed class PurchaseCreditApprovalPosting(MyErpDbContext db, IGlJoinedPostingService joined,
    IPurchaseInvoiceAccountMapSource maps, IChartOfAccounts chart, ICurrencyLookup currencies,
    ISupplierLookup suppliers)
{
    public async Task<PurchaseCreditPostingReceipt> ApproveAndPostAsync(PurchaseCreditDocument document,
        CancellationToken token)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Purchase credit posting requires the SYS transaction.");
        // Payment write-off uses the same supplier/payable resources. Every credit locks in that order.
        if (!await PostingServiceSupport.TryLockAsync(db,
                PurchasePaymentPostingService.SupplierLockResource(document.CompanyId, document.SupplierId), 15_000, token))
            throw new ConflictException("FI.PURCHASE_CREDIT.LOCK_TIMEOUT", "Supplier is busy; retry later.");
        await suppliers.RequireApprovedAsync(document.SupplierId, token);
        var lines = await db.Set<PurchaseCreditDocumentLine>().AsNoTracking()
            .Where(x => x.CreditDocumentId == document.Id && x.CompanyId == document.CompanyId)
            .OrderBy(x => x.PayableId).ToArrayAsync(token);
        foreach (var line in lines)
            if (!await PostingServiceSupport.TryLockAsync(db,
                    PurchasePaymentWriteOffPostingService.PayableLockResource(document.CompanyId, line.PayableId),
                    15_000, token))
                throw new ConflictException("FI.PURCHASE_CREDIT.LOCK_TIMEOUT", "Payable is busy; retry later.");

        var ids = lines.Select(x => x.PayableId).ToArray();
        var payables = await db.Set<PostedPayable>().AsNoTracking()
            .Where(x => x.CompanyId == document.CompanyId && ids.Contains(x.Id)).ToArrayAsync(token);
        var currency = (await currencies.GetBaseCurrencyAsync(token))?.Code;
        var decision = PurchaseCreditAllocationRules.Check(document.CompanyId, document.SupplierId, currency,
            document.BusinessDate, document.TotalAmount,
            lines.Select(x => new PurchaseCreditAllocation(x.PayableId, x.Amount)).ToArray(),
            payables.Select(x => new PurchaseCreditPayable(x.Id, x.CompanyId, x.SupplierId,
                x.Currency, x.PostingDate, x.OriginalBaseAmount, x.OpenBaseAmount)).ToArray());
        if (!string.Equals(document.Currency, currency, StringComparison.Ordinal))
            throw new BusinessRuleException("FI.PURCHASE_CREDIT.BASE_CURRENCY_CHANGED",
                "Company base currency changed; edit and save the credit again.");
        if (decision.Errors.Count > 0)
            throw new BusinessRuleException("FI.PURCHASE_CREDIT.TARGET_INVALID",
                string.Join("; ", decision.Errors.Select(x => $"{x.Field}: {x.Reason}")));

        var map = await maps.ReadAsync(document.CompanyId, token);
        if (map is not { MappingVersion: > 0 })
            throw new BusinessRuleException("FI.PURCHASE_CREDIT.MAPPING_MISSING", "Purchase account mapping is required.");
        // A base-currency gross credit reverses the purchase expense and AP control by the same amount.
        var (draft, invalidLine) = await PostingJournalDraft.BuildAsync(chart, document.CompanyId,
            map.MappingVersion,
            [(map.PayableAccountCode, document.TotalAmount, 0m),
                (map.PurchaseAccountCode, 0m, document.TotalAmount)], token);
        if (draft is null)
            throw new BusinessRuleException("FI.PURCHASE_CREDIT.ACCOUNT_INVALID",
                $"Journal account is invalid at line {invalidLine}.");

        document.Status = PurchaseCreditDocumentStatus.Approved;
        await db.SaveChangesAsync(token);
        var fingerprint = Fingerprint(document, lines);
        var posted = await joined.PostInCurrentTransactionAsync(new GlPostingRequest(document.CompanyId,
            new GlPostingSource(document.CompanyId, "FI", "PurchaseCredit", document.Id,
                document.Version, fingerprint), document.BusinessDate, currency!, draft, map.MappingVersion), token);
        if (posted.Kind != GlPostingOutcomeKind.Posted || posted.JournalId is not > 0)
            throw posted.HttpStatus switch
            {
                409 => new ConflictException(posted.ErrorCode ?? "FI.PURCHASE_CREDIT.POSTING_CONFLICT",
                    "Credit posting conflicts with the current ledger."),
                400 or 422 => new BusinessRuleException(posted.ErrorCode ?? "FI.PURCHASE_CREDIT.POSTING_INVALID",
                    "Credit posting was rejected."),
                _ => new InvalidOperationException($"Credit posting failed: {posted.ErrorCode}")
            };

        var source = new PurchaseCreditSource
        {
            CompanyId = document.CompanyId, DocumentId = document.Id, DocumentVersion = document.Version,
            SupplierId = document.SupplierId, GlJournalId = posted.JournalId.Value,
            BusinessDate = document.BusinessDate, Currency = currency!,
            TotalBaseAmount = document.TotalAmount, Fingerprint = fingerprint
        };
        db.Add(source);
        await db.SaveChangesAsync(token);
        var tracked = await db.Set<PostedPayable>()
            .Where(x => x.CompanyId == document.CompanyId && ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, token);
        foreach (var line in lines)
        {
            var payable = tracked[line.PayableId];
            // First release supports base-currency payables only; source original amounts remain immutable.
            payable.OpenAmount -= line.Amount;
            payable.OpenBaseAmount -= line.Amount;
            db.Add(new PurchaseCreditAllocationSource
            {
                CompanyId = document.CompanyId, SourceId = source.Id,
                PayableId = line.PayableId, BaseAmount = line.Amount
            });
        }
        document.Status = PurchaseCreditDocumentStatus.Posted;
        await db.SaveChangesAsync(token);
        return new(source.Id, posted.JournalId.Value, document.TotalAmount, decision.Lines);
    }

    private static string Fingerprint(PurchaseCreditDocument document, IReadOnlyList<PurchaseCreditDocumentLine> lines)
    {
        var canonical = new StringBuilder("FI-PURCHASE-CREDIT-v1:");
        void Add(string value) => canonical.Append(value.Length.ToString(CultureInfo.InvariantCulture))
            .Append(':').Append(value);
        Add(document.CompanyId.ToString(CultureInfo.InvariantCulture));
        Add(document.Id.ToString(CultureInfo.InvariantCulture));
        Add(document.SupplierId.ToString(CultureInfo.InvariantCulture));
        Add(document.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add(document.Currency);
        Add(document.TotalAmount.ToString("0.0000", CultureInfo.InvariantCulture));
        foreach (var line in lines)
        {
            Add(line.PayableId.ToString(CultureInfo.InvariantCulture));
            Add(line.Amount.ToString("0.0000", CultureInfo.InvariantCulture));
        }
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString())));
    }
}

public sealed class PurchaseCreditApprovalResultHandler(MyErpDbContext db, PurchaseCreditApprovalPosting posting)
    : IApprovalResultHandler
{
    public string DocumentType => PurchaseCreditDraftService.DocumentType;

    public async Task HandleAsync(ApprovalCompleted result, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("SYS approval requires an open transaction.");
        var document = await db.Set<PurchaseCreditDocument>().SingleOrDefaultAsync(x => x.Id == result.DocumentId, cancellationToken)
            ?? throw new NotFoundException("FI.PURCHASE_CREDIT.NOT_FOUND", "Purchase credit", result.DocumentId);
        if (document.Status != PurchaseCreditDocumentStatus.Pending)
            throw new ConflictException("FI.PURCHASE_CREDIT.APPROVAL_STATE_CHANGED", "Credit is no longer Pending.");
        if (result.Status == ApprovalStatus.Rejected)
            document.Status = PurchaseCreditDocumentStatus.Rejected;
        else if (result.Status == ApprovalStatus.Approved)
            await posting.ApproveAndPostAsync(document, cancellationToken);
        else
            throw new ArgumentOutOfRangeException(nameof(result));
    }
}

public sealed class PurchaseCreditSubmissionService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, PurchaseCreditDraftService drafts,
    IApprovalWorkflowService workflow, PurchaseCreditApprovalPosting posting)
{
    public Task<PurchaseCreditWorkflowResult> SubmitAsync(long id, int version, CancellationToken token = default) =>
        RunAsync(id, version, true, async (companyId, document) =>
        {
            var lines = await db.Set<PurchaseCreditDocumentLine>().AsNoTracking()
                .Where(x => x.CreditDocumentId == id).OrderBy(x => x.LineNo)
                .Select(x => new PurchaseCreditAllocation(x.PayableId, x.Amount)).ToArrayAsync(token);
            var currency = await drafts.PrepareAsync(companyId, new(document.SupplierId, document.BusinessDate,
                document.TotalAmount, lines, document.Remark), token);
            if (currency != document.Currency)
                throw new BusinessRuleException("FI.PURCHASE_CREDIT.BASE_CURRENCY_CHANGED",
                    "Company base currency changed; edit and save the credit again.");
            document.Status = PurchaseCreditDocumentStatus.Pending;
            var state = await workflow.SubmitAsync(new ApprovalSubmission(PurchaseCreditDraftService.DocumentType,
                id, document.DocumentNo, document.TotalAmount,
                document.Remark is { Length: > 200 } ? document.Remark[..200] : document.Remark), token);
            Verify(state, id, ApprovalStatus.Pending, ApprovalStatus.Approved);
            return (state, state.Status == ApprovalStatus.Approved
                ? await posting.ApproveAndPostAsync(document, token) : null);
        }, token);

    public Task<PurchaseCreditWorkflowResult> WithdrawAsync(long id, int version, CancellationToken token = default) =>
        RunAsync(id, version, false, async (_, document) =>
        {
            var state = await workflow.CancelAsync(PurchaseCreditDraftService.DocumentType, id, token);
            Verify(state, id, ApprovalStatus.Cancelled);
            document.Status = PurchaseCreditDocumentStatus.Draft;
            return (state, (PurchaseCreditPostingReceipt?)null);
        }, token);

    private async Task<PurchaseCreditWorkflowResult> RunAsync(long id, int version, bool submit,
        Func<long, PurchaseCreditDocument, Task<(ApprovalState State, PurchaseCreditPostingReceipt? Posting)>> action,
        CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization,
            PurchaseCreditDraftService.SubmitPermission, token);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            await db.Database.SqlQueryRaw<long>(
                "SELECT [id] AS [Value] FROM dbo.ap_purchase_credit_doc WITH (UPDLOCK, HOLDLOCK) " +
                "WHERE [id] = {0} AND [company_id] = {1} AND [is_deleted] = 0",
                id, companyId).ToListAsync(token);
            var document = await db.Set<PurchaseCreditDocument>().SingleOrDefaultAsync(x => x.Id == id, token)
                ?? throw new NotFoundException("FI.PURCHASE_CREDIT.NOT_FOUND", "Purchase credit", id);
            if (version < 1 || document.Version != version) throw new ConflictException();
            if (submit ? document.Status is not (PurchaseCreditDocumentStatus.Draft or PurchaseCreditDocumentStatus.Rejected)
                    : document.Status != PurchaseCreditDocumentStatus.Pending)
                throw new BusinessRuleException("FI.PURCHASE_CREDIT.INVALID_STATUS", "Credit status disallows this action.");
            var (state, receipt) = await action(companyId, document);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return new(document.Id, document.DocumentNo, document.Status, document.Version, state, receipt);
        }
        catch (Exception ex)
        {
            if (db.Database.CurrentTransaction is not null)
                await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            if (ex is DbUpdateConcurrencyException) throw new ConflictException();
            throw;
        }
    }

    private static void Verify(ApprovalState state, long id, params ApprovalStatus[] allowed)
    {
        if (state.DocumentType != PurchaseCreditDraftService.DocumentType || state.DocumentId != id
            || state.InstanceId <= 0 || !allowed.Contains(state.Status))
            throw new ConflictException("FI.PURCHASE_CREDIT.APPROVAL_RESULT_INVALID",
                "SYS returned an invalid approval state.");
    }
}
