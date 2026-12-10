using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// Other collection list filters (WU-FI-007b2a, REQ_F4116.2.1). <c>Keyword</c> (≤ 50) matches document number,
/// deposit reference or payer; <see cref="From"/>/<see cref="To"/> are inclusive business dates. Deleted documents
/// are never listed.
/// </summary>
public sealed record OtherCollectionQuery : PagedRequest
{
    public OtherCollectionDocumentStatus? Status { get; init; }
    public long? IncomeCategoryId { get; init; }
    public long? BankAccountId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
}

/// <summary>
/// One list row: non-AR earned income, so there is no customer, receivable or unapplied amount (BR-FI-055).
/// <see cref="JournalId"/> is the committed GL journal once Posted (null before). Category and fund account labels
/// come from MD contracts and are null when MD has no current-company record (ADR-077).
/// </summary>
public sealed record OtherCollectionSummary(long Id, string DocumentNo, string PayerDescription, DateOnly BusinessDate,
    string Currency, decimal Amount, long IncomeCategoryId, string? IncomeCategoryCode, string? IncomeCategoryName,
    long BankAccountId, string? BankAccountCode, string? BankAccountName, string BankReference,
    OtherCollectionDocumentStatus Status, int Version, long? JournalId);

/// <summary>
/// REQ_F4116.2.1 read side (WU-FI-007b2a): current-company live other collection documents with company-wide data
/// scope like the other FI documents (ADR-075). Mirrors <see cref="OtherPaymentQueryService"/>. Sort: one of
/// businessDate (default descending), documentNo, amount, with ID as the stable tie-breaker. MD labels are fetched
/// once per distinct category / fund account on the page.
/// </summary>
public sealed class OtherCollectionQueryService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, IIncomeExpenseCategoryLookup categories, IFundAccountLookup funds)
{
    public const int KeywordMaxLength = 50;
    private static readonly string[] SortFields = ["businessDate", "documentNo", "amount"];

    public async Task<PagedResult<OtherCollectionSummary>> ListAsync(OtherCollectionQuery request,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await FinanceAccess.RequireAsync(currentCompany, authorization, OtherCollectionDocumentService.ViewPermission,
            token);
        request.EnsureValid();
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (request.IncomeCategoryId is <= 0) errors["incomeCategoryId"] = ["Income category must be positive."];
        if (request.BankAccountId is <= 0) errors["bankAccountId"] = ["Fund account must be positive."];
        if (request.Status is { } s && !Enum.IsDefined(s))
            errors["status"] = ["Use Draft, Pending, Rejected, Approved or Posted."];
        if (request.From > request.To) errors["to"] = ["End date must not precede start date."];
        if (request.Keyword is { Length: > KeywordMaxLength })
            errors["keyword"] = ["Keyword must be at most 50 characters."];
        if (errors.Count > 0) throw new RequestValidationException(errors);
        var sorts = SortSpec.Parse(request.Sort, SortFields, "-businessDate");
        if (sorts.Count != 1) throw new RequestValidationException("sort", "Choose one sort field.");

        var query = db.Set<OtherCollectionDocument>().AsNoTracking();
        if (request.Status is { } status) query = query.Where(x => x.Status == status);
        if (request.IncomeCategoryId is { } categoryId) query = query.Where(x => x.IncomeCategoryId == categoryId);
        if (request.BankAccountId is { } bankId) query = query.Where(x => x.BankAccountId == bankId);
        if (request.From is { } from) query = query.Where(x => x.BusinessDate >= from);
        if (request.To is { } to) query = query.Where(x => x.BusinessDate <= to);
        if (request.Keyword?.Trim() is { Length: > 0 } keyword)
            query = query.Where(x => x.DocumentNo.Contains(keyword) || x.BankReference.Contains(keyword)
                || x.PayerDescription.Contains(keyword));
        query = (sorts[0].Field, sorts[0].Descending) switch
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
                x.Id, x.DocumentNo, x.PayerDescription, x.BusinessDate, x.Currency, x.Amount, x.IncomeCategoryId,
                x.BankAccountId, x.BankReference, x.Status, x.Version,
                JournalId = db.Set<OtherCollectionSource>()
                    .Where(p => p.SourceType == OtherCollectionSource.CollectionType && p.SourceId == x.Id)
                    .Select(p => (long?)p.GlJournalId).FirstOrDefault()
            })
            .ToListAsync(token);
        if (rows.Count == 0) return PagedResult.Create(new List<OtherCollectionSummary>(), request, count);

        var categoryLabels = new Dictionary<long, IncomeExpenseCategoryInfo?>();
        foreach (var id in rows.Select(x => x.IncomeCategoryId).Distinct())
            categoryLabels[id] = await categories.FindByIdAsync(id, token);
        var fundLabels = new Dictionary<long, FundAccountInfo?>();
        foreach (var id in rows.Select(x => x.BankAccountId).Distinct())
            fundLabels[id] = await funds.FindByIdAsync(id, token);
        var items = rows.Select(x =>
        {
            var category = categoryLabels[x.IncomeCategoryId];
            var fund = fundLabels[x.BankAccountId];
            return new OtherCollectionSummary(x.Id, x.DocumentNo, x.PayerDescription, x.BusinessDate, x.Currency,
                x.Amount, x.IncomeCategoryId, category?.Code, category?.Name, x.BankAccountId, fund?.Code, fund?.Name,
                x.BankReference, x.Status, x.Version, x.JournalId);
        }).ToList();
        return PagedResult.Create(items, request, count);
    }
}
