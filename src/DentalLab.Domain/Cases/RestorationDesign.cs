// MP13: restoration design brief + immutable specification revisions.
// The brief is the technician-owned design intent for one case (objective,
// constraints, handoff notes, optional pinned source asset). It deliberately does
// NOT duplicate prescription fields: tooth/shade/material/unit role stay on
// CaseLine and are read from there. Revisions snapshot the brief at a point in
// time so review/comparison never rewrites history.
//
// Scope boundary: this is a specification/review record, not geometry authoring.
// No mesh is modified, no CAD kernel is claimed, and no clinical or manufacturing
// suitability is validated. Asset version chains remain the single source of truth
// for file history. Tenant == OrgId; links are Guid references re-checked by the
// service (ADR-0008).

namespace DentalLab.Domain.Cases;

public sealed class RestorationDesign
{
    public Guid DesignId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    /// <summary>Technician-written design objective (0-2000 chars).</summary>
    public string Objective { get; set; } = string.Empty;
    /// <summary>Technician-written constraints/notes (0-2000 chars).</summary>
    public string Constraints { get; set; } = string.Empty;
    /// <summary>Handoff notes for the next legitimate operation (0-1000 chars).</summary>
    public string HandoffNotes { get; set; } = string.Empty;
    /// <summary>Optional case-linked asset selected as the working source.</summary>
    public Guid? SourceAssetId { get; set; }
    /// <summary>Version of SourceAssetId at selection time (snapshot).</summary>
    public int? SourceAssetVersion { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public Guid UpdatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Immutable snapshot of the design brief. Never edited or deleted.</summary>
public sealed class RestorationDesignRevision
{
    public Guid RevisionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid DesignId { get; set; }
    /// <summary>Sequential per design (1..n); unique with DesignId.</summary>
    public int RevisionNumber { get; set; }
    public string Objective { get; set; } = string.Empty;
    public string Constraints { get; set; } = string.Empty;
    public string HandoffNotes { get; set; } = string.Empty;
    public Guid? SourceAssetId { get; set; }
    public int? SourceAssetVersion { get; set; }
    /// <summary>Required human change summary (3-500 chars).</summary>
    public string ChangeSummary { get; set; } = string.Empty;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
