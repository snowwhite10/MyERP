using MyERP.Shared.Domain;

namespace MyERP.Modules.Finance.Domain;

/// <summary>FI-owned acquisition card. Draft has no accounting effect; posting is added by WU-FI-012a2.</summary>
public sealed class FixedAsset : BusinessEntity, ISoftDeletable
{
    public required string AssetCode { get; set; }
    public required string Description { get; set; }
    public long AssetClassId { get; set; }
    public DateOnly AcquisitionDate { get; set; }
    public DateOnly InServiceDate { get; set; }
    public decimal Cost { get; set; }
    public decimal Residual { get; set; }
    public int UsefulLifeMonths { get; set; }
    public required string Currency { get; set; }
    public int CurrencyDecimals { get; set; }
    public string? SourceReference { get; set; }
    public FixedAssetStatus Status { get; set; } = FixedAssetStatus.Draft;
    public long? ApprovalInstanceId { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public enum FixedAssetStatus { Draft, Pending, Rejected, Approved, Posted, Disposed }

/// <summary>Permanent, immutable evidence of one capitalised asset and its joined GL journal.</summary>
public sealed class FixedAssetAcquisitionSource : BusinessEntity
{
    public const string AcquisitionType = "FixedAssetAcquisition";
    public long AssetId { get; set; }
    public string SourceType { get; set; } = AcquisitionType;
    public long SourceId { get; set; }
    public int SourceVersion { get; set; }
    public required string Fingerprint { get; set; }
    public long GlJournalId { get; set; }
}
