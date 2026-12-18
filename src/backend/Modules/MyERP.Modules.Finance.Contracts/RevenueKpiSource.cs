namespace MyERP.Modules.Finance.Contracts;

/// <summary>FI-owned, immutable committed revenue capture. An absent amount is never a zero.</summary>
public sealed record FinanceRevenueSnapshot(long ManifestId, DateOnly From, DateOnly Through,
    string BaseCurrency, DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt,
    decimal Amount, int SourceCount);

/// <summary>BI may request FI revenue only through this owner contract.</summary>
public interface IFinanceRevenueSource
{
    Task<FinanceRevenueSnapshot> CaptureAsync(DateOnly from, DateOnly through,
        CancellationToken cancellationToken = default);

    Task<FinanceRevenueSnapshot> ReadAsync(long manifestId, DateOnly from, DateOnly through,
        CancellationToken cancellationToken = default);
}
