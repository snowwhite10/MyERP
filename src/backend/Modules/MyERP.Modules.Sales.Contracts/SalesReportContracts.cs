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
    public string? ContinuationToken { get; init; }
    public string? SourceSetToken { get; init; }
}

public sealed record SalesOrderTrackingRow(long OrderId, string DocumentNo, DateOnly BusinessDate, string Status,
    long CustomerId, string CustomerCode, string CustomerName, string Currency, long LineId, int LineNo,
    long ItemId, string ItemCode, string ItemName, decimal OrderedQuantity, decimal PostedDelivered,
    decimal PostedReturned, decimal PendingDelivery, decimal PostedInvoiced, decimal OpenQuantity,
    decimal OriginalGross);

public sealed record SalesOrderTrackingTotals(int LineCount, int OpenLineCount, int CancelledLineCount);

public sealed record SalesOrderTrackingReport(DateOnly From, DateOnly Through, DateTime GeneratedAt, long TotalCount,
    int Page, int PageSize, SalesOrderTrackingTotals Totals, IReadOnlyList<SalesOrderTrackingRow> Items,
    string? NextToken = null, string? SourceSetToken = null);

/// <summary>BI consumes this SD-owned read; it never opens SD tables.</summary>
public interface ISalesReportSource
{
    Task<SalesOrderTrackingReport> ReadOrderTrackingAsync(SalesOrderTrackingQuery query, CancellationToken token);
    Task<SalesDetailReport> ReadSalesDetailAsync(SalesMovementQuery query, CancellationToken token);
    Task<SalesSummaryReport<SalesProductSummaryRow>> ReadSummaryByProductAsync(SalesMovementQuery query, CancellationToken token);
    Task<SalesSummaryReport<SalesClientSummaryRow>> ReadSummaryByClientAsync(SalesMovementQuery query, CancellationToken token);
}

public sealed record SalesMovementQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? Through { get; init; }
    public long? CustomerId { get; init; }
    public long? ItemId { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? Sort { get; init; }
    public string? ContinuationToken { get; init; }
    public string? SourceSetToken { get; init; }
}

public sealed record SalesDetailRow(string SourceType, long DocumentId, string DocumentNo, DateOnly BusinessDate,
    long LineId, int LineNo, long OrderId, long OrderLineId, long? DeliveryLineId, long CustomerId,
    string CustomerCode, string CustomerName, string Currency, long ItemId, string ItemCode, string ItemName,
    decimal Quantity, decimal? OriginalNet, decimal? OriginalTax, decimal? OriginalGross);
public sealed record SalesCurrencyTotal(string Currency, decimal OrderedNet, decimal OrderedTax,
    decimal OrderedGross, decimal ReturnedNet, decimal ReturnedTax, decimal ReturnedGross,
    decimal InvoicedNet, decimal InvoicedTax, decimal InvoicedGross);
public sealed record SalesMovementTotals(int OrderLineCount, int DeliveryLineCount, int ReturnLineCount,
    int InvoiceLineCount, IReadOnlyList<SalesCurrencyTotal> Currencies);
public sealed record SalesDetailReport(DateOnly From, DateOnly Through, DateTime GeneratedAt, long TotalCount,
    int Page, int PageSize, SalesMovementTotals Totals, IReadOnlyList<SalesDetailRow> Items,
    string? NextToken = null, string? SourceSetToken = null);
public sealed record SalesProductSummaryRow(long ItemId, string ItemCode, string ItemName, string Currency,
    int OrderLineCount, int DeliveryLineCount, int ReturnLineCount, int InvoiceLineCount,
    decimal OrderedQuantity, decimal DeliveredQuantity, decimal ReturnedQuantity, decimal InvoicedQuantity,
    decimal OrderedNet, decimal OrderedTax, decimal OrderedGross,
    decimal ReturnedNet, decimal ReturnedTax, decimal ReturnedGross,
    decimal InvoicedNet, decimal InvoicedTax, decimal InvoicedGross);
public sealed record SalesClientSummaryRow(long CustomerId, string CustomerCode, string CustomerName, string Currency,
    int OrderLineCount, int DeliveryLineCount, int ReturnLineCount, int InvoiceLineCount,
    decimal OrderedNet, decimal OrderedTax, decimal OrderedGross,
    decimal ReturnedNet, decimal ReturnedTax, decimal ReturnedGross,
    decimal InvoicedNet, decimal InvoicedTax, decimal InvoicedGross);
public sealed record SalesSummaryReport<TRow>(DateOnly From, DateOnly Through, DateTime GeneratedAt, long TotalCount,
    int Page, int PageSize, SalesMovementTotals Totals, IReadOnlyList<TRow> Items,
    string? NextToken = null, string? SourceSetToken = null);
