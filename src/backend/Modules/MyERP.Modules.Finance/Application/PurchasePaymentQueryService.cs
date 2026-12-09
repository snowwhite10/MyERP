using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// Purchase payment list filters (WU-FI-006b3, REQ_F4116.3.1). <c>Keyword</c> (≤ 50) matches document number or bank
/// reference; <see cref="From"/>/<see cref="To"/> are inclusive business dates; <see cref="UnappliedOnly"/> keeps
/// Posted payments whose committed unapplied amount is above zero (the write-off payment picker). Deleted documents are
/// never listed.
/// </summary>
public sealed record PurchasePaymentQuery : PagedRequest
{
    public PurchasePaymentDocumentStatus? Status { get; init; }
    public long? SupplierId { get; init; }
    public long? BankAccountId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public bool UnappliedOnly { get; init; }
}

/// <summary>
/// One payment list row. <see cref="UnappliedAmount"/> and <see cref="JournalId"/> come from the committed posting
/// source and are null until Posted. Supplier and fund account labels come from MD contracts and are null when MD has
/// no current-company record (ADR-077).
/// </summary>
public sealed record PurchasePaymentSummary(long Id, string DocumentNo, long SupplierId, string? SupplierCode,
    string? SupplierName, DateOnly BusinessDate, string Currency, decimal Amount, decimal? UnappliedAmount,
    long BankAccountId, string? BankAccountCode, string? BankAccountName, string BankReference,
    PurchasePaymentDocumentStatus Status, int Version, long? JournalId);

/// <summary>
/// Payment write-off list filters (WU-FI-006b3, REQ_F4116.6.1). <c>Keyword</c> (≤ 50) matches the write-off or payment
/// document number; <see cref="From"/>/<see cref="To"/> are inclusive business dates. Deleted documents are never
/// listed.
/// </summary>
public sealed record PurchasePaymentSettlementQuery : PagedRequest
{
    public PurchasePaymentSettlementDocumentStatus? Status { get; init; }
    public long? SupplierId { get; init; }
    public long? PaymentId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
}

/// <summary>One write-off list row; <see cref="JournalId"/> is the committed write-off journal once Posted.</summary>
public sealed record PurchasePaymentSettlementSummary(long Id, string DocumentNo, long SupplierId,
    string? SupplierCode, string? SupplierName, DateOnly BusinessDate, string Currency, long PaymentId,
    string? PaymentDocumentNo, decimal TotalAmount, int LineCount, PurchasePaymentSettlementDocumentStatus Status,
    int Version, long? JournalId);

/// <summary>
/// REQ_F4116.3.1／6.1 read side (WU-FI-006b3): current-company live purchase payments and payment write-offs with the
/// company-wide data scope of the other FI documents (ADR-075). Sort: one of businessDate (default descending),
/// documentNo, amount (payments) or totalAmount (write-offs), with ID as the stable tie-breaker. MD labels are fetched
/// once per distinct supplier / fund account on the page.
/// </summary>
public sealed class PurchasePaymentQueryService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, ISupplierSelectionOptions suppliers, IFundAccountLookup funds)
{
    public const int KeywordMaxLength = 50;
    private static readonly string[] PaymentSortFields = ["businessDate", "documentNo", "amount"];
    private static readonly string[] SettlementSortFields = ["businessDate", "documentNo", "totalAmount"];

