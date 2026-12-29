namespace MyERP.Modules.Sales.Contracts;

/// <summary>
/// An SD-owned saved count of distinct orders whose first approval business date falls in an inclusive interval
/// (REQ_F4116.5.3). <c>SourceCount</c> is the number of saved order rows in the fixed source set.
/// </summary>
public sealed record SalesApprovedOrderSnapshot(long ManifestId, DateOnly From, DateOnly Through,
    DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt, int ApprovedCount, int SourceCount);

/// <summary>SD owner of the durable, reauthorised approved-order KPI source set.</summary>
public interface ISalesApprovedOrderSource
{
    /// <summary>Captures a new committed source set for the interval and saves it for ten minutes.</summary>
    Task<SalesApprovedOrderSnapshot> CaptureAsync(DateOnly from, DateOnly through,
        CancellationToken cancellationToken = default);

    /// <summary>Rereads a saved set for the same actor, company, grant and interval; changed input or expiry is 409.</summary>
    Task<SalesApprovedOrderSnapshot> ReadAsync(long manifestId, DateOnly from, DateOnly through,
        CancellationToken cancellationToken = default);
}
