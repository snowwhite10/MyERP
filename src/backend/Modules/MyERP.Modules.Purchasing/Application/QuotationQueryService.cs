using Microsoft.EntityFrameworkCore;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Purchasing.Application;

public sealed record QuotationQuery : PagedRequest
{
    public long? SupplierId { get; init; }
    public DateOnly? ValidOn { get; init; }
    public SupplierQuotationStatus? Status { get; init; }
}

/// <summary>
/// 報價列表行。RfqDocumentNo 與 SupplierCode／SupplierName（詢價邀請時保存的供應商代碼·名稱快照）是 GET 專用顯示欄位，
/// 讓沒有報價權限的讀者也看到可讀的詢價單號與供應商；快照為空時為 null，前端顯示 #ID。
/// </summary>
public sealed record QuotationSummary(long Id, long RfqId, long SupplierId,
    SupplierQuotationStatus Status, int CurrentRevisionNo, DateOnly QuoteDate,
    DateOnly ValidUntil, int Version, bool IsExpired,
    string? RfqDocumentNo = null, string? SupplierCode = null, string? SupplierName = null);
/// <summary>
/// 報價行；RfqLineNo、ItemId、ItemCode／ItemName 是 GET 專用顯示欄位（物料經 MD Contracts 批次解析，已刪物料為 null）；
/// TaxRateCode 是稅率 ID 對應的 MD 稅別代碼，MD 找不到時為 null。
/// </summary>
public sealed record QuotationLineDetail(long Id, long RfqLineId, decimal UnitPrice,
    string CurrencyCode, long TaxRateId, int? RfqLineNo = null, long? ItemId = null,
    string? ItemCode = null, string? ItemName = null, string? TaxRateCode = null);
/// <summary>報價供應商篩選選項：本詢價邀請的供應商及邀請時保存的代碼·名稱快照（未寄出時為 null）。</summary>
public sealed record QuotationSupplierOption(long SupplierId, string? Code, string? Name);
public sealed record QuotationRevisionDetail(long Id, int RevisionNo, DateOnly QuoteDate,
    DateOnly ValidUntil, string? Remark, IReadOnlyList<QuotationLineDetail> Lines);
public sealed record QuotationDetail(long Id, long RfqId, long SupplierId,
    SupplierQuotationStatus Status, int CurrentRevisionNo, int Version,
    IReadOnlyList<QuotationRevisionDetail> Revisions, bool IsExpired)
{
    public string? RfqDocumentNo { get; init; }
    public string? SupplierCode { get; init; }
    public string? SupplierName { get; init; }
}

