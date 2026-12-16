// M06: case + line + revision + event roots (REQ-CSE-01..09, D07 intake slices).
// Tenant == OrgId; clinic/dentist/catalog links are Guid references checked by services
// (ADR-0008: no cross-schema FKs). Status moves ONLY through CaseService transitions —
// direct status writes bypass history/snapshot guards. Deletion never happens (history intact).
// OQ-S1/S2 safe defaults: free-form work options, mandatory shade, FDI format check only
// (no clinical span/mixture rules — specialist-gated). PatientRef is opaque (REQ-CSE-09:
// no diagnosis/national-ID fields exist anywhere in the case contract).

namespace DentalLab.Domain.Cases;

using DentalLab.Domain.Common;

public enum CaseStatus
{
    Draft = 0,
    Submitted = 1,
    Accepted = 2,
    Rejected = 3,
    Cancelled = 4,
    Completed = 5
}

public enum CasePriority
{
    Normal = 0,
    Rush = 1
}

public enum CaseLineStatus
{
    Active = 0,
    Cancelled = 1
}

public sealed class Case
{
    public Guid CaseId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Human-readable per-org number (C-YYYY-NNNN). Unique per org; assigned at intake.</summary>
    public string CaseNumber { get; set; } = string.Empty;
    public CaseStatus Status { get; set; } = CaseStatus.Draft;
    public Guid ClinicId { get; set; }
    public Guid? DentistId { get; set; }
    /// <summary>Opaque clinic-side reference (REQ-CSE-09). Never parsed, never validated clinically.</summary>
    public string PatientRef { get; set; } = string.Empty;
    public CasePriority Priority { get; set; } = CasePriority.Normal;
    public DateOnly? DueDate { get; set; }
    public string? Notes { get; set; }
    /// <summary>Membership that created the intake (actor for history).</summary>
    public Guid CreatedByMembershipId { get; set; }
    /// <summary>Membership currently assigned (planning handoff, M08 owns workload logic).</summary>
    public Guid? AssignedMembershipId { get; set; }
    /// <summary>Workflow version bound at accept (REQ-CSE-04 snapshot immunity).</summary>
    public int WorkflowVersion { get; set; }
    /// <summary>Batch84: tooth-numbering system as submitted. Only FDI is
    /// currently accepted by intake validation; the value is stored explicitly
    /// so no system is ever silently assumed.</summary>
    public string NumberingSystem { get; set; } = "FDI";
    /// <summary>Batch88: current processing branch (receiving branch). Null =
    /// legacy/unassigned scope — never auto-assigned, only set explicitly or
    /// via a recorded branch transfer. Tenant ownership stays OrgId.</summary>
    public Guid? BranchId { get; set; }
    /// <summary>Accept-time snapshot: clinic/dentist/catalog/price/tooth JSON (REQ-CSE-04).</summary>
    public string? AcceptedSnapshotJson { get; set; }
    /// <summary>Client idempotency key for intake retries (A10 pattern: per-org
    /// unique, nulls excluded). Same key returns the existing case; a reused key
    /// with different order content is a 409.</summary>
    public string? IdempotencyKey { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];

    /// <summary>Ownership-clear transition: validates against <see cref="CaseLifecycle"/>
    /// (Result/Error, no exceptions for business failures) and only then mutates.</summary>
    public Result TransitionTo(CaseStatus target)
    {
        if (!CaseLifecycle.CanTransition(Status, target))
            return Result.Fail(Errors.Conflict(
                $"Case cannot move from {Status} to {target}."));
        Status = target;
        return Result.Ok();
    }
}

public sealed class CaseLine
{
    public Guid CaseLineId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid CatalogItemId { get; set; }
    /// <summary>FDI notation, format-checked only (e.g. 11-48 permanent, 51-85 deciduous).</summary>
    public string Tooth { get; set; } = string.Empty;
    /// <summary>Mandatory per line (REQ-CSE-01: missing shade → 422 at intake).</summary>
    public string Shade { get; set; } = string.Empty;
    /// <summary>Batch84: shade-system identity as supplied (e.g. "Vita Classical").
    /// Stored verbatim, never converted between systems.</summary>
    public string? ShadeSystem { get; set; }
    public string? Material { get; set; }
    /// <summary>Batch84: manufacturer-supplied implant system name, if the
    /// clinician provided one. No compatibility is inferred from it.</summary>
    public string? ImplantSystem { get; set; }
    /// <summary>Batch84: manufacturer-supplied component reference (abutment,
    /// scan body, analog...), verbatim. Never validated against a catalog.</summary>
    public string? ImplantComponentRef { get; set; }
    /// <summary>Batch84: clinician-provided prosthesis grouping (multi-unit
    /// bridge, full arch...). Lines sharing a key belong to one prosthesis.</summary>
    public Guid? ProsthesisGroupId { get; set; }
    /// <summary>Batch84: role within the group, as supplied (abutment, pontic,
    /// unit, framework...). Never inferred from geometry.</summary>
    public string? UnitRole { get; set; }
    public int Quantity { get; set; } = 1;
    /// <summary>Accept-time unit price snapshot (REQ-CSE-04). Null until accepted.</summary>
    public decimal? SnapshotUnitPrice { get; set; }
    public string? SnapshotCurrency { get; set; }
    /// <summary>Accept-time catalog name/code snapshot (renames must not rewrite history).</summary>
    public string? SnapshotItemName { get; set; }
    public string? SnapshotItemCode { get; set; }
    public CaseLineStatus Status { get; set; } = CaseLineStatus.Active;
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];

    /// <summary>Pure field validation owned by the domain (Result/Error, no
    /// exceptions for business failures). Catalog existence/activity stays in
    /// the service, which needs the catalog store.</summary>
    public Result Validate() => CaseLinePolicy.Validate(this);

    /// <summary>Duplicate = same trimmed tooth + same catalog item (see
    /// <see cref="CaseLinePolicy.IsDuplicateOf"/>).</summary>
    public bool IsDuplicateOf(CaseLine other) => CaseLinePolicy.IsDuplicateOf(this, other);
}

public sealed class CaseRevision
{
    public Guid CaseRevisionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public int RevisionNumber { get; set; }
    /// <summary>Actor + reason are mandatory (REQ-CSE-05/07). Rows are immutable once written.</summary>
    public Guid ChangedByMembershipId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string DiffJson { get; set; } = "{}";
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class CaseEvent
{
    public Guid CaseEventId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public string Action { get; set; } = string.Empty;
    public Guid ActorMembershipId { get; set; }
    public string? Reason { get; set; }
    public string? Detail { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
