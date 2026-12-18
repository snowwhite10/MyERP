using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Finance.Application;

/// <summary>FI-owned, company-authorised Snapshot read of immutable other collection and payment evidence.</summary>
public sealed class FiOtherIncomeExpenseSource(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, ICurrencyLookup currencies, IClock clock) : IFinanceOtherIncomeExpenseSource
{
    public const string ViewPermission = "GL.OTHER_REPORT.VIEW";
    public const string IncompleteCode = "FI.OTHER_REPORT.SOURCE_INCOMPLETE";
    public const long SnapshotCutoffSequence = 1;

    /// <summary>Saved-amount scale for the read (ADR-276): DECIMAL(19,4) storage, not current display decimals.</summary>
    private const int SavedAmountDecimals = OtherIncomeExpenseRules.MaxCurrencyDecimals;

    public async Task<FinanceOtherSourceSnapshot> ReadSnapshotAsync(DateOnly from, DateOnly through,
        string? kindFilter = null, CancellationToken cancellationToken = default)
    {
        OtherIncomeExpenseKind? kind = kindFilter switch
        {
            null => null,
            nameof(OtherIncomeExpenseKind.OtherCollection) => OtherIncomeExpenseKind.OtherCollection,
            nameof(OtherIncomeExpenseKind.OtherPayment) => OtherIncomeExpenseKind.OtherPayment,
            _ => throw new RequestValidationException("kindFilter", "Choose OtherCollection or OtherPayment.")
        };
        var report = await ReadAsync(from, through, kind, cancellationToken);
        return new(report.CompanyId, report.From, report.Through, report.BaseCurrency, kindFilter,
            report.Rows.Select(x => new FinanceOtherSourceLine(x.BusinessDate, x.PostingTime, x.Kind.ToString(),
                x.SourceId, x.DocumentReference, x.CategoryId, x.CategoryLabel, x.AccountCode,
                x.AccountName, x.JournalId, x.BaseCurrency, x.GrossBase, x.SignedBase)).ToArray(),
            report.Totals.Income, report.Totals.Expense, report.Totals.Net,
            report.Totals.IncomeCount, report.Totals.ExpenseCount);
    }