/// <summary>報價只從可見詢價讀取；撤回及舊修訂保留在唯讀歷史。</summary>
public sealed class QuotationQueryService(MyErpDbContext db, RequisitionCompanyAccess access,
    ICurrentAuthorization authorization, IClock clock, PurchaseReferenceNames names,
    ITaxRateCodeLookup? taxCodes = null)
{
    /// <summary>可見詢價的單號與邀請供應商快照；各一次查詢，只在已通過資料範圍檢查後呼叫。</summary>
    private async Task<(string? DocumentNo, Dictionary<long, (string? Code, string? Name)> Suppliers)> RfqLabelsAsync(
        long rfqId, CancellationToken token)
    {
        var documentNo = await db.Set<Rfq>().AsNoTracking().Where(x => x.Id == rfqId)
            .Select(x => x.DocumentNo).SingleOrDefaultAsync(token);
        var invitations = await db.Set<RfqInvitation>().AsNoTracking().Where(x => x.RfqId == rfqId)
            .Select(x => new { x.SupplierId, x.SupplierCodeSnapshot, x.SupplierNameSnapshot }).ToListAsync(token);
        return (documentNo, invitations.GroupBy(x => x.SupplierId)
            .ToDictionary(x => x.Key, x => (x.First().SupplierCodeSnapshot, x.First().SupplierNameSnapshot)));
    }

    private async Task<DataScopeFilter> ViewScopeAsync(CancellationToken token) =>
        (await authorization.GetAsync(token))?.FilterFor(PurchasingPermissions.QuotationView)
        ?? throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Quotation view permission is required.");

    private static IQueryable<Rfq> ApplyScope(IQueryable<Rfq> query, DataScopeFilter scope) =>
        scope.EffectiveScope switch
        {
            DataScope.Company => query,
            DataScope.Branch => query.Where(x => x.BranchId == scope.BranchId),
            DataScope.Department => query.Where(x => x.DepartmentId == scope.DepartmentId),
            _ => query.Where(x => x.OwnerId == scope.UserId)
        };

    private async Task RequireVisibleRfqAsync(long rfqId, CancellationToken token)
    {
        access.RequireCompanyId();
        var scope = await ViewScopeAsync(token);
        if (!await ApplyScope(db.Set<Rfq>().AsNoTracking(), scope).AnyAsync(x => x.Id == rfqId, token))
            throw new NotFoundException("PUR.RFQ.NOT_FOUND", "Request for quotation", rfqId);
    }

    public async Task<PagedResult<QuotationSummary>> ListAsync(long rfqId,
        QuotationQuery request, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.EnsureValid();
        if (request.SupplierId is <= 0)
            throw new RequestValidationException("supplierId", "Supplier must be positive.");
        if (request.Status is { } status && !Enum.IsDefined(status))
            throw new RequestValidationException("status", "Unknown quotation status.");
        var sorts = SortSpec.Parse(request.Sort, ["supplierId", "quoteDate"], "supplierId");
        if (sorts.Count != 1)
            throw new RequestValidationException("sort", "Choose one sort field.");
        await RequireVisibleRfqAsync(rfqId, token);
        var query = db.Set<SupplierQuotation>().AsNoTracking().Where(x => x.RfqId == rfqId);
        if (request.SupplierId is { } supplierId)
            query = query.Where(x => x.SupplierId == supplierId);
        if (request.Status is { } state)
            query = query.Where(x => x.Status == state);
        if (request.ValidOn is { } validOn)
            query = query.Where(x => x.Revisions.Any(r => r.RevisionNo == x.CurrentRevisionNo &&
                r.QuoteDate <= validOn && r.ValidUntil >= validOn));
        query = (sorts[0].Field, sorts[0].Descending) switch
        {
            ("supplierId", false) => query.OrderBy(x => x.SupplierId).ThenBy(x => x.Id),
            ("supplierId", true) => query.OrderByDescending(x => x.SupplierId).ThenByDescending(x => x.Id),
            ("quoteDate", false) => query.OrderBy(x => x.Revisions.Where(r =>
                r.RevisionNo == x.CurrentRevisionNo).Select(r => r.QuoteDate).FirstOrDefault()).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.Revisions.Where(r =>
                r.RevisionNo == x.CurrentRevisionNo).Select(r => r.QuoteDate).FirstOrDefault()).ThenByDescending(x => x.Id)
        };
        var count = await query.LongCountAsync(token);
        var today = DateOnly.FromDateTime(clock.LocalNow);
        var items = await query.Skip(request.Skip).Take(request.PageSize)
            .Select(x => new QuotationSummary(x.Id, x.RfqId, x.SupplierId, x.Status,
                x.CurrentRevisionNo, x.Revisions.Where(r => r.RevisionNo == x.CurrentRevisionNo)
                    .Select(r => r.QuoteDate).Single(),
                x.Revisions.Where(r => r.RevisionNo == x.CurrentRevisionNo)
                    .Select(r => r.ValidUntil).Single(), x.Version,
                x.Revisions.Any(r => r.RevisionNo == x.CurrentRevisionNo && r.ValidUntil < today), null, null, null))
            .ToListAsync(token);
        var (documentNo, suppliers) = await RfqLabelsAsync(rfqId, token);
        return PagedResult.Create(items.Select(x =>
        {
            var (code, name) = suppliers.GetValueOrDefault(x.SupplierId);
            return x with { RfqDocumentNo = documentNo, SupplierCode = code, SupplierName = name };
        }).ToList(), request, count);
    }

    /// <summary>
    /// 介面 3.14 供應商篩選：只返回可見詢價的邀請供應商（不列 MD 供應商主檔），報價檢視權限即可使用；
    /// 有代碼者按代碼排序，無快照者排最後，再按供應商 ID 保持穩定。
    /// </summary>
    public async Task<IReadOnlyList<QuotationSupplierOption>> SupplierOptionsAsync(long rfqId,
        CancellationToken token = default)
    {
        await RequireVisibleRfqAsync(rfqId, token);
        var (_, suppliers) = await RfqLabelsAsync(rfqId, token);
        return [.. suppliers.Select(x => new QuotationSupplierOption(x.Key, x.Value.Code, x.Value.Name))
            .OrderBy(x => x.Code is null ? 1 : 0).ThenBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.SupplierId)];
    }

    public async Task<QuotationDetail> GetAsync(long rfqId, long quotationId,
        CancellationToken token = default)
    {
        await RequireVisibleRfqAsync(rfqId, token);
        var quotation = await db.Set<SupplierQuotation>().AsNoTracking()
            .Where(x => x.RfqId == rfqId && x.Id == quotationId)
            .Include(x => x.Revisions).ThenInclude(x => x.Lines)
            .AsSplitQuery().SingleOrDefaultAsync(token)
            ?? throw new NotFoundException("PUR.QUOTATION.NOT_FOUND", "Supplier quotation", quotationId);
        var (documentNo, suppliers) = await RfqLabelsAsync(rfqId, token);
        var rfqLines = await db.Set<RfqLine>().AsNoTracking().Where(x => x.RfqId == rfqId)
            .Select(x => new { x.Id, x.LineNo, x.ItemId }).ToDictionaryAsync(x => x.Id, token);
        // 物料代碼·名稱一次批次查詢（ADR-233）；已刪物料保持 null。
        var saved = await names.LoadAsync([], rfqLines.Values.Select(x => x.ItemId), [], token);
        // 稅別代碼同樣一次批次查詢；MD 找不到時保持 null（前端顯示 #ID）。
        var rateIds = quotation.Revisions.SelectMany(x => x.Lines).Select(x => x.TaxRateId).Distinct().ToArray();
        var rateCodes = taxCodes is null || rateIds.Length == 0
            ? new Dictionary<long, TaxRateCodeReference>()
            : await taxCodes.CodesAsync(rateIds, token);
        var (supplierCode, supplierName) = suppliers.GetValueOrDefault(quotation.SupplierId);
        return new QuotationDetail(quotation.Id, quotation.RfqId, quotation.SupplierId,
            quotation.Status, quotation.CurrentRevisionNo, quotation.Version,
            [.. quotation.Revisions.OrderBy(x => x.RevisionNo).Select(r => new QuotationRevisionDetail(
                r.Id, r.RevisionNo, r.QuoteDate, r.ValidUntil, r.Remark,
                [.. r.Lines.OrderBy(x => rfqLines.GetValueOrDefault(x.RfqLineId)?.LineNo ?? int.MaxValue)
                    .ThenBy(x => x.RfqLineId).Select(line =>
                {
                    var rfqLine = rfqLines.GetValueOrDefault(line.RfqLineId);
                    var (itemCode, itemName) = rfqLine is null ? (null, null) : saved.Item(rfqLine.ItemId);
                    return new QuotationLineDetail(line.Id, line.RfqLineId, line.UnitPrice, line.CurrencyCode,
                        line.TaxRateId, rfqLine?.LineNo, rfqLine?.ItemId, itemCode, itemName,
                        rateCodes.GetValueOrDefault(line.TaxRateId)?.Code);
                })]))],
            quotation.Revisions.Single(r => r.RevisionNo == quotation.CurrentRevisionNo).ValidUntil
                < DateOnly.FromDateTime(clock.LocalNow))
        { RfqDocumentNo = documentNo, SupplierCode = supplierCode, SupplierName = supplierName };
    }
}
