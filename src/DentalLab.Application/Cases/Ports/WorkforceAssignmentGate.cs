// Module 06 ↔ production assignment boundary owned by Cases (consumer).
// Workforce implements this port in the Application.Workforce module so
// ProductionService never reads workforce tables directly.

namespace DentalLab.Application.Cases.Ports;

public sealed record WorkforceAssignmentCheckRequest(
    Guid OrgId, Guid MembershipId, Guid TaskId, Guid? RequiredSkillId,
    string? OperationKey, string? OperationName, Guid? WorkcellId, Guid? EquipmentId,
    DateTimeOffset? AtUtc = null);

public sealed record WorkforceAssignmentGateResult(
    bool Allowed, string Decision, string Summary, IReadOnlyList<string> Reasons,
    string? ProfileVersionHash);

public sealed record WorkforceAssignmentHistoryRequest(
    Guid OrgId, Guid TaskId, Guid CaseId, Guid ActorMembershipId,
    Guid? TechnicianMembershipId, Guid? PreviousTechnicianMembershipId,
    string Action, string Source, string? Reason,
    Guid? RequiredSkillId, string? OperationKey, string? OperationName,
    Guid? WorkcellId, Guid? EquipmentId, int? PlannedMinutes,
    DateTimeOffset? StartUtc = null, DateTimeOffset? EndUtc = null);

public interface IWorkforceAssignmentGate
{
    Task<WorkforceAssignmentGateResult> CheckAsync(
        WorkforceAssignmentCheckRequest request, CancellationToken ct = default);

    Task RecordAssignmentAsync(
        WorkforceAssignmentHistoryRequest request, CancellationToken ct = default);
}
