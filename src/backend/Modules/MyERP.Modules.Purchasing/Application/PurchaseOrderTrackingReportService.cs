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
/// WU-BI-002a1（REQ_F4117.1.1、BR-BI-012／013／018／019、ADR-240）：PUR 擁有者採購訂單追蹤讀取。
/// 只讀目前公司未刪的已承諾訂單（Approved／Cancelled），套 PUR.REPORT.VIEW 資料範圍（擁有人／分行／部門）；
/// 完整行、合計與退貨量在同一 SQL 快照交易讀取；已過帳退貨不重開未結量（PUR 收貨可收量 = 訂購 − 已收 − 待審）。
/// 有續頁時只寫 owner manifest，不修改採購業務列；續頁從該固定集合讀取。
/// </summary>
public sealed class PurchaseOrderTrackingReportService(MyErpDbContext db, RequisitionCompanyAccess access,
    ICurrentAuthorization authorization, PurchaseReferenceNames names, IClock clock,
    PurchaseTrackingManifestStore manifests, IOperationalReportCursorKey cursorKey)
{
    private const string Approved = "Approved";
    private const string Cancelled = "Cancelled";

    public async Task<PurchaseOrderTrackingReport> ReadOrderTrackingAsync(PurchaseOrderTrackingQuery query,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(query);
        var companyId = access.RequireCompanyId();
        var (from, through) = PurchaseReportRules.Validate(query.From, query.Through, query.SupplierId, query.MaterialId,
            query.Page, query.PageSize, query.Sort);
        var scope = await PurchaseReportRules.RequireScopeAsync(authorization, companyId, token);
        var actor = await authorization.GetAsync(token)
            ?? throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Purchase report permission is required.");
        var binding = new OperationalReportBinding(companyId, PurchaseReportActorDigest.Compute(actor),
            OperationalReportKind.PurchaseOrderTracking, from, through, query.SupplierId, query.MaterialId,
            query.OpenOnly, query.PageSize);
        if (query.ContinuationToken is not null && query.SourceSetToken is not null)
            throw new RequestValidationException("sourceSetToken", "Use either a saved source set or a continuation.");
        if (query.SourceSetToken is not null && query.Page != 1)
            throw new RequestValidationException("page", "A saved source set starts at page 1.");
        if (query.ContinuationToken is not null || query.SourceSetToken is not null)
        {
            var savedToken = query.SourceSetToken ?? query.ContinuationToken!;
            var checkedToken = OperationalReportCursor.Validate(savedToken, binding, cursorKey.Key,
                clock.Now, DateTimeOffset.MaxValue);
            if (checkedToken.Status != OperationalCursorStatus.Ok || checkedToken.Position is not { } position
                || position.CutoffSequence != position.ManifestId ||
                query.SourceSetToken is not null && position.PageNumber != 2 ||
                query.Page != 1 && query.Page != position.PageNumber)
                throw new RequestValidationException(query.SourceSetToken is null ? "continuationToken" : "sourceSetToken",
                    "The report token is invalid or its filters changed.");
            var savedManifest = await manifests.LoadAsync(binding, position.ManifestId, clock.Now, token)
                ?? throw new ConflictException("PUR.REPORT.MANIFEST_EXPIRED", "The saved report has expired. Start a new report.");
            var pageNumber = query.SourceSetToken is null ? position.PageNumber : 1;
            return Report(savedManifest, pageNumber, from, through,
                NextToken(binding, position.ManifestId, pageNumber, savedManifest.Count), query.PageSize,
                SourceToken(binding, position.ManifestId));
        }

        var orders = ApplyScope(db.Set<PurchaseOrderSource>().AsNoTracking(), scope)
            .Where(o => o.CompanyId == companyId && (o.Status == Approved || o.Status == Cancelled)
                && o.BusinessDate >= from && o.BusinessDate <= through);
        if (query.SupplierId is { } supplierId) orders = orders.Where(o => o.SupplierId == supplierId);
        var lines = from o in orders
            join l in db.Set<PurchaseOrderSourceLine>().AsNoTracking()
                on new { o.CompanyId, PurchaseOrderId = o.Id } equals new { l.CompanyId, l.PurchaseOrderId }
            select new { Order = o, Line = l };
        if (query.MaterialId is { } materialId) lines = lines.Where(x => x.Line.MaterialId == materialId);
        if (query.OpenOnly)
            lines = lines.Where(x => x.Order.Status == Approved && x.Line.Quantity > x.Line.PostedReceived);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token);
        var source = await lines
            .OrderBy(x => x.Order.BusinessDate).ThenBy(x => x.Order.Id).ThenBy(x => x.Line.LineNo)
            .Select(x => new
            {
                x.Order.Id, x.Order.DocumentNo, x.Order.BusinessDate, x.Order.Status, x.Order.SupplierId,
                x.Order.Currency, LineId = x.Line.Id, x.Line.LineNo, x.Line.MaterialId, x.Line.Quantity,
                x.Line.PostedReceived, x.Line.PendingReceiptReserved, x.Line.OriginalGross,
                // posted_returned is only ever set by a Posted return on a Posted receipt line (ck_pur_receipt_line_quantities).
                Returned = db.Set<PurchaseReceiptSourceLine>()
                    .Where(r => r.CompanyId == companyId && r.PurchaseOrderLineId == x.Line.Id)
                    .Sum(r => (decimal?)r.PostedReturned) ?? 0m
            })
            .ToListAsync(token);
        var saved = await names.LoadAsync(source.Select(x => x.SupplierId), source.Select(x => x.MaterialId), [], token);
        var rows = source.Select(x =>
        {
            var (supplierCode, supplierName) = saved.Supplier(x.SupplierId);
            var (materialCode, materialName) = saved.Item(x.MaterialId);
            return new PurchaseOrderTrackingRow(x.Id, x.DocumentNo, x.BusinessDate!.Value, x.Status, x.SupplierId,
                supplierCode, supplierName, x.Currency, x.LineId, x.LineNo, x.MaterialId, materialCode, materialName,
                x.Quantity, x.PostedReceived, x.Returned, x.PendingReceiptReserved,
                x.Status == Approved ? x.Quantity - x.PostedReceived : 0m, x.OriginalGross);
        }).ToArray();
        var manifest = PurchaseTrackingManifest.Create(rows);
        long manifestId = 0;
        if (query.Page == 1)
            manifestId = await manifests.SaveAsync(binding, manifest, actor.UserId, clock.Now,
                clock.Now.AddMinutes(10), token);
        await tx.CommitAsync(token);
        return Report(manifest, query.Page, from, through,
            manifestId == 0 ? null : NextToken(binding, manifestId, 1, manifest.Count), query.PageSize,
            manifestId == 0 ? null : SourceToken(binding, manifestId));
    }

    private PurchaseOrderTrackingReport Report(PurchaseTrackingManifest manifest, int page, DateOnly from,
        DateOnly through, string? nextToken, int pageSize, string? sourceSetToken)
    {
        var slice = manifest.Page(page, pageSize);
        return new PurchaseOrderTrackingReport(from, through, clock.LocalNow, slice.TotalCount, page,
            pageSize, slice.Totals, slice.Items, nextToken, sourceSetToken);
    }

    private string SourceToken(OperationalReportBinding binding, long manifestId) =>
        OperationalReportCursor.Issue(binding,
            new OperationalReportPosition(manifestId, manifestId, 2), cursorKey.Key).Token
        ?? throw new InvalidOperationException("Could not sign the purchase report source set.");

    private string? NextToken(OperationalReportBinding binding, long manifestId, int page, int count)
    {
        if ((long)page * binding.PageSize >= count) return null;
        // The complete source rows are materialized under one SQL Snapshot; this marker identifies that saved set.
        var issued = OperationalReportCursor.Issue(binding,
            new OperationalReportPosition(manifestId, manifestId, page + 1), cursorKey.Key);
        return issued.Token ?? throw new InvalidOperationException("Could not sign the purchase report continuation.");
    }

    private static IQueryable<PurchaseOrderSource> ApplyScope(IQueryable<PurchaseOrderSource> query,
        DataScopeFilter scope) => scope.EffectiveScope switch
        {
            DataScope.Company => query,
            DataScope.Branch => query.Where(x => x.BranchId == scope.BranchId),
            DataScope.Department => query.Where(x => x.DepartmentId == scope.DepartmentId),
            _ => query.Where(x => x.OwnerId == scope.UserId)
        };
}
