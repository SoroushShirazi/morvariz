// Phase 35: inspection review and product release contracts. These types are
// quality-owned decisions; source production, inventory, equipment and
// shipment facts remain references into their owning modules.

namespace DentalLab.Application.Quality;

public static class InspectionReviewDecisions
{
    public const string Approve = "Approve";
    public const string Reject = "Reject";
    public const string ChangesRequested = "ChangesRequested";
}

public sealed record InspectionReviewItem(
    Guid InspectionId, Guid CaseId, string CaseNumber, Guid? TaskId, string Verdict,
    string? Reason, Guid? TemplateId, int? TemplateRevisionNumber, string ReviewStatus,
    Guid InspectorMembershipId, DateTimeOffset CreatedAtUtc,
    Guid? ReviewedByMembershipId, DateTimeOffset? ReviewedAtUtc, string? ReviewNote);

public static class ReleaseCheckStatus
{
    public const string Pass = "Pass";
    public const string Warning = "Warning";
    public const string Blocked = "Blocked";
    public const string Unknown = "Unknown";
}

public static class ReleaseDecision
{
    public const string Ready = "Ready";
    public const string ReadyWithWarnings = "ReadyWithWarnings";
    public const string Blocked = "Blocked";
    public const string Unknown = "Unknown";
}

/// <summary>A readiness check. `Status`, `Summary` and `Details` keep the
/// original English payload; `StatusCode`, `SummaryCode`, `BlockerCodes` and
/// `DetailValues` are stable codes the client localizes without translating
/// user-entered text.</summary>
public sealed record ReleaseCheckView(
    string Key, string Status, string Summary, string SourceDomain,
    string? SourceReference, IReadOnlyList<string> Details,
    string StatusCode = "", string SummaryCode = "",
    IReadOnlyList<string>? BlockerCodes = null,
    IReadOnlyList<string>? DetailValues = null);

public sealed record ReleaseReadinessView(
    Guid CaseId, string CaseNumber, string Decision, DateTimeOffset EvaluatedAtUtc,
    Guid? FinalInspectionId, IReadOnlyList<ReleaseCheckView> Checks,
    IReadOnlyList<string> Blockers, IReadOnlyList<string> Warnings);

public sealed record QualityReleaseDetails(
    Guid ReleaseId, Guid CaseId, string CaseNumber, string Status, Guid? FinalInspectionId,
    Guid? TemplateId, int? TemplateRevisionNumber, Guid RequestedByMembershipId,
    DateTimeOffset RequestedAtUtc, string? RequestNote, Guid? DecidedByMembershipId,
    DateTimeOffset? DecidedAtUtc, string? DecisionNote, Guid? RestrictedByMembershipId,
    DateTimeOffset? RestrictedAtUtc, string? RestrictionReason);

public static class QualityReleasePolicy
{
    public static string Decide(IReadOnlyList<ReleaseCheckView> checks)
    {
        if (checks.Any(c => c.Status == ReleaseCheckStatus.Blocked))
            return ReleaseDecision.Blocked;
        if (checks.Any(c => c.Status == ReleaseCheckStatus.Unknown))
            return ReleaseDecision.Unknown;
        if (checks.Any(c => c.Status == ReleaseCheckStatus.Warning))
            return ReleaseDecision.ReadyWithWarnings;
        return ReleaseDecision.Ready;
    }
}
