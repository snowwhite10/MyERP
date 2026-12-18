using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>
/// Scoped hand-off of the income category being posted to <see cref="OtherCollectionMappingVersionSource"/> (ADR-258):
/// the GL mapping-version contract is per company, while the other collection map is per company and category.
/// </summary>
public sealed class OtherCollectionPostingScope
{
    public long IncomeCategoryId { get; set; }
}

/// <summary>
/// GL <c>FI/OtherCollection</c> mapping-version source (ADR-258): the version of the
/// <c>gl_other_collection_account_map</c> row for the company and the category the current scope is posting. No
/// category in scope, another company or no row → 0 (GL rejects the posting). Reads on the scoped DbContext, so inside
/// the caller's transaction.
/// </summary>
public sealed class OtherCollectionMappingVersionSource(MyErpDbContext db, OtherCollectionPostingScope scope)
    : IGlPostingMappingVersionSource
{
    public string SourceModule => FinanceModuleContracts.ModuleCode;

    public string SourceType => OtherCollectionSource.CollectionType;

    public async Task<int> ReadCurrentVersionAsync(long companyId, CancellationToken cancellationToken) =>
        companyId <= 0 || db.CurrentCompanyId != companyId || scope.IncomeCategoryId <= 0
            ? 0
            : await db.Set<OtherCollectionAccountMapping>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.IncomeCategoryId == scope.IncomeCategoryId)
                .Select(x => x.Version).SingleOrDefaultAsync(cancellationToken);
}

