using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

public sealed record PurchaseSourceQuery : PagedRequest
{
    public long? SupplierId { get; init; }
    /// <summary>PUR purchase invoice ID (the permanent source ID).</summary>
    public long? SourceId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    /// <summary>Only sources whose posted payable still has an open base amount.</summary>
    public bool? OpenOnly { get; init; }
}

public sealed record PurchaseSourceSummary(long Id, long SupplierId, PurchaseSourceType SourceType, long SourceId,
    int SourceVersion, DateOnly BusinessDate, string Currency, string BaseCurrency, decimal GrossAmount,
    decimal BaseGrossAmount, long GlJournalId, long? PayableId, decimal? OpenAmount, decimal? OpenBaseAmount,
    string? SourceDocumentNo = null, string? SupplierCode = null, string? SupplierName = null);

public sealed record PurchasePayableRead(long Id, DateOnly PostingDate, decimal OriginalAmount, decimal OpenAmount,
    decimal OriginalBaseAmount, decimal OpenBaseAmount);

public sealed record PurchaseSourceDetail(PurchaseSourceSummary Source, decimal NetAmount, decimal TaxAmount,
    decimal BaseNetAmount, decimal BaseTaxAmount, decimal ExchangeRate, PurchasePayableRead Payable);

/// <summary>Committed FI purchase payable sources (WU-FI-003c1, ADR-239). Source and payable have no branch,
/// department or owner dimension, so the granted SYS scope permits a company-wide read, as for GL journals.</summary>
public sealed class PurchaseSourceReadService(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, IEnumerable<IFinancePurchaseInvoiceNumberSource> invoiceNumbers,
    ISupplierSelectionOptions suppliers)
{
    public const string ViewPermission = "AP.PURCHASE_SOURCE.VIEW";
    public const string NotFound = "FI.PURCHASE_SOURCE.NOT_FOUND";
    public const string InconsistentState = "FI.PURCHASE_SOURCE.INCONSISTENT_STATE";

    public async Task<PagedResult<PurchaseSourceSummary>> ListAsync(PurchaseSourceQuery request, CancellationToken token)
    {
        await FinanceAccess.RequireAsync(company, authorization, ViewPermission, token);
        request.EnsureValid();
        if (!string.IsNullOrWhiteSpace(request.Keyword))
            throw new RequestValidationException("keyword", "Keyword search is not supported for purchase sources.");
        if (request.SupplierId is <= 0) throw new RequestValidationException("supplierId", "Supplier must be positive.");
        if (request.SourceId is <= 0) throw new RequestValidationException("sourceId", "Source must be positive.");
        if (request.From > request.To) throw new RequestValidationException("to", "End date precedes start date.");
        var sorts = SortSpec.Parse(request.Sort, ["businessDate", "id"], "-businessDate");
        if (sorts.Count != 1) throw new RequestValidationException("sort", "Choose one sort field.");

        var query = from source in db.Set<PurchaseSource>().AsNoTracking()
            join payable in db.Set<PostedPayable>().AsNoTracking() on source.Id equals payable.PurchaseSourceId
                into payables
            from payable in payables.DefaultIfEmpty()
            select new { source, payable };
        if (request.SupplierId is { } supplierId) query = query.Where(x => x.source.SupplierId == supplierId);
        if (request.SourceId is { } sourceId) query = query.Where(x => x.source.SourceId == sourceId);
        if (request.From is { } from) query = query.Where(x => x.source.BusinessDate >= from);
        if (request.To is { } to) query = query.Where(x => x.source.BusinessDate <= to);
        if (request.OpenOnly == true) query = query.Where(x => x.payable != null && x.payable.OpenBaseAmount > 0);
        query = (sorts[0].Field, sorts[0].Descending) switch
        {
            ("id", false) => query.OrderBy(x => x.source.Id),
            ("id", true) => query.OrderByDescending(x => x.source.Id),
            (_, false) => query.OrderBy(x => x.source.BusinessDate).ThenBy(x => x.source.Id),
            _ => query.OrderByDescending(x => x.source.BusinessDate).ThenByDescending(x => x.source.Id)
        };
        var count = await query.LongCountAsync(token);
        var items = await query.Skip(request.Skip).Take(request.PageSize)
            .Select(x => new PurchaseSourceSummary(x.source.Id, x.source.SupplierId, x.source.SourceType,
                x.source.SourceId, x.source.SourceVersion, x.source.BusinessDate, x.source.Currency,
                x.source.BaseCurrency, x.source.GrossAmount, x.source.BaseGrossAmount, x.source.GlJournalId,
                x.payable == null ? null : x.payable.Id,
                x.payable == null ? null : x.payable.OpenAmount,
                x.payable == null ? null : x.payable.OpenBaseAmount))
            .ToListAsync(token);
        items = await LabelAsync(items, token);
        return PagedResult.Create(items, request, count);
    }

    public async Task<PurchaseSourceDetail> GetAsync(long id, CancellationToken token)
    {
        await FinanceAccess.RequireAsync(company, authorization, ViewPermission, token);
        var source = await db.Set<PurchaseSource>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token)
            ?? throw new NotFoundException(NotFound, "Purchase source", id);
        // Posting writes source and payable atomically (BR-FI-019); a missing payable is never a partial success.
        var payable = await db.Set<PostedPayable>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.PurchaseSourceId == source.Id, token)
            ?? throw new InternalErrorException(InconsistentState, "Purchase source has no posted payable.");
        var summary = new PurchaseSourceSummary(source.Id, source.SupplierId, source.SourceType, source.SourceId,
            source.SourceVersion, source.BusinessDate, source.Currency, source.BaseCurrency, source.GrossAmount,
            source.BaseGrossAmount, source.GlJournalId, payable.Id, payable.OpenAmount, payable.OpenBaseAmount);
        summary = (await LabelAsync([summary], token))[0];
        return new PurchaseSourceDetail(summary, source.NetAmount, source.TaxAmount, source.BaseNetAmount,
            source.BaseTaxAmount, source.ExchangeRate, new PurchasePayableRead(payable.Id, payable.PostingDate,
                payable.OriginalAmount, payable.OpenAmount, payable.OriginalBaseAmount, payable.OpenBaseAmount));
    }

    public async Task<PurchaseSourceDetail> GetByKeyAsync(PurchaseSourceType sourceType, long sourceId,
        CancellationToken token)
    {
        await FinanceAccess.RequireAsync(company, authorization, ViewPermission, token);
        if (!Enum.IsDefined(sourceType)) throw new RequestValidationException("sourceType", "Unknown source type.");
        if (sourceId <= 0) throw new RequestValidationException("sourceId", "Source must be positive.");
        var id = await db.Set<PurchaseSource>().AsNoTracking()
            .Where(x => x.SourceType == sourceType && x.SourceId == sourceId)
            .Select(x => x.Id).SingleOrDefaultAsync(token);
        if (id == 0) throw new NotFoundException(NotFound, "Purchase source", sourceId);
        return await GetAsync(id, token);
    }

    /// <summary>PUR invoice numbers and MD supplier code and name for display; unknown ones stay null.</summary>
    private async Task<List<PurchaseSourceSummary>> LabelAsync(List<PurchaseSourceSummary> rows,
        CancellationToken token)
    {
        if (rows.Count == 0) return [];
        var invoiceIds = rows.Where(x => x.SourceType == PurchaseSourceType.PurchaseInvoice)
            .Select(x => x.SourceId).Distinct().ToArray();
        IReadOnlyDictionary<long, string> numbers = new Dictionary<long, string>();
        if (invoiceIds.Length > 0 && PostingServiceSupport.SingleOrNull(invoiceNumbers) is { } numberSource)
            numbers = await numberSource.GetInvoiceNumbersAsync(db.CurrentCompanyId ?? 0, invoiceIds, token);
        var labels = (await suppliers.SavedAsync([.. rows.Select(x => x.SupplierId).Distinct()], token))
            .ToDictionary(x => x.Id);
        return rows.Select(x =>
        {
            var supplier = labels.GetValueOrDefault(x.SupplierId);
            return x with
            {
                SourceDocumentNo = x.SourceType == PurchaseSourceType.PurchaseInvoice
                    ? numbers.GetValueOrDefault(x.SourceId) : x.SourceDocumentNo,
                SupplierCode = supplier?.Code, SupplierName = supplier?.Name
            };
        }).ToList();
    }
}
