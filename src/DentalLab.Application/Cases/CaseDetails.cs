// M06: shared read models for case screens (service-owned shapes, not HTTP contracts).

namespace DentalLab.Application.Cases;

/// <summary>Phase 67: one persisted history event projected for dashboard flow
/// aggregation. Bounded server-side; bucketed per UTC day by the caller.</summary>
public sealed record CaseEventPoint(string Action, DateTimeOffset At);

/// <summary>Phase 67: per-day intake/completion counts. UTC-day buckets,
/// disclosed as such — the UI labels the basis explicitly.</summary>
public sealed record CaseFlowDay(DateOnly Date, int Submitted, int Completed);

public sealed record CaseFlow(IReadOnlyList<CaseFlowDay> Days, int WindowDays, string Basis);

public sealed record CaseLineInput(
    Guid CatalogItemId, string Tooth, string Shade, string? Material,
    int Quantity, string? Notes, string? ShadeSystem = null,
    string? ImplantSystem = null, string? ImplantComponentRef = null,
    Guid? ProsthesisGroupId = null, string? UnitRole = null);

public sealed record CaseLineDetails(
    Guid CaseLineId, Guid CatalogItemId, string Tooth, string Shade, string? Material,
    int Quantity, decimal? SnapshotUnitPrice, string? SnapshotCurrency,
    string? SnapshotItemName, string? SnapshotItemCode, string Status, string? Notes,
    string? ShadeSystem = null, string? ImplantSystem = null, string? ImplantComponentRef = null,
    Guid? ProsthesisGroupId = null, string? UnitRole = null);

public sealed record CaseDetails(
    Guid CaseId, string CaseNumber, string Status, Guid ClinicId, string ClinicName,
    Guid? DentistId, string? DentistName, string PatientRef, string Priority,
    DateOnly? DueDate, string? Notes, Guid? AssignedMembershipId, int WorkflowVersion,
    bool HasSnapshot, DateTimeOffset CreatedAtUtc, int LineCount, int RevisionCount,
    Guid? BranchId = null, DateTimeOffset? SubmittedAtUtc = null,
    // Base64 rowversion token (see RowVersionCodec) — echo as expectedRowVersion on updates.
    string? RowVersion = null);

public sealed record CaseRevisionDetails(
    Guid CaseRevisionId, int RevisionNumber, Guid ChangedByMembershipId,
    string Reason, string DiffJson, DateTimeOffset CreatedAtUtc);

public sealed record CaseEventDetails(
    Guid CaseEventId, string Action, Guid ActorMembershipId,
    string? Reason, string? Detail, DateTimeOffset CreatedAtUtc);

public sealed record CaseNoteDetails(
    Guid CaseNoteId, Guid AuthorMembershipId, string Body, DateTimeOffset CreatedAtUtc,
    string Kind, Guid? ReplyToNoteId, Guid? AttachmentAssetId);

public sealed record CasePage(IReadOnlyList<CaseDetails> Items, int Total);

public sealed record DuplicateSuspicion(
    Guid CaseId, string CaseNumber, string PatientRef, IReadOnlyList<string> Teeth);
