namespace MyERP.Modules.Sales.Contracts;

/// <summary>SD owner tracking filter. Dates are inclusive and limited to 366 days.</summary>
public sealed record SalesOrderTrackingQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? Through { get; init; }
    public long? CustomerId { get; init; }
    public long? ItemId { get; init; }
    public bool OpenOnly { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? Sort { get; init; }
}

public sealed record SalesOrderTrackingRow(long OrderId, string DocumentNo, DateOnly BusinessDate, string Status,
    long CustomerId, string CustomerCode, string CustomerName, string Currency, long LineId, int LineNo,
    long ItemId, string ItemCode, string ItemName, decimal OrderedQuantity, decimal PostedDelivered,
    decimal PostedReturned, decimal PendingDelivery, decimal PostedInvoiced, decimal OpenQuantity,
    decimal OriginalGross);

public sealed record SalesOrderTrackingTotals(int LineCount, int OpenLineCount, int CancelledLineCount);

public sealed record SalesOrderTrackingReport(DateOnly From, DateOnly Through, DateTime GeneratedAt, long TotalCount,
    int Page, int PageSize, SalesOrderTrackingTotals Totals, IReadOnlyList<SalesOrderTrackingRow> Items);

/// <summary>BI consumes this SD-owned read; it never opens SD tables.</summary>
public interface ISalesReportSource
{
    Task<SalesOrderTrackingReport> ReadOrderTrackingAsync(SalesOrderTrackingQuery query, CancellationToken token);
}
