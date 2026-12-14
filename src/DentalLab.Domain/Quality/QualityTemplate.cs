// Batch87: versioned inspection templates. The template carries the
// lifecycle; revisions are immutable snapshots (checklist items as
// bounded JSON). An inspection stamps (TemplateId, RevisionNumber) at
// record time — old inspections never change meaning when a template
// is superseded. This is not a certification standard.

namespace DentalLab.Domain.Quality;

public enum QualityTemplateStatus
{
    Draft = 0,
    InReview = 1,
    Approved = 2,
    Released = 3,
    Superseded = 4,
    Archived = 5
}

public sealed class QualityTemplate
{
    public Guid TemplateId { get; set; }
    public Guid OrgId { get; set; }
    public string Title { get; set; } = string.Empty;
    /// <summary>Free scope label (restoration category, stage...). No taxonomy enforced.</summary>
    public string Category { get; set; } = "General";
    public string? Stage { get; set; }
    public QualityTemplateStatus Status { get; set; } = QualityTemplateStatus.Draft;
    public Guid? CurrentRevisionId { get; set; }
    /// <summary>Template this one supersedes, if any (same org).</summary>
    public Guid? SupersedesTemplateId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class QualityTemplateRevision
{
    public Guid RevisionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid TemplateId { get; set; }
    public int RevisionNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    /// <summary>Bounded checklist JSON: [{code?, text, requiresEvidence?}].</summary>
    public string ItemsJson { get; set; } = "[]";
    public Guid? SupersedesRevisionId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
