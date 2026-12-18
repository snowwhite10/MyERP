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
/// WU-FI-006a4b (ADR-252; BR-FI-166/167): posts a saved Approved purchase payment inside the caller's open transaction
/// on the scoped DbContext. Lock order: supplier key <c>ap_supplier:{company}:{supplier}</c> (shared with 006a4c
/// write-offs), payment source key <c>ap_payment:{company}:{payment}</c>, replay by FI's permanent source row, document
/// re-read under UPDLOCK, then bank-reference key <c>ap_payment_bank:{company}:{bank}:{REFERENCE}</c>, then the GL
/// period/source keys inside <see cref="IGlJoinedPostingService"/>. Journal: Dr mapped unapplied-payment clearing,
/// Cr MD fund account ledger, same base amount. Writes <c>ap_payment_source</c> (unapplied = amount) and marks the
/// document Posted. Rejected results write nothing and keep the caller's transaction open; every Fault rolls it back.
/// WU-FI-010a2p (FI-CASH-026): the same SaveChanges also stores one <c>fi_cash_book_line</c> credit carrying the
/// document's fund account and the original GL cash line, source key, business date and base currency.
/// </summary>
internal sealed class PurchasePaymentPostingService(
    MyErpDbContext db,
    ICurrentCompany company,
    IGlJoinedPostingService joined,
    IChartOfAccounts chart,
    IFundAccountLookup funds,
    ICurrencyLookup currencies,
    IPurchasePaymentAccountMapSource maps) : IPurchasePaymentPostingService
{
    /// <summary>Maximum wait for another transaction holding the same supplier, payment or reference; tests shorten it.</summary>
    internal int LockTimeoutMilliseconds { get; set; } = 15_000;

    internal static string SupplierLockResource(long companyId, long supplierId) =>
        string.Create(CultureInfo.InvariantCulture, $"ap_supplier:{companyId}:{supplierId}");

    internal static string SourceLockResource(long companyId, long paymentId) =>
        string.Create(CultureInfo.InvariantCulture, $"ap_payment:{companyId}:{paymentId}");

    internal static string BankLockResource(long companyId, long bankAccountId, string reference) =>
        string.Create(CultureInfo.InvariantCulture,
            $"ap_payment_bank:{companyId}:{bankAccountId}:{CollectionReceiptPostingRules.BankReferenceKey(reference)}");

    public async Task<PurchasePaymentPostingResult> PostInCurrentTransactionAsync(PurchasePaymentPostingCommand? command,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("FI purchase payment posting requires the caller's open SQL transaction.");
        if (!PurchasePaymentPostingRules.IsWellFormed(command))
            return Rejected(400, PurchasePaymentPostingErrors.InvalidInput);
        if (company.CompanyId != command!.CompanyId || db.CurrentCompanyId != command.CompanyId)
            return Rejected(404, PurchasePaymentPostingErrors.SourceNotFound);

        if (!await TryLockAsync(SupplierLockResource(command.CompanyId, command.SupplierId), cancellationToken)
            || !await TryLockAsync(SourceLockResource(command.CompanyId, command.PaymentId), cancellationToken))
            return Rejected(409, PurchasePaymentPostingErrors.LockTimeout);

        var replay = await ReplayAsync(command, cancellationToken);
        if (replay is not null)
            return replay;

        await db.Database.SqlQueryRaw<long>(
            "SELECT [id] AS [Value] FROM dbo.ap_purchase_payment_doc WITH (UPDLOCK, HOLDLOCK) WHERE [id] = {0} AND [company_id] = {1}",
            command.PaymentId, command.CompanyId).ToListAsync(cancellationToken);
        var document = await db.Set<PurchasePaymentDocument>().AsNoTracking()
            .IgnoreQueryFilters([ErpQueryFilters.SoftDelete])
            .SingleOrDefaultAsync(x => x.Id == command.PaymentId && x.CompanyId == command.CompanyId, cancellationToken);
        if (document is null)
            return Rejected(404, PurchasePaymentPostingErrors.SourceNotFound);
        if (!PurchasePaymentPostingRules.IsPostable(document))
            return Rejected(422, PurchasePaymentPostingErrors.SourceNotPostable);
        if (document.SupplierId != command.SupplierId || document.Version != command.SourceVersion
            || !string.Equals(PurchasePaymentFingerprint.Create(document), command.Fingerprint, StringComparison.Ordinal))
            return Rejected(409, PurchasePaymentPostingErrors.SourceMismatch);
        var baseCurrency = (await currencies.GetBaseCurrencyAsync(cancellationToken))?.Code;
        if (!PurchasePaymentPostingRules.IsUsable(document, baseCurrency))
            return Rejected(422, PurchasePaymentPostingErrors.InvalidSource);

        if (!await TryLockAsync(BankLockResource(command.CompanyId, document.BankAccountId, document.BankReference),
                cancellationToken))
            return Rejected(409, PurchasePaymentPostingErrors.LockTimeout);
        // Compared by the column's case-insensitive collation, like the permanent unique index.
        if (await db.Set<PurchasePaymentSource>().AsNoTracking().AnyAsync(x => x.CompanyId == command.CompanyId
                && x.BankAccountId == document.BankAccountId && x.BankReference == document.BankReference,
                cancellationToken))
            return Rejected(409, PurchasePaymentPostingErrors.BankReferenceDuplicate);

        var map = await maps.ReadAsync(command.CompanyId, cancellationToken);
        if (map is not { MappingVersion: > 0 })
            return Rejected(422, PurchasePaymentPostingErrors.MappingMissing);
        var fund = await funds.FindByIdAsync(document.BankAccountId, cancellationToken);
        if (fund is not { IsActive: true, LedgerAccountCode.Length: > 0 }
            || !string.Equals(fund.CurrencyCode, baseCurrency, StringComparison.Ordinal))
            return Rejected(422, PurchasePaymentPostingErrors.FundAccountInvalid);
        if (string.Equals(fund.LedgerAccountCode, map.UnappliedPaymentAccountCode, StringComparison.OrdinalIgnoreCase))
            return Rejected(422, PurchasePaymentPostingErrors.AccountInvalid, 2);

        // BR-FI-166 base-currency journal: Dr unapplied-payment clearing, Cr fund account ledger, same amount.
        var (draft, invalidLine) = await PostingJournalDraft.BuildAsync(chart, command.CompanyId, map.MappingVersion,
            [(map.UnappliedPaymentAccountCode, document.Amount, 0m), (fund.LedgerAccountCode!, 0m, document.Amount)],
            cancellationToken);
        if (draft is null)
            return Rejected(422, PurchasePaymentPostingErrors.AccountInvalid, invalidLine);

        var request = new GlPostingRequest(command.CompanyId,
            new GlPostingSource(command.CompanyId, PurchasePaymentAccountMapStore.PaymentSourceModule,
                PurchasePaymentAccountMapStore.PaymentType, command.PaymentId, command.SourceVersion, command.Fingerprint!),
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
                // Unchanged: GL already holds the permanent source key but FI has no source row for it.
                return await FaultAsync(PurchasePaymentPostingErrors.InconsistentState);
        }

        return await WriteAsync(command, document, baseCurrency!, posted.JournalId.Value, cancellationToken);
    }

    private Task<bool> TryLockAsync(string resource, CancellationToken cancellationToken) =>
        PostingServiceSupport.TryLockAsync(db, resource, LockTimeoutMilliseconds, cancellationToken);

    /// <summary>
    /// FI's permanent source row decides replay under the locks: identical supplier, version and fingerprint →
    /// Unchanged with the committed IDs (no GL, document or audit write); another claim → 409. Absent → null.
    /// </summary>
    private async Task<PurchasePaymentPostingResult?> ReplayAsync(PurchasePaymentPostingCommand command,
        CancellationToken cancellationToken)
    {
        var saved = await db.Set<PurchasePaymentSource>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == command.CompanyId
                                       && x.SourceType == PurchasePaymentSource.PaymentType
                                       && x.SourceId == command.PaymentId, cancellationToken);
        if (saved is null)
            return null;
        if (saved.SupplierId != command.SupplierId || saved.SourceVersion != command.SourceVersion
            || !string.Equals(saved.Fingerprint, command.Fingerprint, StringComparison.Ordinal))
            return Rejected(409, PurchasePaymentPostingErrors.SourceConflict);
        return new(PurchasePaymentPostingOutcomeKind.Unchanged, false, 200, Receipt: Receipt(saved));
    }

    private async Task<PurchasePaymentPostingResult> WriteAsync(PurchasePaymentPostingCommand command,
        PurchasePaymentDocument snapshot, string baseCurrency, long journalId, CancellationToken cancellationToken)
    {
        var journal = await db.Set<GlJournal>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == command.CompanyId && x.Id == journalId, cancellationToken);
        var cashLeg = await db.Set<GlJournalLine>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == command.CompanyId && x.JournalId == journalId
                && x.Sequence == 2, cancellationToken);
        if (journal is null || cashLeg is null || journal.BusinessDate != snapshot.BusinessDate
            || journal.BaseCurrency != baseCurrency || cashLeg.Debit != 0m || cashLeg.Credit != snapshot.Amount)
            return await FaultAsync(PurchasePaymentPostingErrors.InconsistentState);
        var row = new PurchasePaymentSource
        {
            SupplierId = snapshot.SupplierId,
            SourceId = command.PaymentId,
            SourceVersion = command.SourceVersion,
            Fingerprint = command.Fingerprint!,
            GlJournalId = journalId,
            BusinessDate = snapshot.BusinessDate,
            BankAccountId = snapshot.BankAccountId,
            BankReference = snapshot.BankReference,
            BaseCurrency = baseCurrency,
            Amount = snapshot.Amount,
            UnappliedAmount = snapshot.Amount
        };
        try
        {
            db.Set<PurchasePaymentSource>().Add(row);
            db.Set<FiCashBookLine>().Add(new FiCashBookLine
            {
                FundAccountId = snapshot.BankAccountId,
                GlAccountId = cashLeg.AccountId,
                JournalId = journal.Id,
                JournalLineId = cashLeg.Id,
                SourceKeyId = journal.SourceKeyId,
                BusinessDate = journal.BusinessDate,
                PostedAt = journal.CreatedAt,
                Debit = 0m,
                Credit = cashLeg.Credit,
                BaseCurrency = journal.BaseCurrency
            });
            var document = await db.Set<PurchasePaymentDocument>()
                .SingleAsync(x => x.Id == command.PaymentId && x.CompanyId == command.CompanyId, cancellationToken);
            document.Status = PurchasePaymentDocumentStatus.Posted;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateException or DbException or InvalidOperationException
                                       or OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            return await FaultAsync(PurchasePaymentPostingErrors.WriteFailed);
        }

        return new(PurchasePaymentPostingOutcomeKind.Posted, true, 200, Receipt: Receipt(row));
    }

    private static PurchasePaymentPostingReceipt Receipt(PurchasePaymentSource row) =>
        new(row.CompanyId, row.SourceId, row.SupplierId, row.SourceVersion, row.Fingerprint, row.Id, row.GlJournalId,
            row.BusinessDate, row.BankAccountId, row.BankReference, row.BaseCurrency, row.Amount, row.UnappliedAmount);

    private async Task<PurchasePaymentPostingResult> FaultAsync(string code)
    {
        await PostingServiceSupport.RollbackCallerTransactionAsync(db);
        return new(PurchasePaymentPostingOutcomeKind.Fault, false, 500, code);
    }

    private static PurchasePaymentPostingResult Rejected(int status, string? code, int? line = null) =>
        new(PurchasePaymentPostingOutcomeKind.Rejected, false, status, code, line);
}
