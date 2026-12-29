using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;

namespace MyERP.Modules.Purchasing.Application;

public sealed record RfqAwardSnapshot(long Id, long RfqLineId, long QuotationId,
    long SupplierId, string Reason, decimal Quantity, decimal UnitPrice,
    string CurrencyCode, string BaseCurrencyCode, decimal TaxRatePercent,
    decimal ExchangeRate, long? ExchangeRateId, DateOnly ExchangeRateFrom,
    DateOnly? ExchangeRateTo, DateOnly ComparisonDate, decimal BaseNet,
    decimal BaseTax, decimal BaseGross, long? PurchaseOrderId = null, string? PurchaseOrderNo = null);
public sealed record RfqAwardContext(long RfqId, string DocumentNo, RfqStatus Status,
    int Version, IReadOnlyList<RfqAwardSnapshot> Awards);

public sealed record RfqQuery : PagedRequest
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public RfqStatus? Status { get; init; }
    public long? RequisitionLineId { get; init; }
}

public sealed record RfqSummary(long Id, string DocumentNo, DateOnly BusinessDate,
    DateOnly ReplyDeadline, long OwnerId, RfqStatus Status, int LineCount,
    int InvitationCount, int Version, long? BranchId, long? DepartmentId);
public sealed record RfqLineDetail(long Id, int LineNo, long ItemId, long? RequisitionLineId,
    DateOnly RequiredDate, decimal Quantity, string? Remark, string? ItemCode = null, string? ItemName = null,
    string? RequisitionNo = null, int? RequisitionLineNo = null);
/// <summary>The snapshots are written on sending; <c>SupplierCode</c>/<c>SupplierName</c> are the current master names (VIEW detail only).</summary>
public sealed record RfqInvitationDetail(long Id, long SupplierId, string? SupplierCodeSnapshot,
    string? SupplierNameSnapshot, DateTime? SentAt, string? SupplierCode = null, string? SupplierName = null);
public sealed record RfqDetail(long Id, string DocumentNo, DateOnly BusinessDate,
    DateOnly ReplyDeadline, long OwnerId, RfqStatus Status, string? Remark, DateTime? SentAt,
    DateTime CreatedAt, int Version, long? BranchId, long? DepartmentId,
    IReadOnlyList<RfqLineDetail> Lines, IReadOnlyList<RfqInvitationDetail> Invitations);
public sealed record RfqSourceOption(long Id, string DocumentNo, int LineNo, long ItemId,
    decimal RemainingQuantity, bool IsAvailable = true);

