using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MyERP.Shared.Reporting;

/// <summary>Owner report types with a frozen operational source set. Values are token protocol names.</summary>
public enum OperationalReportKind
{
    PurchaseOrderTracking,
    PurchaseDetail,
    PurchaseByProduct,
    PurchaseBySupplier,
    SalesOrderTracking,
    SalesDetail,
    SalesByProduct,
    SalesByClient,
    InventoryFlowDetail,
    InventoryBalance,
    InventoryFlowSummary
}

/// <summary>Current company, actor authority digest and every filter that can change report membership.</summary>
public sealed record OperationalReportBinding(long CompanyId, string ActorScopeDigest, OperationalReportKind Kind,
    DateOnly From, DateOnly Through, long? PartnerId, long? ItemId, bool OpenOnly, int PageSize);

/// <summary>Owner position marker and persisted manifest identity; next page is one-based. For a fully materialized
/// source set, the marker equals the manifest ID (ADR-243); it is not a source commit-order claim.</summary>
public sealed record OperationalReportPosition(long CutoffSequence, long ManifestId, int PageNumber);

public enum OperationalCursorStatus { Ok, Rejected, Expired, Misconfigured }

public sealed record OperationalCursorResult(string? Token, OperationalReportPosition? Position,
    OperationalCursorStatus Status, string? Field);

/// <summary>
/// Pure, versioned HMAC continuation rule for PUR/SD/INV owner reports. This does not grant authority, read a clock or
/// store a manifest. Owners must recheck permission and scope, then verify a persisted manifest before serving rows.
/// </summary>
public static class OperationalReportCursor
{
    public const int MaxTokenLength = 1024;
    public const int MinKeyLength = 32;
    private const string Version = "v1";
    private const string Domain = "MyERP.Operational.ReportCursor.v1\n";
    private const string DateFormat = "yyyyMMdd";
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static OperationalCursorResult Issue(OperationalReportBinding? binding,
        OperationalReportPosition? position, byte[]? key)
    {
        if (key is not { Length: >= MinKeyLength }) return Fail(OperationalCursorStatus.Misconfigured, "key");
        if (BindingError(binding) is { } field) return Fail(OperationalCursorStatus.Rejected, field);
        if (PositionError(position) is { } positionField) return Fail(OperationalCursorStatus.Rejected, positionField);
        var payload = StrictUtf8.GetBytes(Serialize(binding!, position!));
        var signed = Encode(payload) + "." + Encode(Sign(key, payload));
        return signed.Length > MaxTokenLength ? Fail(OperationalCursorStatus.Rejected, "token")
            : new(signed, position, OperationalCursorStatus.Ok, null);
    }

    public static OperationalCursorResult Validate(string? token, OperationalReportBinding? request,
        byte[]? key, DateTimeOffset now, DateTimeOffset? expiresAt)
    {
        if (key is not { Length: >= MinKeyLength }) return Fail(OperationalCursorStatus.Misconfigured, "key");
        if (BindingError(request) is { } field) return Fail(OperationalCursorStatus.Rejected, field);
        if (now == default) return Fail(OperationalCursorStatus.Rejected, "now");
        if (string.IsNullOrWhiteSpace(token)) return Fail(OperationalCursorStatus.Rejected, "token");
        if (token.Length > MaxTokenLength) return Fail(OperationalCursorStatus.Rejected, "token");
        var parts = token.Split('.');
        if (parts.Length != 2 || !TryDecode(parts[0], out var payload) || !TryDecode(parts[1], out var mac)
            || mac.Length != 32) return Fail(OperationalCursorStatus.Rejected, "token");
        var expected = Sign(key, payload);
        if (!CryptographicOperations.FixedTimeEquals(expected, mac))
            return Fail(OperationalCursorStatus.Rejected, "token");
        if (!TryParse(payload, out var actual, out var position))
            return Fail(OperationalCursorStatus.Rejected, "token");
        if (BindingMismatch(actual!, request!) is { } mismatch)
            return Fail(OperationalCursorStatus.Rejected, mismatch);
        if (expiresAt is null || now >= expiresAt.Value)
            return Fail(OperationalCursorStatus.Expired, "manifest");
        return new(null, position, OperationalCursorStatus.Ok, null);
    }

    private static OperationalCursorResult Fail(OperationalCursorStatus status, string field) =>
        new(null, null, status, field);

