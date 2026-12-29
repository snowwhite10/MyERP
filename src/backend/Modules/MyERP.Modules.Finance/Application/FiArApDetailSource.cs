using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// FI owner reads of AR and AP detail as-of reports (REQ_F4115.13.1–2, BR-FI-124～128). Each read uses a SQL
/// Snapshot transaction to verify committed GL and FI facts; <see cref="ArApDetailAsOfRules"/> computes rows and
/// full-set totals. Any evidence gap fails the entire read with a named 422. Reads change nothing.
/// 單據參考優先使用 SD 發票單號／PUR 供應商發票號碼（經各自的顯示用單號埠）；找不到時保留 <c>模組/類型/ID</c>。
/// </summary>
public sealed class FiArApDetailSource(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, ICurrencyLookup currencies, ICustomerLabels customers, IClock clock,
    ISupplierSelectionOptions suppliers, IEnumerable<IFinanceSalesInvoiceNumberSource>? salesInvoiceNumbers = null,
    IEnumerable<IFinancePurchaseInvoiceNumberSource>? purchaseInvoiceNumbers = null)
{
    public const string ReceivableViewPermission = "AR.DETAIL.VIEW";
    public const string PayableViewPermission = "AP.DETAIL.VIEW";
    public const string PayableIncompleteCode = "FI.AP_DETAIL.SOURCE_INCOMPLETE";
    public const string PayableInvalidCode = "FI.AP_DETAIL.SOURCE_INVALID";
    public const string PayablePartnerNotFoundCode = "FI.AP_DETAIL.SUPPLIER_NOT_FOUND";
    public const string IncompleteCode = "FI.AR_DETAIL.SOURCE_INCOMPLETE";
    public const string InvalidCode = "FI.AR_DETAIL.SOURCE_INVALID";
    public const string PartnerNotFoundCode = "FI.AR_DETAIL.CUSTOMER_NOT_FOUND";
    public const string BaseCurrencyMissingCode = "FI.AR_DETAIL.BASE_CURRENCY_MISSING";

    /// <summary>
    /// The Snapshot transaction is the committed cutoff of this read; every fact in it is committed at sequence 1.
    /// The durable cutoff identity is the saved manifest ID (next slice, ADR-094).
    /// </summary>
    public const long SnapshotCutoffSequence = 1;

    private const int MaxListedIds = 20;

    /// <summary>
    /// Scale the as-of read validates saved amounts against (ADR-276): the DECIMAL(19,4) storage scale of posted FI
    /// and GL amounts, not the base currency's current display decimals, which may be edited after posting and never
    /// make immutable posted history unreadable.
    /// </summary>
    private const int SavedAmountDecimals = ArApDetailAsOfRules.MaxCurrencyDecimals;

    /// <summary>
    /// Report allocation key: FI credit and settlement allocations live in different tables, so their row IDs may
    /// coincide. The key keeps both kind and immutable FI row ID (credit = 2·id, settlement = 2·id + 1).
    /// </summary>
    public static long AllocationKey(ArApAllocationKind kind, long fiAllocationId) =>
        fiAllocationId is <= 0 or > long.MaxValue / 2 - 1
            ? throw new ArgumentOutOfRangeException(nameof(fiAllocationId))
            : checked(fiAllocationId * 2 + (kind == ArApAllocationKind.Settlement ? 1 : 0));

    public static (ArApAllocationKind Kind, long FiAllocationId) DecodeAllocationKey(long key) =>
        key <= 0 ? throw new ArgumentOutOfRangeException(nameof(key))
            : (key % 2 == 0 ? ArApAllocationKind.Credit : ArApAllocationKind.Settlement, key / 2);

    public async Task<ArApDetailReport> ReadReceivablesAsOfAsync(DateOnly asOf, long? customerId,
        bool includeZeroOpen, CancellationToken cancellationToken = default)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var invalid = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (asOf == default) invalid["asOf"] = ["Choose an as-of date."];
        if (customerId is <= 0) invalid["customerId"] = ["Choose a valid customer."];
        if (invalid.Count > 0) throw new RequestValidationException(invalid);

        var currency = await currencies.GetBaseCurrencyAsync(cancellationToken)
            ?? throw new BusinessRuleException(BaseCurrencyMissingCode, "Company base currency is missing.");
        if (customerId is { } requested
            && !(await customers.GetLabelsAsync([requested], cancellationToken)).ContainsKey(requested))
            throw new NotFoundException(PartnerNotFoundCode, "customer", requested);

        var companyId = actor.CompanyId;
        Evidence evidence;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, cancellationToken))
        {
            evidence = await ReadEvidenceAsync(companyId, asOf, currency.Code, cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }

        var partnerIds = evidence.Principals.Select(x => x.CustomerId).Distinct().ToArray();
        var labels = partnerIds.Length == 0
            ? new Dictionary<long, CustomerLabel>()
            : await customers.GetLabelsAsync(partnerIds, cancellationToken);
        var unlabelled = evidence.Principals.Where(x => !labels.ContainsKey(x.CustomerId))
            .Select(x => x.SourceId).ToArray();
        if (unlabelled.Length > 0) throw Incomplete("customer label", unlabelled);
        var invoiceNumbers = await NumbersAsync(salesInvoiceNumbers, companyId,
            evidence.Principals.Where(x => customerId is null || x.CustomerId == customerId).Select(x => x.SourceId),
            (source, ids) => source.GetInvoiceNumbersAsync(companyId, ids, cancellationToken));

        var principals = evidence.Principals
            .Where(x => customerId is null || x.CustomerId == customerId)
            .Select(x => new ArApPrincipalRecord(x.ReceivableId, companyId, ArApDirection.Receivable, x.CustomerId,
                Label(labels[x.CustomerId]), "SD", "Invoice", x.SourceId,
                Reference(invoiceNumbers, x.SourceId, "SD/Invoice/"), x.JournalId, x.BusinessDate,
                new DateTimeOffset(x.PostedAt, clock.Offset), ArApSourceState.Posted, SnapshotCutoffSequence,
                currency.Code, x.DocumentCurrency, x.OriginalBase))
            .ToList();
        var principalIds = principals.Select(x => x.PrincipalId).ToHashSet();
        var allocations = evidence.Allocations.Where(x => principalIds.Contains(x.ReceivableId))
            .Select(x => new ArApAllocationRecord(AllocationKey(x.Kind, x.Id), companyId, x.ReceivableId, x.Kind,
                x.BusinessDate, ArApSourceState.Posted, SnapshotCutoffSequence, currency.Code, x.Amount, x.JournalId))
            .ToList();

        var result = ArApDetailAsOfRules.Read(
            new ArApDetailScope(companyId, ArApDirection.Receivable, customerId, asOf, SnapshotCutoffSequence,
                currency.Code, SavedAmountDecimals, includeZeroOpen),
            principals, allocations);
        return result.Status switch
        {
            ArApDetailStatus.Complete => result.Report!,
            ArApDetailStatus.Incomplete => throw Incomplete(
                string.Join(',', result.Incomplete.Select(x => x.Reason).Distinct()),
                result.Incomplete.Select(x => x.SourceId ?? x.PrincipalId ?? 0).Where(x => x > 0)),
            _ => throw new InternalErrorException(InvalidCode, "Committed receivable evidence is invalid: " + Describe(result.Errors))
        };
    }

    /// <summary>
    /// AP as-of view. Reuses the FI supplier-statement reader's verified Posted GL/source/settlement chain in one
    /// Snapshot transaction, then joins immutable payable provenance and allocation-to-payable identity. Unapplied
    /// payment sources have no allocation and therefore cannot reduce an AP principal.
    /// </summary>
    public async Task<ArApDetailReport> ReadPayablesAsOfAsync(DateOnly asOf, long? supplierId,
        bool includeZeroOpen, CancellationToken cancellationToken = default)
    {
        var actor = await authorization.GetAsync(cancellationToken);
        if (company.CompanyId is not > 0 || actor is null || actor.CompanyId != company.CompanyId
            || actor.UserId <= 0 || actor.FilterFor(PayableViewPermission)?.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Company AP detail permission is required.");
        var invalid = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (asOf == default) invalid["asOf"] = ["Choose an as-of date."];
        if (supplierId is <= 0) invalid["supplierId"] = ["Choose a valid supplier."];
        if (invalid.Count > 0) throw new RequestValidationException(invalid);
        var currency = await currencies.GetBaseCurrencyAsync(cancellationToken)
            ?? throw new BusinessRuleException(BaseCurrencyMissingCode, "Company base currency is missing.");
        if (supplierId is { } requested && !(await suppliers.SavedAsync([requested], cancellationToken))
            .Any(x => x.Id == requested))
            throw new NotFoundException(PayablePartnerNotFoundCode, "supplier", requested);

        IReadOnlyList<FiStatementMovement> movements;
        Dictionary<long, PostedPayable> payableById;
        Dictionary<long, PurchaseSource> sourceById;
        Dictionary<long, PurchasePaymentAllocation> allocationById;
        List<CreditEvidence> credits;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, cancellationToken))
        {
            // A saved FI origin in another base currency cannot be silently omitted from this company report.
            var wrongInvoice = await db.Set<PurchaseSource>().AsNoTracking()
                .Where(x => x.CompanyId == actor.CompanyId && x.BusinessDate <= asOf
                    && x.BaseCurrency != currency.Code)
                .Select(x => (long?)x.SourceId).FirstOrDefaultAsync(cancellationToken);
            var wrongSettlement = await db.Set<PurchasePaymentSettlement>().AsNoTracking()
                .Where(x => x.CompanyId == actor.CompanyId && x.BusinessDate <= asOf
                    && x.BaseCurrency != currency.Code)
                .Select(x => (long?)x.SourceId).FirstOrDefaultAsync(cancellationToken);
            if (wrongInvoice is not null || wrongSettlement is not null)
                throw PayableIncomplete("base currency mismatch", new[] { wrongInvoice, wrongSettlement }
                    .Where(x => x is not null).Select(x => x!.Value));
            try
            {
                movements = await new FiSupplierStatementSourceReader(db).ReadAllVerifiedAsync(
                    actor.CompanyId, currency.Code, asOf, cancellationToken);
            }
            catch (BusinessRuleException ex) when (ex.ErrorCode == "FI.STATEMENT.SOURCE_INCOMPLETE")
            {
                throw new BusinessRuleException(PayableIncompleteCode, ex.Message);
            }
            var principalIds = movements.Where(x => x.Kind == FiStatementMovementKind.Charge)
                .Select(x => x.LineId).Distinct().ToArray();
            payableById = await db.Set<PostedPayable>().AsNoTracking()
                .Where(x => x.CompanyId == actor.CompanyId && principalIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            var sourceIds = payableById.Values.Select(x => x.PurchaseSourceId).Distinct().ToArray();
            sourceById = await db.Set<PurchaseSource>().AsNoTracking()
                .Where(x => x.CompanyId == actor.CompanyId && sourceIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            var allocationIds = movements.Where(x => x.Kind == FiStatementMovementKind.Allocation)
                .Select(x => x.LineId).Distinct().ToArray();
            allocationById = await db.Set<PurchasePaymentAllocation>().AsNoTracking()
                .Where(x => x.CompanyId == actor.CompanyId && allocationIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            credits = await ReadPurchaseCreditsAsync(actor.CompanyId, asOf, currency.Code, cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }

        var partnerIds = movements.Select(x => x.PartnerId).Distinct().ToArray();
        IReadOnlyList<SupplierSelectionOption> options = partnerIds.Length == 0
            ? [] : await suppliers.SavedAsync(partnerIds, cancellationToken);
        var labels = options.ToDictionary(x => x.Id);
        var invoiceNumbers = await NumbersAsync(purchaseInvoiceNumbers, actor.CompanyId,
            payableById.Values.Select(x => sourceById.TryGetValue(x.PurchaseSourceId, out var s) ? s.SourceId : 0),
            (source, ids) => source.GetInvoiceNumbersAsync(actor.CompanyId, ids, cancellationToken));
        var missing = new SortedSet<long>();
        var principals = new List<ArApPrincipalRecord>();
        var allocations = new List<ArApAllocationRecord>();
        foreach (var movement in movements)
        {
            if (movement.Kind == FiStatementMovementKind.Charge)
            {
                if (!payableById.TryGetValue(movement.LineId, out var payable)
                    || !sourceById.TryGetValue(payable.PurchaseSourceId, out var source)
                    || !labels.TryGetValue(movement.PartnerId, out var label))
                {
                    missing.Add(movement.SourceId);
                    continue;
                }
                if (supplierId is not null && movement.PartnerId != supplierId) continue;
                var labelText = (label.Code + " " + label.Name).Trim();
                if (labelText.Length > ArApDetailAsOfRules.MaxLabelLength)
                    labelText = labelText[..ArApDetailAsOfRules.MaxLabelLength];
                principals.Add(new ArApPrincipalRecord(payable.Id, actor.CompanyId, ArApDirection.Payable,
                    movement.PartnerId, labelText, "PUR", "PurchaseInvoice", source.SourceId,
                    Reference(invoiceNumbers, source.SourceId, "PUR/PurchaseInvoice/"),
                    movement.JournalId, movement.BusinessDate,
                    new DateTimeOffset(movement.PostingTime, clock.Offset), ArApSourceState.Posted,
                    SnapshotCutoffSequence, currency.Code, source.Currency, movement.BaseAmount));
            }
            else if (movement.Kind == FiStatementMovementKind.Allocation)
            {
                if (!allocationById.TryGetValue(movement.LineId, out var allocation))
                {
                    missing.Add(movement.SourceId);
                    continue;
                }
                if (supplierId is not null && movement.PartnerId != supplierId) continue;
                allocations.Add(new ArApAllocationRecord(AllocationKey(ArApAllocationKind.Settlement, allocation.Id),
                    actor.CompanyId, allocation.PayableId, ArApAllocationKind.Settlement,
                    movement.BusinessDate, ArApSourceState.Posted, SnapshotCutoffSequence,
                    currency.Code, movement.BaseAmount, movement.JournalId));
            }
        }
        if (missing.Count > 0) throw PayableIncomplete("source evidence", missing);
        foreach (var credit in credits)
        {
            // Validate every company credit before applying the optional supplier filter.
            if (!payableById.TryGetValue(credit.PayableId, out var payable)
                || payable.SupplierId != credit.SupplierId || payable.PostingDate > credit.BusinessDate)
            {
                missing.Add(credit.DocumentId);
                continue;
            }
            if (supplierId is not null && credit.SupplierId != supplierId) continue;
            allocations.Add(new ArApAllocationRecord(AllocationKey(ArApAllocationKind.Credit, credit.AllocationId),
                actor.CompanyId, credit.PayableId, ArApAllocationKind.Credit, credit.BusinessDate,
                ArApSourceState.Posted, SnapshotCutoffSequence, currency.Code, credit.Amount, credit.JournalId));
        }
        if (missing.Count > 0) throw PayableIncomplete("purchase credit evidence", missing);
        var result = ArApDetailAsOfRules.Read(new ArApDetailScope(actor.CompanyId, ArApDirection.Payable,
            supplierId, asOf, SnapshotCutoffSequence, currency.Code, SavedAmountDecimals, includeZeroOpen),
            principals, allocations);
        return result.Status switch
        {
            ArApDetailStatus.Complete => result.Report!,
            ArApDetailStatus.Incomplete => throw PayableIncomplete(
                string.Join(',', result.Incomplete.Select(x => x.Reason).Distinct()),
                result.Incomplete.Select(x => x.SourceId ?? x.PrincipalId ?? 0).Where(x => x > 0)),
            _ => throw new InternalErrorException(PayableInvalidCode, "Committed payable evidence is invalid: " + Describe(result.Errors))
        };
    }

    /// <summary>經擁有模組的顯示用單號埠取得發票號碼（只供顯示）；未註冊或 ID 為空時回傳空集合。</summary>
    private static async Task<IReadOnlyDictionary<long, string>> NumbersAsync<TSource>(IEnumerable<TSource>? sources,
        long companyId, IEnumerable<long> ids, Func<TSource, long[], Task<IReadOnlyDictionary<long, string>>> read)
        where TSource : class
    {
        var wanted = ids.Where(x => x > 0).Distinct().ToArray();
        return companyId <= 0 || wanted.Length == 0 || sources is null
            || PostingServiceSupport.SingleOrNull(sources) is not { } source
            ? new Dictionary<long, string>() : await read(source, wanted);
    }

    /// <summary>單據參考：有效單號（非空且不超過報表欄寬）優先，否則保留 <c>模組/類型/ID</c>。</summary>
    private static string Reference(IReadOnlyDictionary<long, string> numbers, long sourceId, string fallbackPrefix) =>
        numbers.TryGetValue(sourceId, out var number) && !string.IsNullOrWhiteSpace(number)
            && number.Length <= ArApDetailAsOfRules.MaxReferenceLength
            ? number
            : fallbackPrefix + sourceId.ToString(CultureInfo.InvariantCulture);

    /// <summary>Log-only diagnosis of an invalid read (the 500 body never carries this message).</summary>
    private static string Describe(IReadOnlyList<ArApDetailFieldError> errors) =>
        string.Join("; ", errors.Take(20).Select(e => $"{e.Collection}[{e.Index}].{e.Field}={e.Error}"));

    private sealed record CreditEvidence(long AllocationId, long DocumentId, long SupplierId, long PayableId,
        DateOnly BusinessDate, decimal Amount, long JournalId);

    private async Task<List<CreditEvidence>> ReadPurchaseCreditsAsync(long companyId, DateOnly asOf,
        string baseCurrency, CancellationToken token)
    {
        var sources = await db.Set<PurchaseCreditSource>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.BusinessDate <= asOf).ToArrayAsync(token);
        var sourceIds = sources.Select(x => x.Id).ToArray();
        var lines = await db.Set<PurchaseCreditAllocationSource>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && sourceIds.Contains(x.SourceId)).ToArrayAsync(token);
        var bySource = lines.GroupBy(x => x.SourceId).ToDictionary(x => x.Key, x => x.ToArray());
        var keys = await db.Set<GlSourceKey>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.SourceModule == "FI" && x.SourceType == "PurchaseCredit")
            .ToArrayAsync(token);
        var keyIds = keys.Select(x => x.Id).ToArray();
        var journals = await db.Set<GlJournal>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && keyIds.Contains(x.SourceKeyId)).ToArrayAsync(token);
        var byKey = journals.GroupBy(x => x.SourceKeyId).ToDictionary(x => x.Key, x => x.ToArray());
        var byDocument = sources.GroupBy(x => x.DocumentId).ToDictionary(x => x.Key, x => x.ToArray());
        var seen = new HashSet<long>();
        var result = new List<CreditEvidence>();
        foreach (var key in keys)
        {
            if (!byKey.TryGetValue(key.Id, out var matches) || matches.Length != 1)
            {
                // A key without a journal is not a committed posting; a saved source is checked below.
                continue;
            }
            var journal = matches[0];
            if (journal.BusinessDate > asOf) continue;
            if (!byDocument.TryGetValue(key.SourceId, out var sourceMatches) || sourceMatches.Length != 1)
                throw PayableIncomplete("purchase credit source", [key.SourceId]);
            var source = sourceMatches[0];
            if (journal.Status != GlJournalStatus.Posted || journal.BaseCurrency != baseCurrency
                || source.GlJournalId != journal.Id || source.DocumentVersion != key.SourceVersion
                || source.Fingerprint != key.Fingerprint || source.BusinessDate != journal.BusinessDate
                || source.Currency != baseCurrency || source.SupplierId <= 0 || source.TotalBaseAmount <= 0
                || !bySource.TryGetValue(source.Id, out var allocations) || allocations.Length == 0
                || allocations.Any(x => x.BaseAmount <= 0) || Sum(allocations.Select(x => x.BaseAmount)) != source.TotalBaseAmount)
                throw PayableIncomplete("purchase credit source", [key.SourceId]);
            seen.Add(source.Id);
            result.AddRange(allocations.Select(x => new CreditEvidence(x.Id, source.DocumentId,
                source.SupplierId, x.PayableId, source.BusinessDate, x.BaseAmount, journal.Id)));
        }
        var orphan = sources.Where(x => !seen.Contains(x.Id)).Select(x => x.DocumentId).ToArray();
        if (orphan.Length > 0) throw PayableIncomplete("purchase credit source", orphan);
        return result;
    }

    private static BusinessRuleException PayableIncomplete(string reason, IEnumerable<long> sourceIds)
    {
        var ids = sourceIds.Distinct().Order().ToArray();
        var listed = string.Join(',', ids.Take(MaxListedIds).Select(x => x.ToString(CultureInfo.InvariantCulture)));
        return new BusinessRuleException(PayableIncompleteCode,
            $"Committed payable evidence is incomplete ({reason}); source IDs: {listed}"
            + (ids.Length > MaxListedIds ? $" (+{ids.Length - MaxListedIds} more)." : "."));
    }

    private sealed record PrincipalEvidence(long ReceivableId, long CustomerId, long SourceId, long JournalId,
        DateOnly BusinessDate, DateTime PostedAt, string DocumentCurrency, decimal OriginalBase);

    private sealed record AllocationEvidence(long Id, ArApAllocationKind Kind, long ReceivableId,
        DateOnly BusinessDate, long JournalId, decimal Amount);

    private sealed record Evidence(IReadOnlyList<PrincipalEvidence> Principals,
        IReadOnlyList<AllocationEvidence> Allocations);

    /// <summary>
    /// Reads and cross-checks every committed AR fact dated on or before <paramref name="asOf"/> for all customers;
    /// the partner filter is applied afterwards so a hidden gap cannot shrink the verified set.
    /// </summary>
    private async Task<Evidence> ReadEvidenceAsync(long companyId, DateOnly asOf, string baseCurrency,
        CancellationToken token)
    {
        var missing = new SortedSet<long>();
        var keys = await db.Set<GlSourceKey>().AsNoTracking().Where(x => x.CompanyId == companyId
            && ((x.SourceModule == "SD" && (x.SourceType == "Invoice" || x.SourceType == "Return"))
                || (x.SourceModule == "FI" && x.SourceType == CollectionSettlement.CollectionWriteOffType)))
            .ToListAsync(token);
        var keyIds = keys.Select(x => x.Id).ToArray();
        var journals = await db.Set<GlJournal>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && keyIds.Contains(x.SourceKeyId))
            .ToListAsync(token);
        var byKey = journals.GroupBy(x => x.SourceKeyId).ToDictionary(x => x.Key, x => x.ToArray());
        var eligible = new List<(GlSourceKey Key, GlJournal Journal)>();
        foreach (var key in keys)
        {
            if (!byKey.TryGetValue(key.Id, out var match) || match.Length != 1)
            {
                missing.Add(key.SourceId);
                continue;
            }

            var journal = match[0];
            if (journal.BusinessDate > asOf) continue;
            if (journal.Status != GlJournalStatus.Posted || journal.BaseCurrency != baseCurrency)
                missing.Add(key.SourceId);
            else eligible.Add((key, journal));
        }

        var sources = await db.Set<SalesSource>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.BusinessDate <= asOf).ToListAsync(token);
        var receivables = await db.Set<PostedReceivable>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.PostingDate <= asOf).ToListAsync(token);
        var settlements = await db.Set<CollectionSettlement>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.BusinessDate <= asOf).ToListAsync(token);
        var receiptIds = settlements.Select(x => x.ReceiptId).Distinct().ToArray();
        var receipts = await db.Set<CollectionReceipt>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && receiptIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, token);
        var creditSourceIds = sources.Where(x => x.SourceType == SalesSourceType.Return).Select(x => x.Id).ToArray();
        var credits = await db.Set<CreditAllocation>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && creditSourceIds.Contains(x.CreditSourceId)).ToListAsync(token);
        var settlementIds = settlements.Select(x => x.Id).ToArray();
        var settled = await db.Set<CollectionAllocation>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && settlementIds.Contains(x.SettlementId)).ToListAsync(token);

        var sourceByJournal = sources.GroupBy(x => x.GlJournalId).ToDictionary(x => x.Key, x => x.ToArray());
        var settlementByJournal = settlements.GroupBy(x => x.GlJournalId).ToDictionary(x => x.Key, x => x.ToArray());
        var receivableBySource = receivables.GroupBy(x => (x.SourceType, x.SourceId))
            .ToDictionary(x => x.Key, x => x.ToArray());
        var creditsBySource = credits.GroupBy(x => x.CreditSourceId).ToDictionary(x => x.Key, x => x.ToArray());
        var settledBySettlement = settled.GroupBy(x => x.SettlementId).ToDictionary(x => x.Key, x => x.ToArray());
        var usedSources = new HashSet<long>();
        var usedReceivables = new HashSet<long>();
        var usedSettlements = new HashSet<long>();
        var principals = new List<PrincipalEvidence>();
        var allocations = new List<AllocationEvidence>();
        var deferred = new List<(GlSourceKey Key, GlJournal Journal)>();

        foreach (var (key, journal) in eligible)
        {
            if (key.SourceModule == "FI")
            {
                deferred.Add((key, journal));
                continue;
            }

            if (!sourceByJournal.TryGetValue(journal.Id, out var matches) || matches.Length != 1
                || matches[0].SourceType.ToString() != key.SourceType
                || !ValidSalesEvidence(matches[0], key, journal, baseCurrency))
            {
                missing.Add(key.SourceId);
                continue;
            }

            var source = matches[0];
            usedSources.Add(source.Id);
            if (source.SourceType != SalesSourceType.Invoice) continue;
            if (!receivableBySource.TryGetValue(("Invoice", source.SourceId), out var ar) || ar.Length != 1
                || ar[0].CustomerId != source.CustomerId || ar[0].PostingDate != source.BusinessDate
                || ar[0].BaseCurrency != baseCurrency || ar[0].OriginalBaseAmount != source.BaseGrossAmount)
            {
                missing.Add(source.SourceId);
                continue;
            }

            usedReceivables.Add(ar[0].Id);
            principals.Add(new PrincipalEvidence(ar[0].Id, source.CustomerId, source.SourceId, journal.Id,
                source.BusinessDate, journal.CreatedAt, source.Currency, ar[0].OriginalBaseAmount));
        }

        var principalById = principals.ToDictionary(x => x.ReceivableId);
        foreach (var (key, journal) in eligible.Where(x => x.Key.SourceModule == "SD" && x.Key.SourceType == "Return"))
        {
            if (!sourceByJournal.TryGetValue(journal.Id, out var matches) || matches.Length != 1
                || !usedSources.Contains(matches[0].Id)) continue;
            var source = matches[0];
            if (!creditsBySource.TryGetValue(source.Id, out var lines) || lines.Length == 0
                || Sum(lines.Select(x => x.BaseGrossAmount)) != source.BaseGrossAmount
                || lines.Any(x => !principalById.TryGetValue(x.ReceivableId, out var p)
                    || p.CustomerId != source.CustomerId))
            {
                missing.Add(source.SourceId);
                continue;
            }

            allocations.AddRange(lines.Select(x => new AllocationEvidence(x.Id, ArApAllocationKind.Credit,
                x.ReceivableId, source.BusinessDate, journal.Id, x.BaseGrossAmount)));
        }

        foreach (var (key, journal) in deferred)
        {
            if (!settlementByJournal.TryGetValue(journal.Id, out var matches) || matches.Length != 1)
            {
                missing.Add(key.SourceId);
                continue;
            }

            var settlement = matches[0];
            usedSettlements.Add(settlement.Id);
            if (settlement.SourceId != key.SourceId || settlement.SourceVersion != key.SourceVersion
                || settlement.Fingerprint != key.Fingerprint || settlement.BusinessDate != journal.BusinessDate
                || settlement.BaseCurrency != baseCurrency
                || settlement.SourceType != CollectionSettlement.CollectionWriteOffType
                || !settledBySettlement.TryGetValue(settlement.Id, out var lines) || lines.Length == 0
                || Sum(lines.Select(x => x.Amount)) != settlement.TotalAmount
                || !receipts.TryGetValue(settlement.ReceiptId, out var receipt)
                || receipt.CustomerId != settlement.CustomerId || receipt.BaseCurrency != baseCurrency
                || lines.Any(x => x.ReceiptId != settlement.ReceiptId
                    || !principalById.TryGetValue(x.ReceivableId, out var p) || p.CustomerId != settlement.CustomerId))
            {
                missing.Add(settlement.SourceId);
                continue;
            }

            allocations.AddRange(lines.Select(x => new AllocationEvidence(x.Id, ArApAllocationKind.Settlement,
                x.ReceivableId, settlement.BusinessDate, journal.Id, x.Amount)));
        }

        // Saved FI facts without a matching Posted GL authority are gaps too (FI-RPT-004).
        missing.UnionWith(sources.Where(x => !usedSources.Contains(x.Id)).Select(x => x.SourceId));
        missing.UnionWith(receivables.Where(x => !usedReceivables.Contains(x.Id)).Select(x => x.SourceId));
        missing.UnionWith(settlements.Where(x => !usedSettlements.Contains(x.Id)).Select(x => x.SourceId));
        if (missing.Count > 0) throw Incomplete("source evidence", missing);
        return new Evidence(principals, allocations);
    }

    private async Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token)
    {
        var actor = await authorization.GetAsync(token);
        var filter = actor?.FilterFor(ReceivableViewPermission);
        if (company.CompanyId is not > 0 || actor?.CompanyId != company.CompanyId || actor.UserId <= 0
            || filter is null)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "FI AR detail permission is required.");
        // FI receivables carry no branch, department or owner dimension; a narrower scope cannot be widened.
        if (filter.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Company scope is required for AR detail.");
        return actor;
    }

    private static bool ValidSalesEvidence(SalesSource source, GlSourceKey key, GlJournal journal, string currency) =>
        source.SourceId == key.SourceId && source.SourceVersion == key.SourceVersion
        && source.Fingerprint == key.Fingerprint && source.BusinessDate == journal.BusinessDate
        && source.BaseCurrency == currency && source.CustomerId > 0 && source.BaseGrossAmount > 0m;

    private static string Label(CustomerLabel label)
    {
        var text = (label.Code + " " + label.Name).Trim();
        return text.Length <= ArApDetailAsOfRules.MaxLabelLength ? text : text[..ArApDetailAsOfRules.MaxLabelLength];
    }

    private static decimal Sum(IEnumerable<decimal> values)
    {
        try { return values.Aggregate(0m, (sum, value) => checked(sum + value)); }
        catch (OverflowException) { return decimal.MinValue; }
    }

    private static BusinessRuleException Incomplete(string reason, IEnumerable<long> sourceIds)
    {
        var ids = sourceIds.Distinct().Order().ToArray();
        var listed = string.Join(',', ids.Take(MaxListedIds).Select(x => x.ToString(CultureInfo.InvariantCulture)));
        return new BusinessRuleException(IncompleteCode,
            $"Committed receivable evidence is incomplete ({reason}); source IDs: {listed}"
            + (ids.Length > MaxListedIds ? $" (+{ids.Length - MaxListedIds} more)." : "."));
    }
}
