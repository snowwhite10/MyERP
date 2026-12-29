using MyERP.Shared.Auditing;

namespace MyERP.Shared.Tests.Auditing;

/// <summary>SYS-AUDIT-015：報表快照表（*_manifest、*_report_*_row）不屬於用戶資料變更，不寫稽核日誌。</summary>
public sealed class AuditExclusionsTests
{
    [Theory]
    [InlineData("ar_open_manifest")]
    [InlineData("ar_report_manifest")]
    [InlineData("inv_report_manifest")]
    [InlineData("inv_low_stock_manifest")]
    [InlineData("sal_report_movement_row")]
    [InlineData("AR_OPEN_MANIFEST")]
    public void ReportSnapshotTablesAreExcluded(string table) =>
        AuditExclusions.IsReportSnapshotTable(table).Should().BeTrue();

    [Theory]
    [InlineData("md_customer")]
    [InlineData("sal_order_line")]
    [InlineData("inv_reference")]
    [InlineData("sys_approval_flow_step")]
    [InlineData("pur_report_row_template_x")]
    [InlineData("manifest_header")]
    [InlineData("")]
    [InlineData(null)]
    public void BusinessTablesAreAudited(string? table) =>
        AuditExclusions.IsReportSnapshotTable(table).Should().BeFalse();
}
