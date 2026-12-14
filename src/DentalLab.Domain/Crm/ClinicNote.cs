// Batch89: internal relationship notes. Internal only by construction —
// the portal projection never reads this table, and no portal endpoint
// references it. Notes carry no sensitive personal data by policy.

namespace DentalLab.Domain.Crm;

public static class ClinicNoteCategory
{
    public const string General = "General";
    public const string Relationship = "Relationship";
    public const string Commercial = "Commercial";
    public const string Service = "Service";

    public static readonly string[] All = [General, Relationship, Commercial, Service];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public sealed class ClinicNote
{
    public Guid NoteId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    public Guid? CaseId { get; set; }
    public string Category { get; set; } = ClinicNoteCategory.General;
    public string Body { get; set; } = string.Empty;
    public Guid AuthorMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
