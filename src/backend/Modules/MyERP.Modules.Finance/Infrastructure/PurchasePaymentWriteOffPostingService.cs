using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>
/// WU-FI-006a4c (ADR-253; BR-FI-043/045/046/047): posts a saved Approved purchase payment write-off inside the caller's
/// open transaction on the scoped DbContext. Lock order: supplier key <c>ap_supplier:{company}:{supplier}</c> (shared with
/// payment posting), FI replay by the permanent settlement row (safe under the supplier key: every settlement and payment
/// of the supplier serializes on it), document re-read under UPDLOCK, payment key <c>ap_payment:{company}:{payment}</c>,
/// payable keys <c>ap_payable:{company}:{payable}</c> in ascending ID order, write-off key
/// <c>ap_payment_writeoff:{company}:{settlement}</c>, then the GL period/source keys inside
/// <see cref="IGlJoinedPostingService"/>. Balances are re-read after the locks and re-checked with the Draft rules.
/// Journal: Dr mapped AP control, Cr mapped unapplied-payment clearing, write-off total. Rejected results write nothing
/// and keep the caller's transaction open; every Fault rolls it back.
/// </summary>
internal sealed class PurchasePaymentWriteOffPostingService(
    MyErpDbContext db,
    ICurrentCompany company,
    IGlJoinedPostingService joined,
    IChartOfAccounts chart,
    ICurrencyLookup currencies,
    IPurchasePaymentAccountMapSource maps) : IPurchasePaymentWriteOffPostingService
{
    /// <summary>Maximum wait for another transaction holding a supplier, payment, payable or write-off key; tests shorten it.</summary>
    internal int LockTimeoutMilliseconds { get; set; } = 15_000;

    internal static string PayableLockResource(long companyId, long payableId) =>
        string.Create(CultureInfo.InvariantCulture, $"ap_payable:{companyId}:{payableId}");

    internal static string SettlementLockResource(long companyId, long settlementId) =>
        string.Create(CultureInfo.InvariantCulture, $"ap_payment_writeoff:{companyId}:{settlementId}");

    public async Task<PurchasePaymentWriteOffPostingResult> PostInCurrentTransactionAsync(
        PurchasePaymentWriteOffPostingCommand? command, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("FI payment write-off posting requires the caller's open SQL transaction.");
        if (!PurchasePaymentWriteOffPostingRules.IsWellFormed(command))
            return Rejected(400, PurchasePaymentWriteOffPostingErrors.InvalidInput);
        if (company.CompanyId != command!.CompanyId || db.CurrentCompanyId != command.CompanyId)
            return Rejected(404, PurchasePaymentWriteOffPostingErrors.SourceNotFound);

        if (!await TryLockAsync(PurchasePaymentPostingService.SupplierLockResource(command.CompanyId, command.SupplierId),
                cancellationToken))
            return Rejected(409, PurchasePaymentWriteOffPostingErrors.LockTimeout);

        var replay = await ReplayAsync(command, cancellationToken);
        if (replay is not null)
            return replay;

        await db.Database.SqlQueryRaw<long>(
            "SELECT [id] AS [Value] FROM dbo.ap_payment_settlement_doc WITH (UPDLOCK, HOLDLOCK) WHERE [id] = {0} AND [company_id] = {1}",
            command.SettlementId, command.CompanyId).ToListAsync(cancellationToken);
        var document = await db.Set<PurchasePaymentSettlementDocument>().AsNoTracking()
            .IgnoreQueryFilters([ErpQueryFilters.SoftDelete])
            .SingleOrDefaultAsync(x => x.Id == command.SettlementId && x.CompanyId == command.CompanyId, cancellationToken);
        if (document is null)
            return Rejected(404, PurchasePaymentWriteOffPostingErrors.SourceNotFound);
        if (!PurchasePaymentWriteOffPostingRules.IsPostable(document))
            return Rejected(422, PurchasePaymentWriteOffPostingErrors.SourceNotPostable);
        var lines = await db.Set<PurchasePaymentSettlementDocumentLine>().AsNoTracking()
            .Where(x => x.CompanyId == command.CompanyId && x.SettlementDocumentId == command.SettlementId)
            .OrderBy(x => x.LineNo).ToListAsync(cancellationToken);
        if (document.SupplierId != command.SupplierId || document.Version != command.SourceVersion
            || !string.Equals(PurchasePaymentWriteOffFingerprint.Create(document, lines), command.Fingerprint,
                StringComparison.Ordinal))
            return Rejected(409, PurchasePaymentWriteOffPostingErrors.SourceMismatch);
        var baseCurrency = (await currencies.GetBaseCurrencyAsync(cancellationToken))?.Code;
        if (!PurchasePaymentWriteOffPostingRules.IsUsable(document, lines, baseCurrency))
            return Rejected(422, PurchasePaymentWriteOffPostingErrors.InvalidSource);

        var payableIds = lines.Select(x => x.PayableId).ToArray(); // ascending: IsUsable proved it
        var keys = new List<string> { PurchasePaymentPostingService.SourceLockResource(command.CompanyId, document.PaymentId) };
        keys.AddRange(payableIds.Select(id => PayableLockResource(command.CompanyId, id)));
        keys.Add(SettlementLockResource(command.CompanyId, command.SettlementId));
        foreach (var key in keys)
        {
            if (!await TryLockAsync(key, cancellationToken))
                return Rejected(409, PurchasePaymentWriteOffPostingErrors.LockTimeout);
        }

        // Committed balances read under the keys: every writer of these rows takes the same keys first.
        var payment = await db.Set<PurchasePaymentSource>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == command.CompanyId && x.SourceType == PurchasePaymentSource.PaymentType
                                       && x.SourceId == document.PaymentId, cancellationToken);
        if (PurchasePaymentWriteOffPostingRules.CheckPayment(payment is null
                    ? null
                    : new(payment.SupplierId, payment.BaseCurrency, payment.BusinessDate, payment.UnappliedAmount),
                document.SupplierId, baseCurrency!, document.BusinessDate, document.TotalAmount) is { } paymentError)
            return Rejected(422, paymentError);

        var payables = await db.Set<PostedPayable>().AsNoTracking()
            .Where(x => x.CompanyId == command.CompanyId && payableIds.Contains(x.Id))
            .Select(x => new PurchasePaymentSettlementPayable(x.Id, x.SupplierId, x.BaseCurrency, x.OpenBaseAmount,
                x.PostingDate))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var lineErrors = PurchasePaymentSettlementDraftService.CheckLines(document.SupplierId, baseCurrency!,
            document.BusinessDate, lines.Select(x => new PurchasePaymentSettlementLineInput(x.PayableId, x.Amount)).ToArray(),
            payables);
        if (lineErrors.Count > 0)
            return new(PurchasePaymentPostingOutcomeKind.Rejected, false, 422,
                PurchasePaymentWriteOffPostingErrors.AllocationInvalid, LineErrors: lineErrors);

        var map = await maps.ReadAsync(command.CompanyId, cancellationToken);
        if (map is not { MappingVersion: > 0 })
            return Rejected(422, PurchasePaymentWriteOffPostingErrors.MappingMissing);

        // BR-FI-046 base-currency journal: Dr AP control, Cr unapplied-payment clearing, write-off total.
        var (draft, invalidLine) = await PostingJournalDraft.BuildAsync(chart, command.CompanyId, map.MappingVersion,
            [(map.PayableAccountCode, document.TotalAmount, 0m), (map.UnappliedPaymentAccountCode, 0m, document.TotalAmount)],
            cancellationToken);
        if (draft is null)
            return Rejected(422, PurchasePaymentWriteOffPostingErrors.AccountInvalid, invalidLine);

        var request = new GlPostingRequest(command.CompanyId,
            new GlPostingSource(command.CompanyId, PurchasePaymentAccountMapStore.PaymentSourceModule,
                PurchasePaymentSettlement.SettlementType, command.SettlementId, command.SourceVersion,
                command.Fingerprint!),
            document.BusinessDate, baseCurrency!, draft, map.MappingVersion);
        var posted = await joined.PostInCurrentTransactionAsync(request, cancellationToken);
        switch (posted.Kind)
        {
            case GlPostingOutcomeKind.Posted when posted.JournalId is > 0:
                break;
            case GlPostingOutcomeKind.Rejected:
                return Rejected(posted.HttpStatus ?? 500, posted.ErrorCode, posted.InvalidLine);
            case GlPostingOutcomeKind.Fault:
                return new(PurchasePaymentPostingOutcomeKind.Fault, false, posted.HttpStatus ?? 500, posted.ErrorCode);
            default:
                // Unchanged: GL already holds the permanent source key but FI has no settlement row for it.
                return await FaultAsync(PurchasePaymentWriteOffPostingErrors.InconsistentState);
        }

        return await WriteAsync(command, document, lines, payment!.Id, baseCurrency!, posted.JournalId.Value,
            cancellationToken);
    }

    private Task<bool> TryLockAsync(string resource, CancellationToken cancellationToken) =>
        PostingServiceSupport.TryLockAsync(db, resource, LockTimeoutMilliseconds, cancellationToken);

    /// <summary>
    /// FI's permanent settlement row decides replay under the supplier key: identical supplier, version and fingerprint →
    /// Unchanged with the committed rows and current balances (the document is not read again); another claim → 409.
    /// Absent → null.
    /// </summary>
    private async Task<PurchasePaymentWriteOffPostingResult?> ReplayAsync(PurchasePaymentWriteOffPostingCommand command,
        CancellationToken cancellationToken)
    {
        var saved = await db.Set<PurchasePaymentSettlement>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == command.CompanyId
                                       && x.SourceType == PurchasePaymentSettlement.SettlementType
                                       && x.SourceId == command.SettlementId, cancellationToken);
        if (saved is null)
            return null;
        if (saved.SupplierId != command.SupplierId || saved.SourceVersion != command.SourceVersion
            || !string.Equals(saved.Fingerprint, command.Fingerprint, StringComparison.Ordinal))
            return Rejected(409, PurchasePaymentWriteOffPostingErrors.SourceConflict);
        var payment = await db.Set<PurchasePaymentSource>().AsNoTracking()
            .SingleAsync(x => x.CompanyId == command.CompanyId && x.Id == saved.PaymentId, cancellationToken);
        var allocations = await (
                from a in db.Set<PurchasePaymentAllocation>().AsNoTracking()
                join p in db.Set<PostedPayable>().AsNoTracking()
                    on new { a.CompanyId, Id = a.PayableId } equals new { p.CompanyId, p.Id }
                where a.CompanyId == command.CompanyId && a.SettlementId == saved.Id
                orderby a.PayableId
                select new PurchasePaymentWriteOffAllocationReceipt(a.PayableId, a.Amount, p.OpenBaseAmount))
            .ToListAsync(cancellationToken);
        return new(PurchasePaymentPostingOutcomeKind.Unchanged, false, 200,
            Receipt: Receipt(command.CompanyId, saved, payment, allocations));
    }

    private async Task<PurchasePaymentWriteOffPostingResult> WriteAsync(PurchasePaymentWriteOffPostingCommand command,
        PurchasePaymentSettlementDocument snapshot, List<PurchasePaymentSettlementDocumentLine> lines,
        long paymentRowId, string baseCurrency, long journalId, CancellationToken cancellationToken)
    {
        var settlement = new PurchasePaymentSettlement
        {
            SupplierId = snapshot.SupplierId,
            SourceId = command.SettlementId,
            SourceVersion = command.SourceVersion,
            Fingerprint = command.Fingerprint!,
            GlJournalId = journalId,
            PaymentId = paymentRowId,
            BusinessDate = snapshot.BusinessDate,
            BaseCurrency = baseCurrency,
            TotalAmount = snapshot.TotalAmount
        };
        PurchasePaymentSource payment;
        var allocations = new List<PurchasePaymentWriteOffAllocationReceipt>(lines.Count);
        try
        {
            // Tracked only from here on, after every check passed, so a rejection never leaves tracked FI rows behind.
            payment = await db.Set<PurchasePaymentSource>()
                .SingleAsync(x => x.CompanyId == command.CompanyId && x.Id == paymentRowId, cancellationToken);
            var ids = lines.Select(x => x.PayableId).ToArray();
            var payables = await db.Set<PostedPayable>()
                .Where(x => x.CompanyId == command.CompanyId && ids.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            db.Set<PurchasePaymentSettlement>().Add(settlement);
            await db.SaveChangesAsync(cancellationToken);
            payment.UnappliedAmount -= snapshot.TotalAmount;
            foreach (var line in lines)
            {
                var payable = payables[line.PayableId];
                db.Set<PurchasePaymentAllocation>().Add(new PurchasePaymentAllocation
                {
                    SettlementId = settlement.Id,
                    PaymentId = paymentRowId,
                    PayableId = line.PayableId,
                    Amount = line.Amount
                });
                payable.OpenAmount = PurchasePaymentWriteOffPostingRules.NextOpenAmount(payable.OpenAmount,
                    payable.OpenBaseAmount, line.Amount,
                    string.Equals(payable.Currency, payable.BaseCurrency, StringComparison.Ordinal));
                payable.OpenBaseAmount -= line.Amount;
                allocations.Add(new(line.PayableId, line.Amount, payable.OpenBaseAmount));
            }
            var document = await db.Set<PurchasePaymentSettlementDocument>()
                .SingleAsync(x => x.Id == command.SettlementId && x.CompanyId == command.CompanyId, cancellationToken);
            document.Status = PurchasePaymentSettlementDocumentStatus.Posted;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateException or DbException or OperationCanceledException
                                       or InvalidOperationException or KeyNotFoundException)
        {
            db.ChangeTracker.Clear();
            return await FaultAsync(PurchasePaymentWriteOffPostingErrors.WriteFailed);
        }

        return new(PurchasePaymentPostingOutcomeKind.Posted, true, 200,
            Receipt: Receipt(command.CompanyId, settlement, payment, allocations));
    }

    private static PurchasePaymentWriteOffPostingReceipt Receipt(long companyId, PurchasePaymentSettlement settlement,
        PurchasePaymentSource payment, IReadOnlyList<PurchasePaymentWriteOffAllocationReceipt> allocations) =>
        new(companyId, settlement.SourceId, settlement.SupplierId, settlement.SourceVersion, settlement.Fingerprint,
            settlement.BaseCurrency, settlement.TotalAmount, payment.SourceId, payment.Id, payment.UnappliedAmount,
            settlement.Id, settlement.GlJournalId, allocations);

    private async Task<PurchasePaymentWriteOffPostingResult> FaultAsync(string code)
    {
        await PostingServiceSupport.RollbackCallerTransactionAsync(db);
        return new(PurchasePaymentPostingOutcomeKind.Fault, false, 500, code);
    }

    private static PurchasePaymentWriteOffPostingResult Rejected(int status, string? code, int? line = null) =>
        new(PurchasePaymentPostingOutcomeKind.Rejected, false, status, code, line);
}