    public async Task<PagedResult<PurchasePaymentSummary>> ListPaymentsAsync(PurchasePaymentQuery request,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await FinanceAccess.RequireAsync(currentCompany, authorization, PurchasePaymentDraftService.ViewPermission,
            token);
        request.EnsureValid();
        var errors = CommonErrors(request.SupplierId, request.From, request.To, request.Keyword);
        if (request.BankAccountId is <= 0) errors["bankAccountId"] = ["Fund account must be positive."];
        if (request.Status is { } s && !Enum.IsDefined(s))
            errors["status"] = ["Use Draft, Pending, Rejected, Approved or Posted."];
        if (errors.Count > 0) throw new RequestValidationException(errors);
        var sort = SingleSort(request.Sort, PaymentSortFields);

        var sources = db.Set<PurchasePaymentSource>().Where(p => p.SourceType == PurchasePaymentSource.PaymentType);
        var query = db.Set<PurchasePaymentDocument>().AsNoTracking();
        if (request.Status is { } status) query = query.Where(x => x.Status == status);
        if (request.SupplierId is { } supplierId) query = query.Where(x => x.SupplierId == supplierId);
        if (request.BankAccountId is { } bankId) query = query.Where(x => x.BankAccountId == bankId);
        if (request.From is { } from) query = query.Where(x => x.BusinessDate >= from);
        if (request.To is { } to) query = query.Where(x => x.BusinessDate <= to);
        if (request.UnappliedOnly)
            query = query.Where(x => x.Status == PurchasePaymentDocumentStatus.Posted
                && sources.Any(p => p.SourceId == x.Id && p.UnappliedAmount > 0m));
        if (request.Keyword?.Trim() is { Length: > 0 } keyword)
            query = query.Where(x => x.DocumentNo.Contains(keyword) || x.BankReference.Contains(keyword));
        query = (sort.Field, sort.Descending) switch
        {
            ("documentNo", false) => query.OrderBy(x => x.DocumentNo).ThenBy(x => x.Id),
            ("documentNo", true) => query.OrderByDescending(x => x.DocumentNo).ThenByDescending(x => x.Id),
            ("amount", false) => query.OrderBy(x => x.Amount).ThenBy(x => x.Id),
            ("amount", true) => query.OrderByDescending(x => x.Amount).ThenByDescending(x => x.Id),
            (_, false) => query.OrderBy(x => x.BusinessDate).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.Id)
        };
        var count = await query.LongCountAsync(token);
        var rows = await query.Skip(request.Skip).Take(request.PageSize)
            .Select(x => new
            {
                x.Id, x.DocumentNo, x.SupplierId, x.BusinessDate, x.Currency, x.Amount, x.BankAccountId,
                x.BankReference, x.Status, x.Version,
                Source = sources.Where(p => p.SourceId == x.Id)
                    .Select(p => new { p.UnappliedAmount, p.GlJournalId }).FirstOrDefault()
            })
            .ToListAsync(token);
        if (rows.Count == 0) return PagedResult.Create(new List<PurchasePaymentSummary>(), request, count);

