using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Modules.System.Contracts;
using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;

namespace MyERP.Modules.Purchasing.Application;

public sealed record RequisitionQuery : PagedRequest
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public RequisitionStatus? Status { get; init; }
    public long? RequesterId { get; init; }
}

public sealed record RequisitionSummary(long Id, string DocumentNo, DateOnly BusinessDate,
    long RequesterId, RequisitionStatus Status, int LineCount, int Version,
    long? BranchId, long? DepartmentId, string? RequesterName = null);
/// <summary>請購人篩選選項：可見請購上出現過的請購人；SYS 已無該用戶時 Name 為 null（前端顯示 #ID）。</summary>
public sealed record RequisitionRequesterOption(long Id, string? Name);
/// <summary>請購明細行；ItemCode／ItemName 是 GET 專用顯示欄位（經 MD Contracts 批次解析，已刪物料為 null）。</summary>
public sealed record RequisitionLineDetail(long Id, int LineNo, long ItemId, DateOnly RequiredDate,
    decimal Quantity, decimal OrderedQuantity, string? Remark, string? ItemCode = null, string? ItemName = null);
public sealed record RequisitionDetail(long Id, string DocumentNo, DateOnly BusinessDate,
    long RequesterId, RequisitionStatus Status, string? Remark, DateTime CreatedAt, int Version,
    IReadOnlyList<RequisitionLineDetail> Lines, long? BranchId, long? DepartmentId)
{
    public IReadOnlyList<ApprovalDocumentHistory> ApprovalHistory { get; init; } = [];
    /// <summary>GET 專用顯示名稱：經 SYS Contracts 解析請購人帳號（含已停用用戶）；找不到時為 null。</summary>
    public string? RequesterName { get; init; }
}

