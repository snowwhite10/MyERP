using System.Text.Json.Serialization;
using MyERP.Shared.Domain;
using MyERP.Shared.Security;

namespace MyERP.Modules.Purchasing.Domain;

[JsonConverter(typeof(JsonStringEnumConverter<RequisitionStatus>))]
public enum RequisitionStatus { Draft, PendingApproval, Rejected, Approved, Closed }

public sealed class Requisition : BusinessEntity, ISoftDeletable, IDataScopedEntity
{
    public required string DocumentNo { get; set; }
    public DateOnly BusinessDate { get; set; }
    public long RequesterId { get; set; }
    public long? BranchId { get; set; }
    public long? DepartmentId { get; set; }
    public long OwnerUserId => RequesterId;
    public RequisitionStatus Status { get; set; } = RequisitionStatus.Draft;
    public string? Remark { get; set; }
    public string? CustomFields { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public List<RequisitionLine> Lines { get; } = [];
}

public sealed class RequisitionLine : BusinessEntity
{
    public long RequisitionId { get; set; }
    public int LineNo { get; set; }
    public long ItemId { get; set; }
    public DateOnly RequiredDate { get; set; }
    public decimal Quantity { get; set; }
    public decimal OrderedQuantity { get; set; }
    public string? Remark { get; set; }
}
