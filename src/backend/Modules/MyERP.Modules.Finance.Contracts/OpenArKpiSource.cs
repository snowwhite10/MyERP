namespace MyERP.Modules.Finance.Contracts;

/// <summary>One FI-owned saved as-of open receivables value in company base currency.</summary>
public sealed record FinanceOpenArSnapshot(long ManifestId, DateOnly AsOf, string BaseCurrency,
    DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt, decimal Amount,
    int PrincipalCount, int AppliedCount);

/// <summary>BI asks FI to capture and reauthorise an immutable as-of receivables set.</summary>
public interface IFinanceOpenArSource
{
    Task<FinanceOpenArSnapshot> CaptureAsync(DateOnly asOf, CancellationToken cancellationToken = default);
    Task<FinanceOpenArSnapshot> ReadAsync(long manifestId, DateOnly asOf,
        CancellationToken cancellationToken = default);
}
