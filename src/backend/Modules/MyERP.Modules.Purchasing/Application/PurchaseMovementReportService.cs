using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Purchasing.Contracts;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Paging;
using MyERP.Shared.Reporting;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>
/// WU-BI-002a2（REQ_F4117.1.2～4、BR-BI-012／013／018／019、ADR-241）：PUR 擁有者採購明細與按物料／按供應商匯總。
/// 來源集合 = 目前公司未刪的 Approved 訂單行（訂單業務日）、已過帳收貨行（收貨業務日）、已過帳退貨行（退貨業務日），
/// 每個保存來源行一次；資料範圍套各單據自身的擁有人／分行／部門。匯總只對同一集合分組，全集合計與明細相同。
/// 計數、頁、分組與合計在同一 SQL 快照交易讀取；不寫入任何列。
/// </summary>
public sealed class PurchaseMovementReportService(MyErpDbContext db, RequisitionCompanyAccess access,
    ICurrentAuthorization authorization, PurchaseReferenceNames names, IClock clock,
    PurchaseMovementManifestStore manifests, IOperationalReportCursorKey cursorKey)
{
    private const string Approved = "Approved";
    private const string Posted = "Posted";
    private const int OrderKind = 1;
    private const int ReceiptKind = 2;
    private const int ReturnKind = 3;

    public async Task<PurchaseDetailReport> ReadDetailAsync(PurchaseMovementQuery query, CancellationToken token)
    {
        var result = await FrozenAsync(query, OperationalReportKind.PurchaseDetail, token);
        var slice = result.Manifest.DetailPage(result.Page, query.PageSize);
        return new PurchaseDetailReport(result.From, result.Through, clock.LocalNow, slice.TotalCount,
            result.Page, query.PageSize, slice.Totals, slice.Items, result.NextToken, result.SourceSetToken);
    }

    public async Task<PurchaseSummaryReport<PurchaseProductSummaryRow>> ReadByProductAsync(PurchaseMovementQuery query,
        CancellationToken token)
    {
        var result = await FrozenAsync(query, OperationalReportKind.PurchaseByProduct, token);
        var slice = result.Manifest.ProductPage(result.Page, query.PageSize);
        return new(result.From, result.Through, clock.LocalNow, slice.TotalCount, result.Page,
            query.PageSize, slice.Totals, slice.Items, result.NextToken, result.SourceSetToken);
    }

    public async Task<PurchaseSummaryReport<PurchaseSupplierSummaryRow>> ReadBySupplierAsync(PurchaseMovementQuery query,
        CancellationToken token)
    {
        var result = await FrozenAsync(query, OperationalReportKind.PurchaseBySupplier, token);
        var slice = result.Manifest.SupplierPage(result.Page, query.PageSize);
        return new(result.From, result.Through, clock.LocalNow, slice.TotalCount, result.Page,
            query.PageSize, slice.Totals, slice.Items, result.NextToken, result.SourceSetToken);
    }

    private async Task<(DateOnly From, DateOnly Through, PurchaseMovementManifest Manifest, int Page,
        string? NextToken, string? SourceSetToken)>
        FrozenAsync(PurchaseMovementQuery query, OperationalReportKind kind, CancellationToken token)
    {
        var (from, through, sources) = await PrepareAsync(query, token);
        var actor = await authorization.GetAsync(token)
            ?? throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Purchase report permission is required.");
        var binding = new OperationalReportBinding(access.RequireCompanyId(), PurchaseReportActorDigest.Compute(actor),
            kind, from, through, query.SupplierId, query.MaterialId, false, query.PageSize);
        var sourceBinding = binding with { Kind = OperationalReportKind.PurchaseDetail };
        if (query.ContinuationToken is not null && query.SourceSetToken is not null)
            throw new RequestValidationException("sourceSetToken", "Use a continuation or a source set, not both.");
        if (query.ContinuationToken is not null)
        {
            var checkedToken = OperationalReportCursor.Validate(query.ContinuationToken, binding, cursorKey.Key,
                clock.Now, DateTimeOffset.MaxValue);
            if (checkedToken.Status != OperationalCursorStatus.Ok || checkedToken.Position is not { } position
                || position.CutoffSequence != position.ManifestId
                || query.Page != 1 && query.Page != position.PageNumber)
                throw new RequestValidationException("continuationToken", "The report continuation is invalid or its filters changed.");
            var stored = await LoadManifestAsync(sourceBinding, position.ManifestId, token)
                ?? throw new ConflictException("PUR.REPORT.MANIFEST_EXPIRED", "The saved report has expired. Start a new report.");
            return (from, through, stored, position.PageNumber,
                NextToken(binding, position.ManifestId, position.PageNumber, ViewCount(stored, kind, query.PageSize)),
                SourceToken(sourceBinding, position.ManifestId));
        }
        if (query.SourceSetToken is not null)
        {
            var checkedToken = OperationalReportCursor.Validate(query.SourceSetToken, sourceBinding, cursorKey.Key,
                clock.Now, DateTimeOffset.MaxValue);
            if (query.Page != 1 || checkedToken.Status != OperationalCursorStatus.Ok
                || checkedToken.Position is not { } position || position.CutoffSequence != position.ManifestId
                || position.PageNumber != 2)
                throw new RequestValidationException("sourceSetToken", "The saved source set or its filters are invalid.");
            var stored = await LoadManifestAsync(sourceBinding, position.ManifestId, token)
                ?? throw new ConflictException("PUR.REPORT.MANIFEST_EXPIRED", "The saved report has expired. Start a new report.");
            return (from, through, stored, 1,
                NextToken(binding, position.ManifestId, 1, ViewCount(stored, kind, query.PageSize)),
                query.SourceSetToken);
        }

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token);
        var source = await sources.Orders.Concat(sources.Receipts).Concat(sources.Returns)
            .OrderBy(x => x.BusinessDate).ThenBy(x => x.Kind).ThenBy(x => x.DocumentId).ThenBy(x => x.LineNo)
            .ToListAsync(token);
        var saved = await names.LoadAsync(source.Select(x => x.SupplierId), source.Select(x => x.MaterialId), [], token);
        var rows = source.Select(x =>
        {
            var (supplierCode, supplierName) = saved.Supplier(x.SupplierId);
            var (materialCode, materialName) = saved.Item(x.MaterialId);
            return new PurchaseDetailRow(SourceType(x.Kind), x.DocumentId, x.DocumentNo, x.BusinessDate!.Value, x.Status,
                x.LineId, x.LineNo, x.OrderId, x.OrderLineId, x.ReceiptLineId, x.SupplierId, supplierCode, supplierName,
                x.Currency, x.MaterialId, materialCode, materialName, x.Quantity, x.UnitPrice, x.Net, x.Tax, x.Gross);
        }).ToArray();
        var manifest = PurchaseMovementManifest.Create(rows);
        long manifestId = 0;
        var count = ViewCount(manifest, kind, query.PageSize);
        if (query.Page == 1)
            manifestId = await manifests.SaveAsync(sourceBinding, manifest, actor.UserId, clock.Now,
                clock.Now.AddMinutes(10), token);
        await tx.CommitAsync(token);
        return (from, through, manifest, query.Page,
            manifestId == 0 ? null : NextToken(binding, manifestId, 1, count),
            manifestId == 0 ? null : SourceToken(sourceBinding, manifestId));
    }

    private static int ViewCount(PurchaseMovementManifest manifest, OperationalReportKind kind, int pageSize) =>
        kind switch
        {
            OperationalReportKind.PurchaseByProduct => manifest.ProductPage(1, pageSize).TotalCount,
            OperationalReportKind.PurchaseBySupplier => manifest.SupplierPage(1, pageSize).TotalCount,
            _ => manifest.Count
        };

    private string? NextToken(OperationalReportBinding binding, long manifestId, int page, int count)
    {
        if ((long)page * binding.PageSize >= count) return null;
        var issued = OperationalReportCursor.Issue(binding,
            new OperationalReportPosition(manifestId, manifestId, page + 1), cursorKey.Key);
        return issued.Token ?? throw new InvalidOperationException("Could not sign the purchase report continuation.");
    }

    private string SourceToken(OperationalReportBinding sourceBinding, long manifestId) =>
        OperationalReportCursor.Issue(sourceBinding,
            new OperationalReportPosition(manifestId, manifestId, 2), cursorKey.Key).Token
        ?? throw new InvalidOperationException("Could not sign the purchase source set.");

    private async Task<PurchaseMovementManifest?> LoadManifestAsync(OperationalReportBinding binding, long id,
        CancellationToken token)
    {
        try { return await manifests.LoadAsync(binding, id, clock.Now, token); }
        catch (InvalidDataException ex)
        {
            throw new ConflictException("PUR.REPORT.MANIFEST_CORRUPT", ex.Message);
        }
    }

    private async Task<(DateOnly From, DateOnly Through, PurchaseMovementTotals Totals, long Groups, SummaryGroup[] Page)>
        SummaryAsync(PurchaseMovementQuery query, bool bySupplier, CancellationToken token)
    {
        var (from, through, sources) = await PrepareAsync(query, token);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token);
        var totals = await TotalsAsync(sources, token);
        var ordered = await Group(sources.Orders, bySupplier).ToListAsync(token);
        var received = await Group(sources.Receipts, bySupplier).ToListAsync(token);
        var returned = await Group(sources.Returns, bySupplier).ToListAsync(token);
        await tx.CommitAsync(token);

        var groups = new SortedDictionary<(long Key, string Currency), SummaryGroup>(Comparer<(long, string)>.Create(
            (a, b) => a.Item1 != b.Item1 ? a.Item1.CompareTo(b.Item1) : string.CompareOrdinal(a.Item2, b.Item2)));
        SummaryGroup At(GroupSum g) => groups.TryGetValue((g.Key, g.Currency), out var x) ? x
            : groups[(g.Key, g.Currency)] = new SummaryGroup(g.Key, g.Currency);
        foreach (var g in ordered)
        {
            var x = At(g);
            (x.OrderLines, x.Ordered, x.Net, x.Tax, x.Gross) = (g.Count, g.Quantity, g.Net, g.Tax, g.Gross);
        }
        foreach (var g in received) (At(g).ReceiptLines, At(g).Received) = (g.Count, g.Quantity);
        foreach (var g in returned) (At(g).ReturnLines, At(g).Returned) = (g.Count, g.Quantity);
        var page = groups.Values.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArray();
        return (from, through, totals, groups.Count, page);
    }

    private static IQueryable<GroupSum> Group(IQueryable<Movement> source, bool bySupplier) =>
        source.GroupBy(x => new { Key = bySupplier ? x.SupplierId : x.MaterialId, x.Currency })
            .Select(g => new GroupSum
            {
                Key = g.Key.Key, Currency = g.Key.Currency, Count = g.Count(), Quantity = g.Sum(x => x.Quantity),
                Net = g.Sum(x => x.Net ?? 0m), Tax = g.Sum(x => x.Tax ?? 0m), Gross = g.Sum(x => x.Gross ?? 0m)
            });

    private static async Task<PurchaseMovementTotals> TotalsAsync(Sources sources, CancellationToken token)
    {
        var orders = await sources.Orders.CountAsync(token);
        var receipts = await sources.Receipts.CountAsync(token);
        var returns = await sources.Returns.CountAsync(token);
        var currencies = await sources.Orders.GroupBy(x => x.Currency)
            .Select(g => new PurchaseCurrencyTotal(g.Key, g.Sum(x => x.Net ?? 0m), g.Sum(x => x.Tax ?? 0m),
                g.Sum(x => x.Gross ?? 0m)))
            .ToListAsync(token);
        return new PurchaseMovementTotals(orders, receipts, returns,
            currencies.OrderBy(x => x.Currency, StringComparer.Ordinal).ToArray());
    }

    private static long Total(PurchaseMovementTotals totals) =>
        (long)totals.OrderLineCount + totals.ReceiptLineCount + totals.ReturnLineCount;

    private static string SourceType(int kind) => kind switch
    {
        OrderKind => PurchaseMovementSourceTypes.Order,
        ReceiptKind => PurchaseMovementSourceTypes.Receipt,
        _ => PurchaseMovementSourceTypes.Return
    };

    private async Task<(DateOnly From, DateOnly Through, Sources Sources)> PrepareAsync(PurchaseMovementQuery query,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(query);
        var companyId = access.RequireCompanyId();
        var (from, through) = PurchaseReportRules.Validate(query.From, query.Through, query.SupplierId, query.MaterialId,
            query.Page, query.PageSize, query.Sort);
        var scope = await PurchaseReportRules.RequireScopeAsync(authorization, companyId, token);
        DateOnly? start = from, end = through;
        var orderLines = db.Set<PurchaseOrderSourceLine>().AsNoTracking();
        var receiptLines = db.Set<PurchaseReceiptSourceLine>().AsNoTracking();

        var orders =
            from o in Scoped(db.Set<PurchaseOrderSource>().AsNoTracking(), scope)
            join l in orderLines on new { o.CompanyId, PurchaseOrderId = o.Id } equals new { l.CompanyId, l.PurchaseOrderId }
            where o.CompanyId == companyId && o.Status == Approved && o.BusinessDate >= start && o.BusinessDate <= end
            select new Movement
            {
                Kind = OrderKind, DocumentId = o.Id, DocumentNo = o.DocumentNo, BusinessDate = o.BusinessDate,
                Status = o.Status, LineId = l.Id, LineNo = l.LineNo, OrderId = o.Id, OrderLineId = l.Id,
                ReceiptLineId = null, SupplierId = o.SupplierId, Currency = o.Currency, MaterialId = l.MaterialId,
                Quantity = l.Quantity, UnitPrice = l.UnitPrice, Net = l.OriginalNet, Tax = l.OriginalTax,
                Gross = l.OriginalGross
            };
        var receipts =
            from r in Scoped(db.Set<PurchaseReceiptSource>().AsNoTracking(), scope)
            join rl in receiptLines on new { r.CompanyId, PurchaseReceiptId = r.Id }
                equals new { rl.CompanyId, rl.PurchaseReceiptId }
            join l in orderLines on new { rl.CompanyId, Id = rl.PurchaseOrderLineId } equals new { l.CompanyId, l.Id }
            where r.CompanyId == companyId && r.Status == Posted && r.BusinessDate >= start && r.BusinessDate <= end
            select new Movement
            {
                Kind = ReceiptKind, DocumentId = r.Id, DocumentNo = r.DocumentNo, BusinessDate = r.BusinessDate,
                Status = r.Status, LineId = rl.Id, LineNo = rl.LineNo, OrderId = r.PurchaseOrderId,
                OrderLineId = rl.PurchaseOrderLineId, ReceiptLineId = rl.Id, SupplierId = r.SupplierId,
                Currency = r.Currency, MaterialId = rl.MaterialId, Quantity = rl.PostedReceived,
                UnitPrice = l.UnitPrice, Net = null, Tax = null, Gross = null
            };
        var returns =
            from t in Scoped(db.Set<PurchaseReturn>().AsNoTracking(), scope)
            join tl in db.Set<PurchaseReturnLine>().AsNoTracking() on new { t.CompanyId, PurchaseReturnId = t.Id }
                equals new { tl.CompanyId, tl.PurchaseReturnId }
            join rl in receiptLines on new { tl.CompanyId, Id = tl.ReceiptLineId } equals new { rl.CompanyId, rl.Id }
            join l in orderLines on new { rl.CompanyId, Id = rl.PurchaseOrderLineId } equals new { l.CompanyId, l.Id }
            join o in db.Set<PurchaseOrderSource>().AsNoTracking() on new { t.CompanyId, Id = t.PurchaseOrderId }
                equals new { o.CompanyId, o.Id }
            where t.CompanyId == companyId && t.Status == Posted && t.BusinessDate >= start && t.BusinessDate <= end
            select new Movement
            {
                Kind = ReturnKind, DocumentId = t.Id, DocumentNo = t.DocumentNo, BusinessDate = t.BusinessDate,
                Status = t.Status, LineId = tl.Id, LineNo = tl.LineNo, OrderId = t.PurchaseOrderId,
                OrderLineId = rl.PurchaseOrderLineId, ReceiptLineId = tl.ReceiptLineId, SupplierId = o.SupplierId,
                Currency = o.Currency, MaterialId = tl.MaterialId, Quantity = tl.Quantity, UnitPrice = l.UnitPrice,
                Net = null, Tax = null, Gross = null
            };
        if (query.SupplierId is { } supplierId)
        {
            orders = orders.Where(x => x.SupplierId == supplierId);
            receipts = receipts.Where(x => x.SupplierId == supplierId);
            returns = returns.Where(x => x.SupplierId == supplierId);
        }
        if (query.MaterialId is { } materialId)
        {
            orders = orders.Where(x => x.MaterialId == materialId);
            receipts = receipts.Where(x => x.MaterialId == materialId);
            returns = returns.Where(x => x.MaterialId == materialId);
        }
        return (from, through, new Sources(orders, receipts, returns));
    }

    private static IQueryable<PurchaseOrderSource> Scoped(IQueryable<PurchaseOrderSource> q, DataScopeFilter scope) =>
        scope.EffectiveScope switch
        {
            DataScope.Company => q,
            DataScope.Branch => q.Where(x => x.BranchId == scope.BranchId),
            DataScope.Department => q.Where(x => x.DepartmentId == scope.DepartmentId),
            _ => q.Where(x => x.OwnerId == scope.UserId)
        };

    private static IQueryable<PurchaseReceiptSource> Scoped(IQueryable<PurchaseReceiptSource> q, DataScopeFilter scope) =>
        scope.EffectiveScope switch
        {
            DataScope.Company => q,
            DataScope.Branch => q.Where(x => x.BranchId == scope.BranchId),
            DataScope.Department => q.Where(x => x.DepartmentId == scope.DepartmentId),
            _ => q.Where(x => x.OwnerId == scope.UserId)
        };

    private static IQueryable<PurchaseReturn> Scoped(IQueryable<PurchaseReturn> q, DataScopeFilter scope) =>
        scope.EffectiveScope switch
        {
            DataScope.Company => q,
            DataScope.Branch => q.Where(x => x.BranchId == scope.BranchId),
            DataScope.Department => q.Where(x => x.DepartmentId == scope.DepartmentId),
            _ => q.Where(x => x.OwnerId == scope.UserId)
        };

    private sealed record Sources(IQueryable<Movement> Orders, IQueryable<Movement> Receipts,
        IQueryable<Movement> Returns);

    /// <summary>三種來源的同形投影（UNION ALL 需要相同欄位順序與型別）。</summary>
    private sealed class Movement
    {
        public int Kind { get; init; }
        public long DocumentId { get; init; }
        public string? DocumentNo { get; init; }
        public DateOnly? BusinessDate { get; init; }
        public string Status { get; init; } = "";
        public long LineId { get; init; }
        public int LineNo { get; init; }
        public long OrderId { get; init; }
        public long OrderLineId { get; init; }
        public long? ReceiptLineId { get; init; }
        public long SupplierId { get; init; }
        public string Currency { get; init; } = "";
        public long MaterialId { get; init; }
        public decimal Quantity { get; init; }
        public decimal UnitPrice { get; init; }
        public decimal? Net { get; init; }
        public decimal? Tax { get; init; }
        public decimal? Gross { get; init; }
    }

    private sealed class GroupSum
    {
        public long Key { get; init; }
        public string Currency { get; init; } = "";
        public int Count { get; init; }
        public decimal Quantity { get; init; }
        public decimal Net { get; init; }
        public decimal Tax { get; init; }
        public decimal Gross { get; init; }
    }

    private sealed class SummaryGroup(long key, string currency)
    {
        public long Key { get; } = key;
        public string Currency { get; } = currency;
        public int OrderLines { get; set; }
        public int ReceiptLines { get; set; }
        public int ReturnLines { get; set; }
        public decimal Ordered { get; set; }
        public decimal Received { get; set; }
        public decimal Returned { get; set; }
        public decimal Net { get; set; }
        public decimal Tax { get; set; }
        public decimal Gross { get; set; }
    }
}