        var supplierLabels = await SupplierLabelsAsync(rows.Select(x => x.SupplierId), token);
        var fundLabels = new Dictionary<long, FundAccountInfo?>();
        foreach (var id in rows.Select(x => x.BankAccountId).Distinct())
            fundLabels[id] = await funds.FindByIdAsync(id, token);
        var items = rows.Select(x =>
        {
            var supplier = supplierLabels.GetValueOrDefault(x.SupplierId);
            var fund = fundLabels[x.BankAccountId];
            return new PurchasePaymentSummary(x.Id, x.DocumentNo, x.SupplierId, supplier?.Code, supplier?.Name,
                x.BusinessDate, x.Currency, x.Amount, x.Source?.UnappliedAmount, x.BankAccountId, fund?.Code,
                fund?.Name, x.BankReference, x.Status, x.Version, x.Source?.GlJournalId);
        }).ToList();
        return PagedResult.Create(items, request, count);
    }

    public async Task<PagedResult<PurchasePaymentSettlementSummary>> ListSettlementsAsync(
        PurchasePaymentSettlementQuery request, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await FinanceAccess.RequireAsync(currentCompany, authorization,
            PurchasePaymentSettlementDraftService.ViewPermission, token);
        request.EnsureValid();
        var errors = CommonErrors(request.SupplierId, request.From, request.To, request.Keyword);
        if (request.PaymentId is <= 0) errors["paymentId"] = ["Payment must be positive."];
        if (request.Status is { } s && !Enum.IsDefined(s))
            errors["status"] = ["Use Draft, Pending, Rejected, Approved or Posted."];
        if (errors.Count > 0) throw new RequestValidationException(errors);
        var sort = SingleSort(request.Sort, SettlementSortFields);

        // A write-off needs a Posted payment, which can no longer be deleted, so the live payment set suffices.
        var payments = db.Set<PurchasePaymentDocument>();
        var query = db.Set<PurchasePaymentSettlementDocument>().AsNoTracking();
        if (request.Status is { } status) query = query.Where(x => x.Status == status);
        if (request.SupplierId is { } supplierId) query = query.Where(x => x.SupplierId == supplierId);
        if (request.PaymentId is { } paymentId) query = query.Where(x => x.PaymentId == paymentId);
        if (request.From is { } from) query = query.Where(x => x.BusinessDate >= from);
        if (request.To is { } to) query = query.Where(x => x.BusinessDate <= to);
        if (request.Keyword?.Trim() is { Length: > 0 } keyword)
            query = query.Where(x => x.DocumentNo.Contains(keyword)
                || payments.Any(p => p.Id == x.PaymentId && p.DocumentNo.Contains(keyword)));
        query = (sort.Field, sort.Descending) switch
        {
            ("documentNo", false) => query.OrderBy(x => x.DocumentNo).ThenBy(x => x.Id),
            ("documentNo", true) => query.OrderByDescending(x => x.DocumentNo).ThenByDescending(x => x.Id),
            ("totalAmount", false) => query.OrderBy(x => x.TotalAmount).ThenBy(x => x.Id),
            ("totalAmount", true) => query.OrderByDescending(x => x.TotalAmount).ThenByDescending(x => x.Id),
            (_, false) => query.OrderBy(x => x.BusinessDate).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.Id)
        };
        var count = await query.LongCountAsync(token);
        var rows = await query.Skip(request.Skip).Take(request.PageSize)
            .Select(x => new
            {
                x.Id, x.DocumentNo, x.SupplierId, x.BusinessDate, x.Currency, x.PaymentId, x.TotalAmount, x.Status,
                x.Version,
                PaymentDocumentNo = payments.Where(p => p.Id == x.PaymentId).Select(p => p.DocumentNo)
                    .FirstOrDefault(),
                LineCount = db.Set<PurchasePaymentSettlementDocumentLine>()
                    .Count(l => l.SettlementDocumentId == x.Id),
                JournalId = db.Set<PurchasePaymentSettlement>()
                    .Where(p => p.SourceType == PurchasePaymentSettlement.SettlementType && p.SourceId == x.Id)
                    .Select(p => (long?)p.GlJournalId).FirstOrDefault()
            })
            .ToListAsync(token);
        if (rows.Count == 0) return PagedResult.Create(new List<PurchasePaymentSettlementSummary>(), request, count);

        var supplierLabels = await SupplierLabelsAsync(rows.Select(x => x.SupplierId), token);
        var items = rows.Select(x =>
        {
            var supplier = supplierLabels.GetValueOrDefault(x.SupplierId);
            return new PurchasePaymentSettlementSummary(x.Id, x.DocumentNo, x.SupplierId, supplier?.Code,
                supplier?.Name, x.BusinessDate, x.Currency, x.PaymentId, x.PaymentDocumentNo, x.TotalAmount,
                x.LineCount, x.Status, x.Version, x.JournalId);
        }).ToList();
        return PagedResult.Create(items, request, count);
    }

    private static Dictionary<string, string[]> CommonErrors(long? supplierId, DateOnly? from, DateOnly? to,
        string? keyword)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (supplierId is <= 0) errors["supplierId"] = ["Supplier must be positive."];
        if (from > to) errors["to"] = ["End date must not precede start date."];
        if (keyword is { Length: > KeywordMaxLength })
            errors["keyword"] = ["Keyword must be at most 50 characters."];
        return errors;
    }

    private static SortField SingleSort(string? sort, string[] fields)
    {
        var sorts = SortSpec.Parse(sort, fields, "-businessDate");
        if (sorts.Count != 1) throw new RequestValidationException("sort", "Choose one sort field.");
        return sorts[0];
    }

    private async Task<Dictionary<long, SupplierSelectionOption>> SupplierLabelsAsync(IEnumerable<long> ids,
        CancellationToken token)
    {
        var saved = await suppliers.SavedAsync(ids.Distinct().ToArray(), token);
        return saved.ToDictionary(x => x.Id);
    }
}
