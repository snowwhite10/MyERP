using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyERP.Modules.Finance.Domain;

/// <summary>
/// Serialises an ADR-094 manifest and the report it describes into a <see cref="FiReportManifestRecord"/> and reads
/// them back with an integrity check (ADR-271). Any hash, JSON or shape mismatch reads as null — the caller treats it
/// as an internal inconsistency, never as a page.
/// </summary>
public static class FiReportManifestCodec
{
    private const string HashDomain = "MyERP.FI.ReportManifestPayload.v1\n";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed record Payload(IReadOnlyList<long> MemberIds, ArApDetailTotals? ArApTotals,
        OtherIncomeExpenseTotals? OtherTotals);

    public static FiReportManifestRecord CreateArAp(FiReportManifest manifest, ArApDetailReport report, long actorId)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(report);
        if (actorId <= 0 || manifest.Binding.Kind is not (FiReportKind.ArDetail or FiReportKind.ApDetail)
            || manifest.ArApTotals is null || manifest.OtherTotals is not null
            || manifest.MemberIds.Count != report.Rows.Count
            || !manifest.MemberIds.SequenceEqual(report.Rows.Select(r => r.PrincipalId))
            || manifest.Binding.ActorScopeDigest is not { Length: 64 } || manifest.Binding.Currency is null)
            throw new InvalidOperationException("The AR／AP report manifest does not describe this report.");

        return Record(manifest, JsonSerializer.Serialize(new Payload(manifest.MemberIds, manifest.ArApTotals, null),
            JsonOptions), JsonSerializer.Serialize(report, JsonOptions), actorId);
    }

    /// <summary>
    /// Other income／expense counterpart of <see cref="CreateArAp"/> (WU-BI-001a17, ADR-274): the manifest must be an
    /// <see cref="FiReportKind.OtherIncomeExpense"/> one with signed totals and no AR／AP totals, and its member IDs
    /// must equal the report rows' source IDs in order.
    /// </summary>
    public static FiReportManifestRecord CreateOther(FiReportManifest manifest, OtherIncomeExpenseReport report,
        long actorId)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(report);
        if (actorId <= 0 || manifest.Binding.Kind != FiReportKind.OtherIncomeExpense
            || manifest.OtherTotals is null || manifest.ArApTotals is not null
            || manifest.MemberIds.Count != report.Rows.Count
            || !manifest.MemberIds.SequenceEqual(report.Rows.Select(r => r.SourceId))
            || manifest.Binding.ActorScopeDigest is not { Length: 64 } || manifest.Binding.Currency is null)
            throw new InvalidOperationException("The other income／expense manifest does not describe this report.");

        return Record(manifest, JsonSerializer.Serialize(new Payload(manifest.MemberIds, null, manifest.OtherTotals),
            JsonOptions), JsonSerializer.Serialize(report, JsonOptions), actorId);
    }

    private static FiReportManifestRecord Record(FiReportManifest manifest, string manifestJson, string reportJson,
        long actorId)
    {
        var b = manifest.Binding;
        return new FiReportManifestRecord
        {
            CompanyId = b.CompanyId, CreatedAt = manifest.CreatedAt.DateTime, CreatedBy = actorId,
            ReportKind = b.Kind, ActorScopeDigest = b.ActorScopeDigest!, PartnerId = b.PartnerId, AsOfDate = b.AsOf,
            FromDate = b.From, ThroughDate = b.Through, KindFilter = b.KindFilter, Currency = b.Currency!,
            PageSize = b.PageSize, CutoffSequence = manifest.CutoffSequence, ContentDigest = manifest.ContentDigest,
            ExpiresAt = manifest.ExpiresAt, MemberCount = manifest.MemberIds.Count,
            ManifestJson = manifestJson, ReportJson = reportJson, PayloadSha256 = Hash(manifestJson, reportJson)
        };
    }

    /// <summary>The stored ADR-094 manifest, or null when the payload fails its integrity check.</summary>
    public static FiReportManifest? ReadManifest(FiReportManifestRecord record)
    {
        if (!Intact(record)) return null;
        try
        {
            var payload = JsonSerializer.Deserialize<Payload>(record.ManifestJson, JsonOptions);
            if (payload?.MemberIds is null || payload.MemberIds.Count != record.MemberCount) return null;
            var binding = new FiReportCursorBinding(record.CompanyId, record.ActorScopeDigest, record.ReportKind,
                record.PartnerId, record.AsOfDate, record.FromDate, record.ThroughDate, record.KindFilter,
                record.Currency, record.PageSize);
            var createdAt = new DateTimeOffset(DateTime.SpecifyKind(record.CreatedAt, DateTimeKind.Unspecified),
                record.ExpiresAt.Offset);
            return new FiReportManifest(binding, record.CutoffSequence, payload.MemberIds, record.ContentDigest,
                payload.ArApTotals, payload.OtherTotals, createdAt, record.ExpiresAt);
        }
        catch (JsonException) { return null; }
    }

    /// <summary>The saved AR／AP rows, or null when the record is not AR／AP or fails its integrity check.</summary>
    public static ArApDetailReport? ReadArAp(FiReportManifestRecord record)
    {
        if (record.ReportKind is not (FiReportKind.ArDetail or FiReportKind.ApDetail) || !Intact(record)) return null;
        try
        {
            var report = JsonSerializer.Deserialize<ArApDetailReport>(record.ReportJson, JsonOptions);
            return report?.Rows is null || report.Totals is null || report.Rows.Count != record.MemberCount
                ? null
                : report;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>
    /// The saved other income／expense rows, or null when the record is another kind, fails its integrity check, or
    /// its rows or totals are missing or disagree with the saved member count.
    /// </summary>
    public static OtherIncomeExpenseReport? ReadOther(FiReportManifestRecord record)
    {
        if (record.ReportKind != FiReportKind.OtherIncomeExpense || !Intact(record)) return null;
        try
        {
            var report = JsonSerializer.Deserialize<OtherIncomeExpenseReport>(record.ReportJson, JsonOptions);
            return report?.Rows is null || report.Totals is null || report.Rows.Count != record.MemberCount
                ? null
                : report;
        }
        catch (JsonException) { return null; }
    }

    private static bool Intact(FiReportManifestRecord record)
    {
        if (record.ManifestJson is null || record.ReportJson is null || record.PayloadSha256 is not { Length: 64 })
            return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Hash(record.ManifestJson, record.ReportJson)),
            Encoding.ASCII.GetBytes(record.PayloadSha256));
    }

    private static string Hash(string manifestJson, string reportJson) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            HashDomain + manifestJson.Length + "\n" + manifestJson + reportJson)));
}
