// Feature 39: clinic collaboration annotations (M116, schema reviews).
// Recovered from pre-revert assembly (2026-11-11 rebuild).

namespace DentalLab.Domain.Reviews;

public sealed class CollaborationAnnotation
{
    public Guid AnnotationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid SessionId { get; set; }
    public Guid CaseId { get; set; }
    public Guid AssetId { get; set; }
    public int AssetVersion { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public string Body { get; set; } = string.Empty;
    public string Status { get; set; } = CollaborationAnnotationStatuses.Open;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Guid? ResolvedByMembershipId { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public string? ResolutionNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class CollaborationAnnotationStatuses
{
    public const string Open = "Open";
    public const string Resolved = "Resolved";
    public static readonly string[] All = [Open, Resolved];

    public static bool IsOpen(string status) => status == Open;
}