/// <summary>
/// 只讀取 PUR 請購的已保存資料；公司與軟刪隔離由 EF 篩選及公司守衛雙重保護。
/// 請購人名稱只經 SYS Contracts（<see cref="IUserNameLookup"/>）每頁一次批次解析，不讀 SYS 用戶表。
/// </summary>
public sealed class RequisitionQueryService(MyErpDbContext db, RequisitionCompanyAccess access,
    ICurrentAuthorization authorization, IUserNameLookup? users = null, PurchaseReferenceNames? references = null)
{
    private async Task<IReadOnlyDictionary<long, string>> NamesAsync(IEnumerable<long> ids, CancellationToken token) =>
        users is null ? new Dictionary<long, string>() : await users.UsernamesAsync(ids.Distinct().ToArray(), token);

    private async Task<DataScopeFilter> ViewScopeAsync(CancellationToken token) =>
        (await authorization.GetAsync(token))?.FilterFor(PurchasingPermissions.RequisitionView)
        ?? throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Requisition view permission is required.");

    private async Task<DataScopeFilter> EditScopeAsync(CancellationToken token) =>
        (await authorization.GetAsync(token))?.FilterFor(PurchasingPermissions.RequisitionEdit)
        ?? throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Requisition edit permission is required.");

    private static IQueryable<Requisition> ApplyScope(IQueryable<Requisition> query, DataScopeFilter scope) =>
        scope.EffectiveScope switch
        {
            DataScope.Company => query,
            DataScope.Branch => query.Where(x => x.BranchId == scope.BranchId),
            DataScope.Department => query.Where(x => x.DepartmentId == scope.DepartmentId),
            _ => query.Where(x => x.RequesterId == scope.UserId)
        };

    public async Task<PagedResult<RequisitionSummary>> ListAsync(RequisitionQuery request, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        access.RequireCompanyId();
        request.EnsureValid();
        if (request.From > request.To)
            throw new RequestValidationException("to", "End date must not precede start date.");
        if (request.RequesterId is <= 0)
            throw new RequestValidationException("requesterId", "Requester must be positive.");
        if (request.Status is { } status && !Enum.IsDefined(status))
            throw new RequestValidationException("status", "Unknown status.");
        var sorts = SortSpec.Parse(request.Sort, ["documentNo", "businessDate"], "-businessDate");
        if (sorts.Count != 1)
            throw new RequestValidationException("sort", "Choose one sort field.");
        var query = ApplyScope(db.Set<Requisition>().AsNoTracking(), await ViewScopeAsync(token));
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(x => x.DocumentNo.Contains(keyword));
        }
        if (request.From is { } from) query = query.Where(x => x.BusinessDate >= from);
        if (request.To is { } to) query = query.Where(x => x.BusinessDate <= to);
        if (request.Status is { } state) query = query.Where(x => x.Status == state);
        if (request.RequesterId is { } requesterId) query = query.Where(x => x.RequesterId == requesterId);
        query = (sorts[0].Field, sorts[0].Descending) switch
        {
            ("documentNo", false) => query.OrderBy(x => x.DocumentNo).ThenBy(x => x.Id),
            ("documentNo", true) => query.OrderByDescending(x => x.DocumentNo).ThenByDescending(x => x.Id),
            (_, false) => query.OrderBy(x => x.BusinessDate).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.Id)
        };
        var count = await query.LongCountAsync(token);
        var items = await query.Skip(request.Skip).Take(request.PageSize)
            .Select(x => new RequisitionSummary(x.Id, x.DocumentNo, x.BusinessDate, x.RequesterId,
                x.Status, x.Lines.Count, x.Version, x.BranchId, x.DepartmentId)).ToListAsync(token);
        var names = await NamesAsync(items.Select(x => x.RequesterId), token);
        return PagedResult.Create(items.Select(x => x with { RequesterName = names.GetValueOrDefault(x.RequesterId) }).ToList(),
            request, count);
    }

    /// <summary>
    /// 請購人篩選選項（介面 3.8）：VIEW 範圍內未刪請購上出現過的請購人，按名稱再按 ID 排序；
    /// 只返回可見請購的請購人，不列出公司全部用戶。
    /// </summary>
    public async Task<IReadOnlyList<RequisitionRequesterOption>> RequesterOptionsAsync(CancellationToken token = default)
    {
        access.RequireCompanyId();
        var ids = await ApplyScope(db.Set<Requisition>().AsNoTracking(), await ViewScopeAsync(token))
            .Select(x => x.RequesterId).Distinct().ToListAsync(token);
        var names = await NamesAsync(ids, token);
        return [.. ids.Select(id => new RequisitionRequesterOption(id, names.GetValueOrDefault(id)))
            .OrderBy(x => x.Name is null ? 1 : 0).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id)];
    }

    public Task<RequisitionDetail> GetAsync(long id, CancellationToken token = default) =>
        GetScopedAsync(id, ViewScopeAsync, token);

    public Task<RequisitionDetail> GetForEditAsync(long id, CancellationToken token = default) =>
        GetScopedAsync(id, EditScopeAsync, token);

    private async Task<RequisitionDetail> GetScopedAsync(long id,
        Func<CancellationToken, Task<DataScopeFilter>> scopeFactory, CancellationToken token)
    {
        access.RequireCompanyId();
        var scope = await scopeFactory(token);
        var document = await ApplyScope(db.Set<Requisition>().AsNoTracking(), scope).Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.Id == id, token)
            ?? throw new NotFoundException("PUR.REQUISITION.NOT_FOUND", "Purchase requisition", id);
        access.EnsureVisible(document.CompanyId, id);
        var names = await NamesAsync([document.RequesterId], token);
        // 物料代碼·名稱一次批次查詢（ADR-233）；已刪物料保持 null。
        var saved = references is null || document.Lines.Count == 0 ? null
            : await references.LoadAsync([], document.Lines.Select(x => x.ItemId), [], token);
        return new RequisitionDetail(document.Id, document.DocumentNo, document.BusinessDate,
            document.RequesterId, document.Status, document.Remark, document.CreatedAt, document.Version,
            [.. document.Lines.OrderBy(x => x.LineNo).Select(x =>
            {
                var (itemCode, itemName) = saved is null ? (null, null) : saved.Item(x.ItemId);
                return new RequisitionLineDetail(x.Id, x.LineNo, x.ItemId, x.RequiredDate, x.Quantity,
                    x.OrderedQuantity, x.Remark, itemCode, itemName);
            })],
            document.BranchId, document.DepartmentId)
        { RequesterName = names.GetValueOrDefault(document.RequesterId) };
    }
}
