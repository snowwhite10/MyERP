using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MyERP.Modules.Finance.Domain;

/// <summary>Offline immutable-set envelope; no persistence, authorization or SQL cutoff is established here.</summary>
public sealed class FiCashBookManifestRecord
{
    public long CompanyId { get; init; }
    public long FundAccountId { get; init; }
    public string BaseCurrency { get; init; } = "";
    public DateOnly From { get; init; }
    public DateOnly Through { get; init; }
    public bool OpeningVerified { get; init; }
    public DateTime CapturedAt { get; init; }
    public DateTime ExpiresAt { get; init; }
    public int LineCount { get; init; }
    public string RowsSha256 { get; set; } = "";
    public string RowsJson { get; set; } = "";
}

public static class FiCashBookManifestCodec
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static FiCashBookManifestRecord Create(long companyId, long fundAccountId,
        string baseCurrency, DateOnly from, DateOnly through, bool openingVerified,
        IReadOnlyList<FiCashBookMovement> verifiedMovements, DateTime capturedAt)
    {
        if (verifiedMovements is null || capturedAt == default || capturedAt.Kind != DateTimeKind.Utc
            || capturedAt > DateTime.MaxValue.AddMinutes(-10)
            || verifiedMovements.Any(x => x is null || x.BusinessDate > through))
            throw new InvalidOperationException("Invalid cash book capture metadata.");
        var result = FiCashBookRules.Calculate(companyId, fundAccountId, baseCurrency,
            from, through, openingVerified, verifiedMovements);
        if (result.Status != FiCashBookStatus.Ready)
            throw new InvalidOperationException($"Cash book evidence is {result.Status}.");
        var json = JsonSerializer.Serialize(verifiedMovements, JsonOptions);
        return new FiCashBookManifestRecord
        {
            CompanyId = companyId, FundAccountId = fundAccountId, BaseCurrency = baseCurrency,
            From = from, Through = through, OpeningVerified = openingVerified,
            CapturedAt = capturedAt, ExpiresAt = capturedAt.AddMinutes(10),
            LineCount = result.TotalCount, RowsJson = json, RowsSha256 = Hash(json)
        };
    }

    public static FiCashBookResult ReadPage(FiCashBookManifestRecord record, long companyId,
        long fundAccountId, string baseCurrency, DateOnly from, DateOnly through,
        int page, int pageSize, DateTime now)
    {
        if (record is null || companyId != record.CompanyId || fundAccountId != record.FundAccountId
            || baseCurrency != record.BaseCurrency || from != record.From || through != record.Through
            || page < 1 || pageSize is < 1 or > 200 || now.Kind != DateTimeKind.Utc)
            return FiCashBookRules.Failure(FiCashBookStatus.InvalidRequest);
        if (now >= record.ExpiresAt) return FiCashBookRules.Failure(FiCashBookStatus.Expired);
        if (record.RowsJson is null || record.RowsSha256 is null || record.RowsSha256.Length != 64
            || record.LineCount < 0 || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(Hash(record.RowsJson)), Encoding.ASCII.GetBytes(record.RowsSha256)))
            return FiCashBookRules.Failure(FiCashBookStatus.Incomplete);
        try
        {
            var rows = JsonSerializer.Deserialize<FiCashBookMovement[]>(record.RowsJson, JsonOptions);
            if (rows is null || rows.Any(x => x is null || x.BusinessDate > through))
                return FiCashBookRules.Failure(FiCashBookStatus.Incomplete);
            var all = FiCashBookRules.Calculate(companyId, fundAccountId, baseCurrency,
                from, through, record.OpeningVerified, rows);
            if (all.Status != FiCashBookStatus.Ready || all.TotalCount != record.LineCount)
                return FiCashBookRules.Failure(FiCashBookStatus.Incomplete);
            var offset = ((long)page - 1) * pageSize;
            var lines = offset >= all.TotalCount ? [] : all.Lines.Skip((int)offset).Take(pageSize).ToArray();
            return all with { Lines = lines };
        }
        catch (JsonException) { return FiCashBookRules.Failure(FiCashBookStatus.Incomplete); }
    }

    public static string Hash(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
