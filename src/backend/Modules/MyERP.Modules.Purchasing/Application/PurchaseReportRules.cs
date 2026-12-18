using MyERP.Modules.Purchasing.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Paging;
using MyERP.Shared.Security;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>
/// WU-BI-002a1／002a2（ADR-240／241）：PUR 擁有者報表共用的篩選驗證與 PUR.REPORT.VIEW 授權。
/// 日期含首尾、必填、最多 366 天；ID 須為正；頁碼 ≥ 1、頁大小 1–200；排序固定，sort 一律 400。
/// </summary>
internal static class PurchaseReportRules
{
    public static (DateOnly From, DateOnly Through) Validate(DateOnly? from, DateOnly? through, long? supplierId,
        long? materialId, int page, int pageSize, string? sort)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (from is null) errors["from"] = ["Start date is required."];
        if (through is null) errors["through"] = ["End date is required."];
        else if (from is { } start && through is { } end)
        {
            if (end < start) errors["through"] = ["End date must not precede start date."];
            else if (end.DayNumber - start.DayNumber + 1 > PurchaseOrderTrackingQuery.MaxDays)
                errors["through"] = [$"The date range can cover at most {PurchaseOrderTrackingQuery.MaxDays} days."];
        }
        if (supplierId is <= 0) errors["supplierId"] = ["Supplier must be positive."];
        if (materialId is <= 0) errors["materialId"] = ["Material must be positive."];
        if (page < 1) errors["page"] = ["page must be 1 or greater."];
        if (pageSize is < 1 or > PagedRequest.MaxPageSize)
            errors["pageSize"] = [$"pageSize must be between 1 and {PagedRequest.MaxPageSize}."];
        if (!string.IsNullOrWhiteSpace(sort)) errors["sort"] = ["This report has a fixed sort order."];
        if (errors.Count > 0) throw new RequestValidationException(errors);
        return (from!.Value, through!.Value);
    }

    /// <summary>目前公司的 PUR.REPORT.VIEW 資料範圍；未授權或公司不符時 403。</summary>
    public static async Task<DataScopeFilter> RequireScopeAsync(ICurrentAuthorization authorization, long companyId,
        CancellationToken token)
    {
        var grants = await authorization.GetAsync(token);
        return (grants?.CompanyId == companyId ? grants.FilterFor(PurchasingPermissions.ReportView) : null)
            ?? throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Purchase report permission is required.");
    }
}
