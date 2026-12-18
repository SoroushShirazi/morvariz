// Module 06 ↔ Module 05 integration contracts. Scheduling depends on these
// application-level providers; it never reads workforce tables directly and
// the optimization engine never duplicates verification logic.

namespace DentalLab.Application.Workforce;

public sealed record TechnicianQualifiedSkillData(
    Guid SkillId, int LevelOrdinal, string Status, DateTimeOffset? EffectiveFromUtc,
    DateTimeOffset? ExpiresAtUtc, string? Restrictions, string? VerificationSource);

public sealed record TechnicianCertificationData(
    Guid CertificationTypeId, string Status, DateOnly? ExpiryDate, string? Restrictions);

public sealed record TechnicianEquipmentAuthorizationData(
    Guid EquipmentId, string Operation, DateTimeOffset? ValidUntilUtc);

public sealed record TechnicianQualificationData(
    Guid MembershipId, string DisplayName, Guid? BranchId, bool IsActive, string OperationalStatus,
    IReadOnlyList<TechnicianQualifiedSkillData> Skills,
    IReadOnlyList<TechnicianCertificationData> Certifications,
    IReadOnlyList<Guid> WorkcellIds,
    IReadOnlyList<TechnicianEquipmentAuthorizationData> EquipmentAuthorizations,
    string ProfileVersionHash, string? JobTitle = null);

public sealed record WorkforceRequirementSkillData(
    Guid SkillId, int MinLevelOrdinal, bool RequireVerified, IReadOnlyList<Guid> EquivalentSkillIds);

public sealed record WorkforceRequirementData(
    Guid RequirementId, string Name, string Mode, int? MinLevelOrdinal, bool RequireVerified,
    IReadOnlyList<WorkforceRequirementSkillData> Skills, Guid? RequiredCertificationTypeId,
    bool RequireCurrentCertification, bool RequireEquipmentAuthorization,
    bool RequireWorkcenterAssignment, string? OperationKey, string? OperationName,
    Guid? WorkcellId, Guid? EquipmentId, bool IsActive);

public sealed record TechnicianAvailabilityData(
    Guid MembershipId, string DisplayName, Guid? BranchId, bool IsActive, string OperationalStatus,
    IReadOnlyList<WorkforceUnavailableFact> Unavailable, IReadOnlyList<Guid> WorkcellIds);

public sealed record WorkforceAvailableWindowData(
    DateTimeOffset StartUtc, DateTimeOffset EndUtc, string Source, string TimeZoneId);

public interface ITechnicianQualificationProvider
{
    Task<IReadOnlyList<TechnicianQualificationData>> GetTechniciansAsync(
        Guid orgId, Guid? branchId, DateTimeOffset atUtc, CancellationToken ct = default);

    Task<IReadOnlyList<WorkforceRequirementData>> GetRequirementsAsync(
        Guid orgId, CancellationToken ct = default);

    Task<EligibilityEvaluation> EvaluateAsync(
        Guid orgId, Guid membershipId, EligibilityContext context, DateTimeOffset atUtc,
        CancellationToken ct = default);
}

public interface ITechnicianAvailabilityProvider
{
    Task<IReadOnlyList<TechnicianAvailabilityData>> GetAvailabilityAsync(
        Guid orgId, Guid? branchId, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken ct = default);

    Task<TechnicianAvailabilityData?> GetTechnicianAsync(
        Guid orgId, Guid membershipId, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken ct = default);

    Task<IReadOnlyList<WorkforceAvailableWindowData>> GetAvailableWindowsAsync(
        Guid orgId, Guid membershipId, Guid? branchId, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken ct = default);
}
