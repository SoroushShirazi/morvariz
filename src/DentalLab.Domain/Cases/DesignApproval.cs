// G09-S2 design approvals (REQ-DSN-01/03): a decision binds one exact asset
// version on one case. Rows are immutable once written — a resubmitted version
// gets a new decision row and the old decision stands. The pin designates the
// single currently-pinned decision per case; pinning is explicit and separate
// from deciding (approval never auto-pins). Tenant == OrgId; asset/case links
// are Guid references re-checked by the service (ADR-0008).

namespace DentalLab.Domain.Cases;

public static class DesignDecisions
{
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}

public sealed class DesignApproval
{
    public Guid ApprovalId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid AssetId { get; set; }
    /// <summary>Exact asset version bound at decision time (REQ-DSN-01 snapshot).</summary>
    public int AssetVersion { get; set; }
    /// <summary>Approved or Rejected. Validated at the service boundary.</summary>
    public string Decision { get; set; } = string.Empty;
    /// <summary>Decision rationale, 3-1000 chars (vague approves are rejected).</summary>
    public string Reason { get; set; } = string.Empty;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

/// <summary>At most one pinned decision per case (unique CaseId).</summary>
public sealed class CaseDesignPin
{
    public Guid PinId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid ApprovalId { get; set; }
    public Guid PinnedByMembershipId { get; set; }
    public DateTimeOffset PinnedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