/// <summary>只讀詢價查詢；資料範圍在 SQL 分頁及詳情查詢前套用。</summary>
public sealed class RfqQueryService(MyErpDbContext db, RequisitionCompanyAccess access,
    ICurrentAuthorization authorization, PurchaseReferenceNames? names = null)
{
    public async Task<IReadOnlyList<RfqSourceOption>> SavedSourcesAsync(IReadOnlyCollection<long> ids,
        CancellationToken token = default)
    {
        var companyId = access.RequireCompanyId();
        if (ids.Count == 0) return [];
        return await (from requisition in db.Set<Requisition>().IgnoreQueryFilters().AsNoTracking()
                      join line in db.Set<RequisitionLine>().IgnoreQueryFilters().AsNoTracking()
                          on requisition.Id equals line.RequisitionId
                      where requisition.CompanyId == companyId && line.CompanyId == companyId && ids.Contains(line.Id)
                      select new RfqSourceOption(line.Id, requisition.DocumentNo, line.LineNo, line.ItemId,
                          line.Quantity - line.OrderedQuantity,
                          !requisition.IsDeleted && requisition.Status == RequisitionStatus.Approved &&
                          line.Quantity > line.OrderedQuantity)).ToListAsync(token);
    }
    /// <summary>Only approved current-company requisition lines with remaining quantity are selectable.</summary>
    public async Task<PagedResult<RfqSourceOption>> SourceOptionsAsync(PagedRequest request,
        long? itemId, CancellationToken token = default)
    {
        access.RequireCompanyId();
        request.EnsureValid();
        if (itemId is <= 0) throw new RequestValidationException("itemId", "Item must be positive.");
        var grants = await authorization.GetAsync(token);
        if (grants?.FilterFor(PurchasingPermissions.RfqCreate) is null &&
            grants?.FilterFor(PurchasingPermissions.RfqEdit) is null)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "RFQ create or edit permission is required.");
        var query = from requisition in db.Set<Requisition>().AsNoTracking()
                    join line in db.Set<RequisitionLine>().AsNoTracking() on requisition.Id equals line.RequisitionId
                    where requisition.Status == RequisitionStatus.Approved && line.Quantity > line.OrderedQuantity
                    select new { requisition.DocumentNo, line.Id, line.LineNo, line.ItemId,
                        RemainingQuantity = line.Quantity - line.OrderedQuantity };
        if (itemId is { } selectedItem) query = query.Where(x => x.ItemId == selectedItem);
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(x => x.DocumentNo.Contains(keyword));
        }
        var count = await query.LongCountAsync(token);
        var rows = await query.OrderBy(x => x.DocumentNo).ThenBy(x => x.LineNo).ThenBy(x => x.Id)
            .Skip(request.Skip).Take(request.PageSize)
            .Select(x => new RfqSourceOption(x.Id, x.DocumentNo, x.LineNo, x.ItemId, x.RemainingQuantity))
            .ToListAsync(token);
        return PagedResult.Create(rows, request, count);
    }
    private async Task<DataScopeFilter> ScopeAsync(string permission, CancellationToken token) =>
        (await authorization.GetAsync(token))?.FilterFor(permission)
        ?? throw new ForbiddenException("COMMON.PERMISSION.DENIED", "RFQ permission is required.");

    private static IQueryable<Rfq> ApplyScope(IQueryable<Rfq> query, DataScopeFilter scope) =>
        scope.EffectiveScope switch
        {
            DataScope.Company => query,
            DataScope.Branch => query.Where(x => x.BranchId == scope.BranchId),
            DataScope.Department => query.Where(x => x.DepartmentId == scope.DepartmentId),
            _ => query.Where(x => x.OwnerId == scope.UserId)
        };

    public async Task<PagedResult<RfqSummary>> ListAsync(RfqQuery request, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        access.RequireCompanyId();
        request.EnsureValid();
        if (request.From > request.To)
            throw new RequestValidationException("to", "End date must not precede start date.");
        if (request.RequisitionLineId is <= 0)
            throw new RequestValidationException("requisitionLineId", "Requisition line must be positive.");
        if (request.Status is { } status && !Enum.IsDefined(status))
            throw new RequestValidationException("status", "Unknown status.");
        var sorts = SortSpec.Parse(request.Sort, ["documentNo", "businessDate"], "-businessDate");
        if (sorts.Count != 1)
            throw new RequestValidationException("sort", "Choose one sort field.");
        var query = ApplyScope(db.Set<Rfq>().AsNoTracking(), await ScopeAsync(PurchasingPermissions.RfqView, token));
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(x => x.DocumentNo.Contains(keyword));
        }
        if (request.From is { } from) query = query.Where(x => x.BusinessDate >= from);
        if (request.To is { } to) query = query.Where(x => x.BusinessDate <= to);
        if (request.Status is { } state) query = query.Where(x => x.Status == state);
        if (request.RequisitionLineId is { } lineId)
            query = query.Where(x => x.Lines.Any(line => line.RequisitionLineId == lineId));
        query = (sorts[0].Field, sorts[0].Descending) switch
        {
            ("documentNo", false) => query.OrderBy(x => x.DocumentNo).ThenBy(x => x.Id),
            ("documentNo", true) => query.OrderByDescending(x => x.DocumentNo).ThenByDescending(x => x.Id),
            (_, false) => query.OrderBy(x => x.BusinessDate).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.Id)
        };
        var count = await query.LongCountAsync(token);
        var items = await query.Skip(request.Skip).Take(request.PageSize)
            .Select(x => new RfqSummary(x.Id, x.DocumentNo, x.BusinessDate, x.ReplyDeadline,
                x.OwnerId, x.Status, x.Lines.Count, x.Invitations.Count, x.Version,
                x.BranchId, x.DepartmentId)).ToListAsync(token);
        return PagedResult.Create(items, request, count);
    }

    /// <summary>Saved detail with display codes and names, so that a draft (no snapshots yet) never shows internal IDs (ADR-309).</summary>
    public async Task<RfqDetail> GetAsync(long id, CancellationToken token = default)
    {
        var detail = await GetScopedAsync(id, PurchasingPermissions.RfqView, token);
        if (names is null) return detail;
        var saved = await names.LoadAsync(detail.Invitations.Select(x => x.SupplierId),
            detail.Lines.Select(x => x.ItemId), [], token);
        var sources = (await SavedSourcesAsync([.. detail.Lines.Where(x => x.RequisitionLineId is not null)
            .Select(x => x.RequisitionLineId!.Value).Distinct()], token)).ToDictionary(x => x.Id);
        return detail with
        {
            Lines = [.. detail.Lines.Select(x =>
            {
                var (code, name) = saved.Item(x.ItemId);
                var source = x.RequisitionLineId is { } lineId ? sources.GetValueOrDefault(lineId) : null;
                return x with { ItemCode = code, ItemName = name, RequisitionNo = source?.DocumentNo, RequisitionLineNo = source?.LineNo };
            })],
            Invitations = [.. detail.Invitations.Select(x =>
            {
                var (code, name) = saved.Supplier(x.SupplierId);
                return x with { SupplierCode = code, SupplierName = name };
            })]
        };
    }

    public Task<RfqDetail> GetForEditAsync(long id, CancellationToken token = default) =>
        GetScopedAsync(id, PurchasingPermissions.RfqEdit, token);

    public Task<RfqDetail> GetForQuoteAsync(long id, CancellationToken token = default) =>
        GetScopedAsync(id, PurchasingPermissions.QuotationQuote, token);

    public async Task<RfqAwardContext> GetAwardContextAsync(long id, CancellationToken token = default)
    {
        var rfq = await GetScopedAsync(id, PurchasingPermissions.RfqCompare, token);
        var awards = await db.Set<RfqAward>().AsNoTracking().Where(x => x.RfqId == id)
            .OrderBy(x => x.RfqLineId)
            .Select(x => new RfqAwardSnapshot(x.Id, x.RfqLineId, x.QuotationId,
                x.SupplierId, x.Reason, x.Quantity, x.UnitPrice, x.CurrencyCode,
                x.BaseCurrencyCode, x.TaxRatePercent, x.ExchangeRate, x.ExchangeRateId,
                x.ExchangeRateFrom, x.ExchangeRateTo, x.ComparisonDate,
                x.BaseNet, x.BaseTax, x.BaseGross, null, null)).ToListAsync(token);
        var awardIds = awards.Select(x => x.Id).ToArray();
        // A converted award stays converted even if its order is later soft-deleted, so only the
        // soft-delete filter is lifted; the company filter still applies.
        var orders = await (from link in db.Set<PurchaseOrderAwardSource>().AsNoTracking()
                            join line in db.Set<PurchaseOrderSourceLine>().AsNoTracking()
                                on link.PurchaseOrderLineId equals line.Id
                            join order in db.Set<PurchaseOrderSource>()
                                .IgnoreQueryFilters([ErpQueryFilters.SoftDelete]).AsNoTracking()
                                on line.PurchaseOrderId equals order.Id
                            where awardIds.Contains(link.AwardId)
                            select new { link.AwardId, order.Id, order.DocumentNo })
            .ToDictionaryAsync(x => x.AwardId, token);
        awards = [.. awards.Select(x => orders.TryGetValue(x.Id, out var order)
            ? x with { PurchaseOrderId = order.Id, PurchaseOrderNo = order.DocumentNo } : x)];
        return new RfqAwardContext(rfq.Id, rfq.DocumentNo, rfq.Status, rfq.Version, awards);
    }

    private async Task<RfqDetail> GetScopedAsync(long id, string permission, CancellationToken token)
    {
        access.RequireCompanyId();
        var rfq = await ApplyScope(db.Set<Rfq>().AsNoTracking(), await ScopeAsync(permission, token))
            .Include(x => x.Lines).Include(x => x.Invitations)
            .AsSplitQuery().SingleOrDefaultAsync(x => x.Id == id, token)
            ?? throw new NotFoundException("PUR.RFQ.NOT_FOUND", "Request for quotation", id);
        access.EnsureVisible(rfq.CompanyId, id);
        return new RfqDetail(rfq.Id, rfq.DocumentNo, rfq.BusinessDate, rfq.ReplyDeadline,
            rfq.OwnerId, rfq.Status, rfq.Remark, rfq.SentAt, rfq.CreatedAt,
            rfq.Version, rfq.BranchId, rfq.DepartmentId,
            [.. rfq.Lines.OrderBy(x => x.LineNo).Select(x => new RfqLineDetail(x.Id,
                x.LineNo, x.ItemId, x.RequisitionLineId, x.RequiredDate, x.Quantity, x.Remark))],
            [.. rfq.Invitations.OrderBy(x => x.SupplierId).Select(x => new RfqInvitationDetail(
                x.Id, x.SupplierId, x.SupplierCodeSnapshot, x.SupplierNameSnapshot, x.SentAt))]);
    }
}