    private static string? BindingError(OperationalReportBinding? b)
    {
        if (b is null) return "binding";
        if (b.CompanyId <= 0) return "companyId";
        if (b.ActorScopeDigest is null || b.ActorScopeDigest.Length != 64
            || b.ActorScopeDigest.Any(c => c is not (>= '0' and <= '9' or >= 'a' and <= 'f')))
            return "actorScopeDigest";
        if (!Enum.IsDefined(b.Kind)) return "kind";
        if (b.From == default || b.Through == default || b.Through < b.From || b.Through.DayNumber - b.From.DayNumber >= 366)
            return "through";
        if (b.PartnerId is <= 0) return "partnerId";
        if (b.ItemId is <= 0) return "itemId";
        if (b.Kind is not (OperationalReportKind.PurchaseOrderTracking or OperationalReportKind.SalesOrderTracking)
            && b.OpenOnly) return "openOnly";
        return b.PageSize is < 1 or > 200 ? "pageSize" : null;
    }

    private static string? PositionError(OperationalReportPosition? p)
    {
        if (p is null) return "position";
        if (p.CutoffSequence <= 0) return "cutoffSequence";
        if (p.ManifestId <= 0) return "manifestId";
        return p.PageNumber is < 2 or > 1_000_000 ? "pageNumber" : null;
    }

    private static string? BindingMismatch(OperationalReportBinding a, OperationalReportBinding b)
    {
        if (a.CompanyId != b.CompanyId) return "companyId";
        if (a.ActorScopeDigest != b.ActorScopeDigest) return "actorScopeDigest";
        if (a.Kind != b.Kind) return "kind";
        if (a.From != b.From) return "from";
        if (a.Through != b.Through) return "through";
        if (a.PartnerId != b.PartnerId) return "partnerId";
        if (a.ItemId != b.ItemId) return "itemId";
        if (a.OpenOnly != b.OpenOnly) return "openOnly";
        return a.PageSize != b.PageSize ? "pageSize" : null;
    }

    private static string Serialize(OperationalReportBinding b, OperationalReportPosition p) => string.Join('|',
        Version, Number(b.CompanyId), b.ActorScopeDigest, b.Kind.ToString(),
        b.From.ToString(DateFormat, CultureInfo.InvariantCulture),
        b.Through.ToString(DateFormat, CultureInfo.InvariantCulture),
        b.PartnerId is { } partner ? Number(partner) : "", b.ItemId is { } item ? Number(item) : "",
        b.OpenOnly ? "1" : "0", Number(b.PageSize), Number(p.CutoffSequence), Number(p.ManifestId),
        Number(p.PageNumber));

    private static string Number(long n) => n.ToString(CultureInfo.InvariantCulture);
    private static byte[] Sign(byte[] key, byte[] payload)
    {
        var domain = StrictUtf8.GetBytes(Domain);
        var message = new byte[domain.Length + payload.Length];
        domain.CopyTo(message, 0);
        payload.CopyTo(message, domain.Length);
        return HMACSHA256.HashData(key, message);
    }

    private static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static bool TryDecode(string text, out byte[] bytes)
    {
        bytes = [];
        if (text.Length == 0 || text.Length % 4 == 1 || text.Any(c => c is not
                (>= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_'))) return false;
        try { bytes = Convert.FromBase64String(text.Replace('-', '+').Replace('_', '/') + new string('=', (4 - text.Length % 4) % 4)); }
        catch (FormatException) { return false; }
        return Encode(bytes) == text;
    }

    private static bool TryParse(byte[] payload, out OperationalReportBinding? binding,
        out OperationalReportPosition? position)
    {
        binding = null;
        position = null;
        string value;
        try { value = StrictUtf8.GetString(payload); }
        catch (DecoderFallbackException) { return false; }
        var f = value.Split('|');
        if (f.Length != 13 || f[0] != Version || !Long(f[1], out var company)
            || !Enum.TryParse<OperationalReportKind>(f[3], false, out var kind)
            || !DateOnly.TryParseExact(f[4], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var from)
            || !DateOnly.TryParseExact(f[5], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var through)
            || !OptionalLong(f[6], out var partner) || !OptionalLong(f[7], out var item)
            || f[8] is not ("0" or "1") || !Int(f[9], out var size)
            || !Long(f[10], out var cutoff) || !Long(f[11], out var manifest)
            || !Int(f[12], out var page)) return false;
        var b = new OperationalReportBinding(company, f[2], kind, from, through, partner, item, f[8] == "1", size);
        var p = new OperationalReportPosition(cutoff, manifest, page);
        if (BindingError(b) is not null || PositionError(p) is not null || Serialize(b, p) != value) return false;
        binding = b;
        position = p;
        return true;
    }

    private static bool OptionalLong(string value, out long? number)
    {
        number = null;
        if (value.Length == 0) return true;
        if (!Long(value, out var parsed)) return false;
        number = parsed;
        return true;
    }

    private static bool Long(string value, out long number) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    private static bool Int(string value, out int number) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number);
}