    public async Task<OtherIncomeExpenseReport> ReadAsync(DateOnly from, DateOnly through,
        OtherIncomeExpenseKind? kindFilter = null, CancellationToken cancellationToken = default)
    {
        var actor = await authorization.GetAsync(cancellationToken);
        if (company.CompanyId is not > 0 || actor is null || actor.CompanyId != company.CompanyId
            || actor.UserId <= 0 || actor.RoleIds.Count == 0
            || actor.FilterFor(ViewPermission)?.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Company other income and expense report permission is required.");

        if (from == default || through == default || from > through
            || kindFilter is not null and not (OtherIncomeExpenseKind.OtherCollection or OtherIncomeExpenseKind.OtherPayment))
            throw new RequestValidationException("dateRange", "Choose a valid date range and source kind.");
        if (through.DayNumber - from.DayNumber + 1 > OtherIncomeExpenseRules.MaxRangeDays)
            throw new BusinessRuleException("FI.OTHER_REPORT.RANGE_TOO_LONG", "The report range exceeds 366 days.");
        var currency = await currencies.GetBaseCurrencyAsync(cancellationToken)
            ?? throw new BusinessRuleException("FI.OTHER_REPORT.BASE_CURRENCY_MISSING", "Company base currency is missing.");
        var companyId = actor.CompanyId;
        List<OtherIncomeExpenseSourceRecord?> rows;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, cancellationToken))
        {
            var collections = await db.Set<OtherCollectionSource>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.BusinessDate >= from && x.BusinessDate <= through)
                .ToListAsync(cancellationToken);
            var payments = await db.Set<OtherPaymentSource>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.BusinessDate >= from && x.BusinessDate <= through)
                .ToListAsync(cancellationToken);
            // Verify the full company set before applying the kind filter. A broken source cannot be hidden by a filter.
            if (collections.Count + payments.Count > OtherIncomeExpenseRules.MaxExportRows)
                throw new BusinessRuleException("FI.OTHER_REPORT.TOO_MANY_ROWS", "Narrow the report range.");
            var keys = await db.Set<GlSourceKey>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.SourceModule == FinanceModuleContracts.ModuleCode
                    && (x.SourceType == OtherCollectionSource.CollectionType || x.SourceType == OtherPaymentSource.PaymentType))
                .ToListAsync(cancellationToken);
            var journals = await db.Set<GlJournal>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.Status == GlJournalStatus.Posted)
                .ToListAsync(cancellationToken);
            var lines = await db.Set<GlJournalLine>().AsNoTracking()
                .Where(x => x.CompanyId == companyId).ToListAsync(cancellationToken);
            var collectionDocs = await db.Set<OtherCollectionDocument>().IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.CompanyId == companyId).ToDictionaryAsync(x => x.Id, cancellationToken);
            var paymentDocs = await db.Set<OtherPaymentDocument>().IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.CompanyId == companyId).ToDictionaryAsync(x => x.Id, cancellationToken);
            var collectionSourceIds = collections.Select(x => x.SourceId).ToHashSet();
            var paymentSourceIds = payments.Select(x => x.SourceId).ToHashSet();
            var orphanCollection = collectionDocs.Values.FirstOrDefault(x => x.Status == OtherCollectionDocumentStatus.Posted
                && x.BusinessDate >= from && x.BusinessDate <= through && !collectionSourceIds.Contains(x.Id));
            var orphanPayment = paymentDocs.Values.FirstOrDefault(x => x.Status == OtherPaymentDocumentStatus.Posted
                && x.BusinessDate >= from && x.BusinessDate <= through && !paymentSourceIds.Contains(x.Id));
            if (orphanCollection is not null || orphanPayment is not null)
                throw new BusinessRuleException(IncompleteCode,
                    $"Posted other document {(orphanCollection is null ? "payment" : "collection")}:"
                    + $"{orphanCollection?.Id ?? orphanPayment!.Id} has no permanent FI source.");
            rows = new(collections.Count + payments.Count);
            foreach (var s in collections)
            {
                if (!collectionDocs.TryGetValue(s.SourceId, out var doc)
                    || doc.Status != OtherCollectionDocumentStatus.Posted || doc.BusinessDate != s.BusinessDate
                    || doc.IncomeCategoryId != s.IncomeCategoryId || doc.Currency != s.BaseCurrency
                    || doc.Amount != s.Amount)
                    throw new BusinessRuleException(IncompleteCode, $"Other collection source {s.Id} has inconsistent document evidence.");
                rows.Add(Record(s.Id, s.SourceId, OtherIncomeExpenseKind.OtherCollection, s.SourceType,
                    s.SourceVersion, s.Fingerprint, s.GlJournalId, s.BusinessDate, s.IncomeCategoryId,
                    s.IncomeCategoryLabel, s.IncomeAccountId, s.MappingVersion, s.BaseCurrency, s.Amount,
                    doc.DocumentNo, keys, journals, lines, companyId));
            }
            foreach (var s in payments)
            {
                if (!paymentDocs.TryGetValue(s.SourceId, out var doc)
                    || doc.Status != OtherPaymentDocumentStatus.Posted || doc.BusinessDate != s.BusinessDate
                    || doc.ExpenseCategoryId != s.ExpenseCategoryId || doc.Currency != s.BaseCurrency
                    || doc.Amount != s.Amount)
                    throw new BusinessRuleException(IncompleteCode, $"Other payment source {s.Id} has inconsistent document evidence.");
                rows.Add(Record(s.Id, s.SourceId, OtherIncomeExpenseKind.OtherPayment, s.SourceType,
                    s.SourceVersion, s.Fingerprint, s.GlJournalId, s.BusinessDate, s.ExpenseCategoryId,
                    s.ExpenseCategoryLabel, s.ExpenseAccountId, s.MappingVersion, s.BaseCurrency, s.Amount,
                    doc.DocumentNo, keys, journals, lines, companyId));
            }
            await tx.CommitAsync(cancellationToken);
        }

        var selected = kindFilter is null ? rows : rows.Where(x => x!.Kind == kindFilter).ToList();
        var result = OtherIncomeExpenseRules.Read(new OtherIncomeExpenseScope(companyId, from, through,
            SnapshotCutoffSequence, currency.Code, SavedAmountDecimals, kindFilter), selected);
        if (result.Status == OtherIncomeExpenseStatus.Complete) return result.Report!;
        var detail = result.Status == OtherIncomeExpenseStatus.Incomplete
            ? string.Join(", ", result.Incomplete.Select(x => $"{x.SourceId}:{x.Reason}"))
            : string.Join(", ", result.Errors.Select(x => $"{x.Collection}[{x.Index}].{x.Field}:{x.Error}"));
        throw new BusinessRuleException(IncompleteCode, "Committed other income or expense evidence is incomplete: " + detail);
    }

    private OtherIncomeExpenseSourceRecord Record(long id, long documentId, OtherIncomeExpenseKind kind,
        string sourceType, int sourceVersion, string fingerprint, long journalId, DateOnly businessDate,
        long categoryId, string? categoryLabel, long accountId, int mappingVersion, string baseCurrency,
        decimal amount, string? documentNumber, IReadOnlyList<GlSourceKey> keys,
        IReadOnlyList<GlJournal> journals, IReadOnlyList<GlJournalLine> lines, long companyId)
    {
        var matchingKeys = keys.Where(x => x.SourceType == sourceType && x.SourceId == documentId).ToArray();
        var key = matchingKeys.Length == 1 ? matchingKeys[0] : null;
        var matchingJournals = key is null ? [] : journals.Where(x => x.SourceKeyId == key.Id).ToArray();
        var journal = matchingJournals.Length == 1 ? matchingJournals[0] : null;
        var matchingLines = journal is null ? [] : lines.Where(x => x.JournalId == journal.Id).ToArray();
        var matchingAccounts = matchingLines.Where(x => x.AccountId == accountId).ToArray();
        var account = matchingAccounts.Length == 1 ? matchingAccounts[0] : null;
        var valid = key is not null && key.SourceVersion == sourceVersion && key.Fingerprint == fingerprint
            && sourceType == (kind == OtherIncomeExpenseKind.OtherCollection
                ? OtherCollectionSource.CollectionType : OtherPaymentSource.PaymentType)
            && journal is not null && journal.Id == journalId && journal.BusinessDate == businessDate
            && journal.BaseCurrency == baseCurrency && journal.TotalDebit == amount && journal.TotalCredit == amount
            && matchingLines.Length == 2 && account is not null && account.MappingVersion == mappingVersion
            && (kind == OtherIncomeExpenseKind.OtherCollection
                ? account.Debit == 0m && account.Credit == amount
                : account.Debit == amount && account.Credit == 0m)
            && matchingLines.Sum(x => x.Debit) == amount && matchingLines.Sum(x => x.Credit) == amount;
        if (!valid || string.IsNullOrWhiteSpace(documentNumber))
            throw new BusinessRuleException(IncompleteCode,
                $"Committed {kind} source {id} has missing or inconsistent document, GL key, journal or account evidence.");
        return new(id, companyId, kind, documentNumber, categoryId, categoryLabel, account!.AccountCode,
            account.AccountName, journalId, businessDate, new DateTimeOffset(journal!.CreatedAt, clock.Offset),
            OtherIncomeExpenseSourceState.Posted, SnapshotCutoffSequence, baseCurrency, amount);
    }
}
