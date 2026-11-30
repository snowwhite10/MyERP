using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MyERP.Modules.Purchasing.Contracts;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>Exact row payload for the PUR owner manifest store. A digest detects truncated or altered saved JSON.</summary>
public static class PurchaseTrackingManifestPayload
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static (string Json, string Sha256) Encode(PurchaseTrackingManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var json = JsonSerializer.Serialize(manifest.Rows, JsonOptions);
        return (json, Digest(json));
    }

    public static PurchaseTrackingManifest Decode(string json, string sha256)
    {
        if (string.IsNullOrEmpty(json) || sha256 is null || sha256.Length != 64 ||
            !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Digest(json)),
                Encoding.ASCII.GetBytes(sha256)))
            throw new ArgumentException("Saved report manifest digest is invalid.", nameof(sha256));
        try
        {
            var rows = JsonSerializer.Deserialize<PurchaseOrderTrackingRow[]>(json, JsonOptions)
                ?? throw new JsonException("Manifest rows are missing.");
            return PurchaseTrackingManifest.Create(rows);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Saved report manifest rows are invalid.", nameof(json), ex);
        }
    }

    private static string Digest(string json) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
}
