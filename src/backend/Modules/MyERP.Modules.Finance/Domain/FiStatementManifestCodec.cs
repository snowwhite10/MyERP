using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MyERP.Modules.Finance.Domain;

/// <summary>Serialises a fully verified FI movement set and checks its integrity on every read.</summary>
public static class FiStatementManifestCodec
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public static FiStatementManifestRecord Create(long companyId, long partnerId, string baseCurrency,
        DateOnly from, DateOnly through, IReadOnlyList<FiStatementMovement> verifiedMovements,
        long actorId, DateTimeOffset capturedAt, string actorScopeDigest,
        FiStatementPartnerKind partnerKind = FiStatementPartnerKind.Customer)
    {
        if (actorId <= 0 || capturedAt == default || !CanExpire(capturedAt)
            || !IsSha256Hex(actorScopeDigest)
            || !Enum.IsDefined(partnerKind)
            || verifiedMovements is null
            || verifiedMovements.Any(x => x is null || x.BusinessDate > through))
            throw new InvalidOperationException("Invalid statement capture metadata.");
        var result = FiStatementRules.Calculate(companyId, partnerId, baseCurrency,
            from, through, verifiedMovements);
        if (result.Status != FiStatementStatus.Ready)
            throw new InvalidOperationException($"Statement evidence is {result.Status}.");

        var json = JsonSerializer.Serialize(verifiedMovements, JsonOptions);
        return new FiStatementManifestRecord
        {
            CompanyId = companyId, PartnerKind = partnerKind, PartnerId = partnerId, BaseCurrency = baseCurrency,
            FromDate = from, ThroughDate = through, CreatedBy = actorId,
            CreatedAt = capturedAt.DateTime, ActorScopeDigest = actorScopeDigest,
            ExpiresAt = capturedAt.Add(Lifetime),
            RowsJson = json, RowsSha256 = Hash(json), LineCount = result.Lines.Count
        };
    }

    public static FiStatementResult Read(FiStatementManifestRecord record)
    {
        if (record.RowsJson is null || record.RowsSha256 is null
            || record.RowsSha256.Length != 64 || record.LineCount < 0)
            return Incomplete();
        var expected = Hash(record.RowsJson);
        if (!CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(record.RowsSha256)))
            return Incomplete();
        try
        {
            var rows = JsonSerializer.Deserialize<FiStatementMovement[]>(record.RowsJson, JsonOptions);
            if (rows is null || rows.Any(x => x is null || x.BusinessDate > record.ThroughDate)) return Incomplete();
            var result = FiStatementRules.Calculate(record.CompanyId, record.PartnerId,
                record.BaseCurrency, record.FromDate, record.ThroughDate, rows);
            return result.Status == FiStatementStatus.Ready && result.Lines.Count == record.LineCount
                ? result : Incomplete();
        }
        catch (JsonException) { return Incomplete(); }
    }

    /// <summary>True only when both scope digests are well formed and identical; a damaged saved digest never matches.</summary>
    public static bool MatchesScope(FiStatementManifestRecord record, string? actorScopeDigest) =>
        IsSha256Hex(record.ActorScopeDigest) && IsSha256Hex(actorScopeDigest)
        && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(record.ActorScopeDigest), Encoding.ASCII.GetBytes(actorScopeDigest!));

    public static string Hash(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static bool IsSha256Hex(string? value) =>
        value is { Length: 64 } && value.All(char.IsAsciiHexDigitLower);

    // Both the local and the UTC clock time of the expiry must stay within the supported range.
    private static bool CanExpire(DateTimeOffset capturedAt) =>
        capturedAt.DateTime <= DateTime.MaxValue - Lifetime
        && capturedAt.UtcDateTime <= DateTime.MaxValue - Lifetime;

    private static FiStatementResult Incomplete() =>
        new(FiStatementStatus.Incomplete, null, null, null, null, null, []);
}