/// <summary>
/// WU-FI-007a4 (ADR-258; BR-FI-052/053/054/055): posts a saved other collection inside the caller's open transaction on
/// the scoped DbContext. Mirrors <see cref="OtherPaymentPostingService"/> with the opposite sides. Lock order:
/// bank-reference key <c>ar_other_collection_bank:{company}:{bank}:{REFERENCE}</c> (deposit direction), source key
/// <c>ar_other_collection:{company}:{collection}</c>, then the GL period/source keys inside
/// <see cref="IGlJoinedPostingService"/>. Replay is decided by FI's permanent source row before the document is re-read
/// under UPDLOCK. Journal: Dr fund account ledger, Cr mapped income, same base amount; the cash-side debit line is saved
/// to <c>fi_cash_book_line</c> in the same transaction (WU-FI-010a2o2). Rejected results write nothing and keep the
/// caller's transaction open; every Fault rolls it back. Creates no AR receivable, allocation, unapplied cash or
/// credit-exposure change (BR-FI-055).
/// </summary>
internal sealed class OtherCollectionPostingService(
    MyErpDbContext db,
    ICurrentCompany company,
    IGlJoinedPostingService joined,
    IChartOfAccounts chart,
    IFundAccountLookup funds,
    IIncomeExpenseCategoryLookup categories,
    ICurrencyLookup currencies,
    OtherCollectionPostingScope scope) : IOtherCollectionPostingService
{
    /// <summary>Maximum wait for another transaction holding the same collection or reference; tests shorten it.</summary>
    internal int LockTimeoutMilliseconds { get; set; } = 15_000;

    internal static string SourceLockResource(long companyId, long collectionId) =>
        string.Create(CultureInfo.InvariantCulture, $"ar_other_collection:{companyId}:{collectionId}");

    internal static string BankLockResource(long companyId, long bankAccountId, string reference) =>
        string.Create(CultureInfo.InvariantCulture,
            $"ar_other_collection_bank:{companyId}:{bankAccountId}:{CollectionReceiptPostingRules.BankReferenceKey(reference)}");

    public async Task<OtherCollectionPostingResult> PostInCurrentTransactionAsync(OtherCollectionPostingCommand? command,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("FI other collection posting requires the caller's open SQL transaction.");
        if (!OtherCollectionPostingRules.IsWellFormed(command))
            return Rejected(400, OtherCollectionPostingErrors.InvalidInput);
        if (company.CompanyId != command!.CompanyId || db.CurrentCompanyId != command.CompanyId)
            return Rejected(404, OtherCollectionPostingErrors.SourceNotFound);

        // Unlocked first read only names the bank-reference key; everything is decided after the locks.
        var first = await ReadDocumentAsync(command, cancellationToken);
        if (first is null)
            return Rejected(404, OtherCollectionPostingErrors.SourceNotFound);
        if (!await TryLockAsync(BankLockResource(command.CompanyId, first.BankAccountId, first.BankReference),
                cancellationToken)
            || !await TryLockAsync(SourceLockResource(command.CompanyId, command.CollectionId), cancellationToken))
            return Rejected(409, OtherCollectionPostingErrors.LockTimeout);

        var replay = await ReplayAsync(command, cancellationToken);
        if (replay is not null)
            return replay;

        await db.Database.SqlQueryRaw<long>(
            "SELECT [id] AS [Value] FROM dbo.ar_other_collection_doc WITH (UPDLOCK, HOLDLOCK) WHERE [id] = {0} AND [company_id] = {1}",
            command.CollectionId, command.CompanyId).ToListAsync(cancellationToken);
        var document = await ReadDocumentAsync(command, cancellationToken);
        if (document is null)
            return Rejected(404, OtherCollectionPostingErrors.SourceNotFound);
        if (!OtherCollectionPostingRules.IsPostable(document))
            return Rejected(422, OtherCollectionPostingErrors.SourceNotPostable);
        if (document.Version != command.SourceVersion
            || !string.Equals(OtherCollectionFingerprint.Create(document), command.Fingerprint, StringComparison.Ordinal)
            || document.BankAccountId != first.BankAccountId
            || !string.Equals(CollectionReceiptPostingRules.BankReferenceKey(document.BankReference),
                CollectionReceiptPostingRules.BankReferenceKey(first.BankReference), StringComparison.Ordinal))
            return Rejected(409, OtherCollectionPostingErrors.SourceMismatch);
        var baseCurrency = (await currencies.GetBaseCurrencyAsync(cancellationToken))?.Code;
        if (!OtherCollectionPostingRules.IsUsable(document, baseCurrency))
            return Rejected(422, OtherCollectionPostingErrors.InvalidSource);

        // Compared by the column's case-insensitive collation, like the permanent unique index.
        if (await db.Set<OtherCollectionSource>().AsNoTracking().AnyAsync(x => x.CompanyId == command.CompanyId
                && x.BankAccountId == document.BankAccountId && x.BankReference == document.BankReference,
                cancellationToken))
            return Rejected(409, OtherCollectionPostingErrors.BankReferenceDuplicate);

        var category = await categories.FindByIdAsync(document.IncomeCategoryId, cancellationToken);
        if (category is not { IsActive: true, Direction: IncomeExpenseDirection.Income })
            return Rejected(422, OtherCollectionPostingErrors.CategoryInvalid);
        var fund = await funds.FindByIdAsync(document.BankAccountId, cancellationToken);
        if (fund is not { IsActive: true, LedgerAccountCode.Length: > 0 }
            || !string.Equals(fund.CurrencyCode, baseCurrency, StringComparison.Ordinal))
            return Rejected(422, OtherCollectionPostingErrors.FundAccountInvalid);

        var map = await db.Set<OtherCollectionAccountMapping>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == command.CompanyId
                                       && x.IncomeCategoryId == document.IncomeCategoryId, cancellationToken);
        if (map is not { Version: > 0 })
            return Rejected(422, OtherCollectionPostingErrors.MappingMissing);
        var income = await chart.FindByIdAsync(map.IncomeAccountId, cancellationToken);
        if (!OtherCollectionPostingRules.IsIncomeAccount(income))
            return new(OtherCollectionPostingOutcomeKind.Rejected, false, 422,
                OtherCollectionPostingErrors.AccountInvalid, InvalidLine: 2);
        if (string.Equals(fund.LedgerAccountCode, income!.Code, StringComparison.OrdinalIgnoreCase))
            return new(OtherCollectionPostingOutcomeKind.Rejected, false, 422,
                OtherCollectionPostingErrors.AccountInvalid, InvalidLine: 1);

        // BR-FI-053 base-currency journal: Dr fund account ledger, Cr mapped income, same amount.
        var (draft, invalidLine) = await PostingJournalDraft.BuildAsync(chart, command.CompanyId, map.Version,
            [(fund.LedgerAccountCode!, document.Amount, 0m), (income.Code, 0m, document.Amount)], cancellationToken);
        if (draft is null)
            return new(OtherCollectionPostingOutcomeKind.Rejected, false, 422,
                OtherCollectionPostingErrors.AccountInvalid, InvalidLine: invalidLine);

        scope.IncomeCategoryId = document.IncomeCategoryId;
        var request = new GlPostingRequest(command.CompanyId,
            new GlPostingSource(command.CompanyId, FinanceModuleContracts.ModuleCode,
                OtherCollectionSource.CollectionType, command.CollectionId, command.SourceVersion, command.Fingerprint!),
            document.BusinessDate, baseCurrency!, draft, map.Version);
        var posted = await joined.PostInCurrentTransactionAsync(request, cancellationToken);
        switch (posted.Kind)
        {
            case GlPostingOutcomeKind.Posted when posted.JournalId is > 0:
                break;
            case GlPostingOutcomeKind.Rejected:
                return new(OtherCollectionPostingOutcomeKind.Rejected, false, posted.HttpStatus ?? 500,
                    posted.ErrorCode, InvalidLine: posted.InvalidLine);
            case GlPostingOutcomeKind.Fault:
                return new(OtherCollectionPostingOutcomeKind.Fault, false, posted.HttpStatus ?? 500, posted.ErrorCode);
            default:
                // Unchanged: GL already holds the permanent source key but FI has no source row for it.
                return await FaultAsync(OtherCollectionPostingErrors.InconsistentState);
        }

        return await WriteAsync(command, document, category.Name, income.Id, map.Version, baseCurrency!, posted.JournalId.Value,
            cancellationToken);
    }

    private Task<bool> TryLockAsync(string resource, CancellationToken cancellationToken) =>
        PostingServiceSupport.TryLockAsync(db, resource, LockTimeoutMilliseconds, cancellationToken);

    /// <summary>Saved document including soft-deleted rows (a deleted one answers 422, not 404).</summary>
    private Task<OtherCollectionDocument?> ReadDocumentAsync(OtherCollectionPostingCommand command,
        CancellationToken cancellationToken) =>
        db.Set<OtherCollectionDocument>().AsNoTracking().IgnoreQueryFilters([ErpQueryFilters.SoftDelete])
            .SingleOrDefaultAsync(x => x.Id == command.CollectionId && x.CompanyId == command.CompanyId,
                cancellationToken);

    /// <summary>
    /// FI's permanent source row decides replay under the locks: identical version and fingerprint → Unchanged with the
    /// committed IDs (no GL, document or audit write); another claim → 409. Absent → null (new posting).
    /// </summary>
    private async Task<OtherCollectionPostingResult?> ReplayAsync(OtherCollectionPostingCommand command,
        CancellationToken cancellationToken)
    {
        var saved = await db.Set<OtherCollectionSource>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == command.CompanyId
                                       && x.SourceType == OtherCollectionSource.CollectionType
                                       && x.SourceId == command.CollectionId, cancellationToken);
        if (saved is null)
            return null;
        if (saved.SourceVersion != command.SourceVersion
            || !string.Equals(saved.Fingerprint, command.Fingerprint, StringComparison.Ordinal))
            return Rejected(409, OtherCollectionPostingErrors.SourceConflict);
        return new(OtherCollectionPostingOutcomeKind.Unchanged, false, 200, Receipt: Receipt(saved));
    }

    private async Task<OtherCollectionPostingResult> WriteAsync(OtherCollectionPostingCommand command,
        OtherCollectionDocument snapshot, string categoryLabel, long incomeAccountId, int mappingVersion, string baseCurrency, long journalId,
        CancellationToken cancellationToken)
    {
        var journal = await db.Set<GlJournal>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == command.CompanyId && x.Id == journalId, cancellationToken);
        var cashLeg = await db.Set<GlJournalLine>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == command.CompanyId && x.JournalId == journalId
                && x.Sequence == 1, cancellationToken);
        if (journal is null || cashLeg is null || journal.BusinessDate != snapshot.BusinessDate
            || journal.BaseCurrency != baseCurrency || cashLeg.Credit != 0m
            || cashLeg.Debit != snapshot.Amount)
            return await FaultAsync(OtherCollectionPostingErrors.InconsistentState);
        var row = new OtherCollectionSource
        {
            SourceId = command.CollectionId,
            SourceVersion = command.SourceVersion,
            Fingerprint = command.Fingerprint!,
            GlJournalId = journalId,
            BusinessDate = snapshot.BusinessDate,
            IncomeCategoryId = snapshot.IncomeCategoryId,
            IncomeCategoryLabel = categoryLabel,
            IncomeAccountId = incomeAccountId,
            MappingVersion = mappingVersion,
            BankAccountId = snapshot.BankAccountId,
            BankReference = snapshot.BankReference,
            BaseCurrency = baseCurrency,
            Amount = snapshot.Amount
        };
        try
        {
            db.Set<OtherCollectionSource>().Add(row);
            db.Set<FiCashBookLine>().Add(new FiCashBookLine
            {
                FundAccountId = snapshot.BankAccountId,
                GlAccountId = cashLeg.AccountId,
                JournalId = journal.Id,
                JournalLineId = cashLeg.Id,
                SourceKeyId = journal.SourceKeyId,
                BusinessDate = journal.BusinessDate,
                PostedAt = journal.CreatedAt,
                Debit = cashLeg.Debit,
                Credit = 0m,
                BaseCurrency = journal.BaseCurrency
            });
            var document = await db.Set<OtherCollectionDocument>()
                .SingleAsync(x => x.Id == command.CollectionId && x.CompanyId == command.CompanyId, cancellationToken);
            document.Status = OtherCollectionDocumentStatus.Posted;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateException or DbException or InvalidOperationException
                                       or OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            return await FaultAsync(OtherCollectionPostingErrors.WriteFailed);
        }

        return new(OtherCollectionPostingOutcomeKind.Posted, true, 200, Receipt: Receipt(row));
    }

    private static OtherCollectionPostingReceipt Receipt(OtherCollectionSource row) =>
        new(row.CompanyId, row.SourceId, row.SourceVersion, row.Fingerprint, row.Id, row.GlJournalId, row.BusinessDate,
            row.IncomeCategoryId, row.IncomeAccountId, row.MappingVersion, row.BankAccountId, row.BankReference,
            row.BaseCurrency, row.Amount);

    private async Task<OtherCollectionPostingResult> FaultAsync(string code)
    {
        await PostingServiceSupport.RollbackCallerTransactionAsync(db);
        return new(OtherCollectionPostingOutcomeKind.Fault, false, 500, code);
    }

    private static OtherCollectionPostingResult Rejected(int status, string code) =>
        new(OtherCollectionPostingOutcomeKind.Rejected, false, status, code);
}
