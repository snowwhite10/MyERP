using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MyERP.Modules.Inventory.Contracts;
using MyERP.Modules.Inventory.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Reporting;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Inventory.Application;

/// <summary>
/// WU-BI-002b2（REQ_F4117.4.1～3、ADR-263）：INV 擁有者以同一保存 Posted 流水集合（含期初）提供明細、結存、匯總三視圖。
/// 每次呼叫先重驗目前公司的 <c>INV.REPORT.VIEW</c> 且資料範圍必須是公司（異動帳沒有分行／部門／擁有人，窄範圍一律拒絕）；
/// 續頁 token 以 HMAC 綁定公司、actor 權限摘要＋儲位、視圖、日期、倉庫、物料與頁大小，並重讀未過期且 SHA 相符的保存集合。
/// </summary>
public sealed class InventoryFlowReportService(ICurrentCompany company, ICurrentAuthorization authorization,
    IClock clock, InventoryMovementManifestSource manifests, IOperationalReportCursorKey cursorKey)
    : IInventoryFlowReportSource
{
    private const string In = "In";
    private const string Out = "Out";

    public async Task<InventoryFlowReport<InventoryFlowDetailRow>> ReadDetailAsync(InventoryFlowReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var frozen = await FrozenAsync(query, OperationalReportKind.InventoryFlowDetail, cancellationToken);
        return Page(frozen, query, frozen.View.Detail);
    }

    public async Task<InventoryFlowReport<InventoryBalanceRow>> ReadBalanceAsync(InventoryFlowReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var frozen = await FrozenAsync(query, OperationalReportKind.InventoryBalance, cancellationToken);
        return Page(frozen, query, frozen.View.Balances);
    }

    public async Task<InventoryFlowReport<InventoryFlowSummaryRow>> ReadSummaryAsync(InventoryFlowReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var frozen = await FrozenAsync(query, OperationalReportKind.InventoryFlowSummary, cancellationToken);
        return Page(frozen, query, frozen.View.Summary);
    }

    private InventoryFlowReport<T> Page<T>(Frozen frozen, InventoryFlowReportQuery query, T[] rows)
    {
        var skip = ((long)frozen.Page - 1) * query.PageSize;
        var items = skip >= rows.Length ? [] : rows.Skip((int)skip).Take(query.PageSize).ToArray();
        string? next = null;
        if ((long)frozen.Page * query.PageSize < rows.Length)
            next = Sign(frozen.Binding, frozen.ManifestId, frozen.Page + 1);
        return new InventoryFlowReport<T>(frozen.From, frozen.Through, clock.Now, frozen.ExpiresAt, rows.Length,
            frozen.Page, query.PageSize, frozen.View.Totals, items, next,
            Sign(frozen.Binding with { Kind = OperationalReportKind.InventoryFlowDetail }, frozen.ManifestId, 2));
    }

    private async Task<Frozen> FrozenAsync(InventoryFlowReportQuery query, OperationalReportKind kind,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(query);
        var actor = await RequireActorAsync(token);
        var (from, through) = Validate(query);
        var actorDigest = ActorDigest(actor);
        var binding = new OperationalReportBinding(actor.CompanyId, BindingDigest(actorDigest, query.LocationId),
            kind, from, through, query.WarehouseId, query.ItemId, false, query.PageSize);
        var sourceBinding = binding with { Kind = OperationalReportKind.InventoryFlowDetail };
        var manifestQuery = new InventoryMovementManifestQuery(from, through, query.ItemId, query.WarehouseId,
            query.LocationId, query.PageSize);

        long manifestId;
        int page;
        if (query.ContinuationToken is not null)
        {
            var position = Check(query.ContinuationToken, binding, "continuationToken");
            if (query.Page != 1 && query.Page != position.PageNumber)
                throw new RequestValidationException("continuationToken", "The continuation is for another page.");
            (manifestId, page) = (position.ManifestId, position.PageNumber);
        }
        else if (query.SourceSetToken is not null)
        {
            var position = Check(query.SourceSetToken, sourceBinding, "sourceSetToken");
            if (query.Page != 1 || position.PageNumber != 2)
                throw new RequestValidationException("sourceSetToken", "A source set opens the first page only.");
            (manifestId, page) = (position.ManifestId, 1);
        }
        else
        {
            var captured = await manifests.CaptureAsync(manifestQuery, actorDigest, actor.UserId, clock.Now, token);
            return new Frozen(from, through, binding, captured.Id, query.Page, captured.ExpiresAt,
                Build(captured.Rows, from));
        }

        InventoryMovementManifest? loaded;
        try { loaded = await manifests.LoadAsync(manifestId, manifestQuery, actorDigest, actor.UserId, clock.Now, token); }
        catch (InvalidDataException) { throw Incomplete(); }
        if (loaded is null)
            throw new ConflictException("INV.REPORT.MANIFEST_EXPIRED", "The saved report has expired. Start a new report.");
        return new Frozen(from, through, binding, loaded.Id, page, loaded.ExpiresAt, Build(loaded.Rows, from));
    }

    private OperationalReportPosition Check(string token, OperationalReportBinding binding, string field)
    {
        var result = OperationalReportCursor.Validate(token, binding, cursorKey.Key, clock.Now, DateTimeOffset.MaxValue);
        if (result.Status == OperationalCursorStatus.Misconfigured)
            throw new InvalidOperationException("The report continuation key is not configured.");
        if (result.Status != OperationalCursorStatus.Ok || result.Position is not { } position
            || position.CutoffSequence != position.ManifestId)
            throw new RequestValidationException(field, "The report token is invalid or its filters changed.");
        return position;
    }

    private string Sign(OperationalReportBinding binding, long manifestId, int page) =>
        OperationalReportCursor.Issue(binding, new OperationalReportPosition(manifestId, manifestId, page),
            cursorKey.Key).Token ?? throw new InvalidOperationException("Could not sign the inventory report token.");

    /// <summary>三視圖只從同一保存集合推導：明細與匯總只取期內列；結存另加期初列。</summary>
    private static View Build(IReadOnlyList<InventoryMovementManifestRow> rows, DateOnly from)
    {
        try
        {
            var period = rows.Where(x => x.BusinessDate >= from).ToArray();
            var detail = period.Select(x => new InventoryFlowDetailRow(x.Id, x.SourceType, x.SourceId, x.SourceLineNo,
                Direction(x.Direction), x.ItemId, x.WarehouseId, x.LocationId, x.Quantity, x.BusinessDate,
                x.PostedAt)).ToArray();
            var balances = rows.GroupBy(x => (x.ItemId, x.WarehouseId, x.LocationId))
                .OrderBy(g => g.Key.ItemId).ThenBy(g => g.Key.WarehouseId).ThenBy(g => g.Key.LocationId)
                .Select(g =>
                {
                    var opening = g.Where(x => x.BusinessDate < from).Sum(Signed);
                    var inbound = g.Where(x => x.BusinessDate >= from && x.Direction == StockMovementDirection.In)
                        .Sum(x => x.Quantity);
                    var outbound = g.Where(x => x.BusinessDate >= from && x.Direction == StockMovementDirection.Out)
                        .Sum(x => x.Quantity);
                    var closing = opening + inbound - outbound;
                    return new InventoryBalanceRow(g.Key.ItemId, g.Key.WarehouseId, g.Key.LocationId, opening,
                        inbound, outbound, closing, closing < 0m);
                }).ToArray();
            var summary = period.GroupBy(x => (x.ItemId, x.WarehouseId, x.LocationId, x.Direction))
                .OrderBy(g => g.Key.ItemId).ThenBy(g => g.Key.WarehouseId).ThenBy(g => g.Key.LocationId)
                .ThenBy(g => g.Key.Direction == StockMovementDirection.In ? 0 : 1)
                .Select(g => new InventoryFlowSummaryRow(g.Key.ItemId, g.Key.WarehouseId, g.Key.LocationId,
                    Direction(g.Key.Direction), g.Count(), g.Sum(x => x.Quantity))).ToArray();
            var totals = new InventoryFlowTotals(rows.Count, rows.Count - period.Length, period.Length,
                period.Count(x => x.Direction == StockMovementDirection.In),
                period.Count(x => x.Direction == StockMovementDirection.Out), balances.Length,
                balances.Count(x => x.NegativeClosing));
            return new View(detail, balances, summary, totals);
        }
        catch (OverflowException) { throw Incomplete(); }
    }

    private static decimal Signed(InventoryMovementManifestRow row) =>
        row.Direction == StockMovementDirection.In ? row.Quantity : -row.Quantity;

    private static string Direction(StockMovementDirection direction) => direction switch
    {
        StockMovementDirection.In => In,
        StockMovementDirection.Out => Out,
        _ => throw Incomplete()
    };

    private async Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token)
    {
        var actor = await authorization.GetAsync(token);
        if (company.CompanyId is not > 0 || actor?.CompanyId != company.CompanyId || actor.UserId <= 0
            || actor.FilterFor(InventoryPermissions.ReportView) is not { } scope)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "INV report view permission is required.");
        // Posted movements carry no branch, department or owner; narrower scopes fail closed (ADR-263).
        if (scope.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Company data scope is required for inventory reports.");
        return actor;
    }

    private static (DateOnly From, DateOnly Through) Validate(InventoryFlowReportQuery query)
    {
        if (query.From is not { } from || from == default)
            throw new RequestValidationException("from", "Start date is required.");
        if (query.Through is not { } through || through < from)
            throw new RequestValidationException("through", "End date must be on or after start date.");
        if (through.DayNumber - from.DayNumber >= 366)
            throw new RequestValidationException("through", "The date range must be 366 days or fewer.");
        if (query.Page < 1) throw new RequestValidationException("page", "Page must be 1 or greater.");
        if (query.PageSize is < 1 or > 200)
            throw new RequestValidationException("pageSize", "pageSize must be between 1 and 200.");
        if (query.ItemId is <= 0) throw new RequestValidationException("itemId", "Item id must be positive.");
        if (query.WarehouseId is <= 0)
            throw new RequestValidationException("warehouseId", "Warehouse id must be positive.");
        if (query.LocationId is <= 0)
            throw new RequestValidationException("locationId", "Location id must be positive.");
        if (!string.IsNullOrWhiteSpace(query.Sort)) throw new RequestValidationException("sort", "Sorting is fixed.");
        if (query.ContinuationToken is not null && query.SourceSetToken is not null)
            throw new RequestValidationException("sourceSetToken", "Use a continuation or a source set, not both.");
        return (from, through);
    }

    private static string ActorDigest(UserCompanyAuthorization actor)
    {
        var scope = actor.FilterFor(InventoryPermissions.ReportView)!;
        var canonical = string.Join('|', "v1", Number(actor.UserId), Number(actor.CompanyId),
            actor.IsFullAccess ? "1" : "0", scope.EffectiveScope.ToString(), Number(scope.BranchId),
            Number(scope.DepartmentId), string.Join(',', actor.RoleIds.OrderBy(x => x)),
            string.Join(',', actor.Permissions.OrderBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => x.Key + ":" + x.Value)));
        return Digest("MyERP.INV.FlowReportActor.v1\n" + canonical);
    }

    /// <summary>共用游標只有夥伴與物料欄位；倉庫放入 PartnerId，儲位與 actor 摘要一併雜湊進綁定摘要。</summary>
    private static string BindingDigest(string actorDigest, long? locationId) =>
        Digest("MyERP.INV.FlowReportBinding.v1\n" + actorDigest + "|" + Number(locationId));

    private static string Number(long? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
    private static string Digest(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static BusinessRuleException Incomplete() =>
        new("INV.REPORT.SOURCE_INCOMPLETE", "The saved inventory report source is incomplete or changed.");

    private sealed record View(InventoryFlowDetailRow[] Detail, InventoryBalanceRow[] Balances,
        InventoryFlowSummaryRow[] Summary, InventoryFlowTotals Totals);

    private sealed record Frozen(DateOnly From, DateOnly Through, OperationalReportBinding Binding, long ManifestId,
        int Page, DateTimeOffset ExpiresAt, View View);
}
