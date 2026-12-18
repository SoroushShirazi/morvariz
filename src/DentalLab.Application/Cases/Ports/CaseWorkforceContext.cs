// Module 04 ↔ Module 06 read-only case context boundary. Implemented by
// Workforce; returns only safe professional assignment context for staff
// Case 360 views. Clinic portal views never call this port.

namespace DentalLab.Application.Cases.Ports;

public sealed record CaseWorkforceAssignmentContext(
    Guid TaskId, Guid? TechnicianMembershipId, string? TechnicianName, string? JobTitle,
    IReadOnlyList<string> VerifiedSkills, string AssignmentStatus, string? OperationName,
    DateTimeOffset? PlannedStartUtc, DateTimeOffset? PlannedEndUtc, string? WorkcellName,
    string? QualificationSummary);

public interface ICaseWorkforceContextProvider
{
    Task<IReadOnlyDictionary<Guid, CaseWorkforceAssignmentContext>> LoadForCaseAsync(
        Guid orgId, IReadOnlyCollection<Guid> taskIds, CancellationToken ct = default);
}
