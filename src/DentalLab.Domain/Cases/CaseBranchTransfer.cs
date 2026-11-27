// Batch88: recorded case branch transfers. The case's BranchId changes
// ONLY through this history — never silently, never by reassignment side
// effects. Tenant ownership stays OrgId; this is processing location.
// Feature 43: transfers gain an acceptance lifecycle (Pending → Accepted /
// Declined); the direct org-admin assignment path stays immediate.

namespace DentalLab.Domain.Cases;

using DentalLab.Domain.Common;

public static class BranchTransferStatuses
{
    public const string Pending = "Pending";
    public const string Accepted = "Accepted";
    public const string Declined = "Declined";
    public static readonly string[] All = [Pending, Accepted, Declined];
}

public sealed class CaseBranchTransfer
{
    public Guid TransferId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? FromBranchId { get; set; }
    public Guid? ToBranchId { get; set; }
    /// <summary>Feature 43: acceptance lifecycle. Direct assignments are recorded
    /// as Accepted; inter-branch transfers start Pending until received/declined.</summary>
    public string Status { get; set; } = BranchTransferStatuses.Pending;
    public string Reason { get; set; } = string.Empty;
    public Guid ActorMembershipId { get; set; }
    public Guid? DecidedByMembershipId { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public string? DecisionReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }

    /// <summary>Acceptance lifecycle step (Pending -&gt; Accepted | Declined).</summary>
    public Result Decide(string targetStatus)
    {
        var allowed = BranchTransferLifecycle.EnsureTransitionable(this, targetStatus);
        if (allowed.IsFailure) return allowed;
        Status = targetStatus;
        return Result.Ok();
    }
}
