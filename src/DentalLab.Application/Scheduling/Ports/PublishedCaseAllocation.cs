// Feature 37: published case allocation view (recovered from pre-revert assembly).

using DentalLab.Domain.Scheduling;

namespace DentalLab.Application.Scheduling.Ports;

public sealed record PublishedCaseAllocation(
    ScheduleAllocation Allocation, Guid PlanId, string PlanName, string PlanStatus,
    Guid VersionId, int VersionNumber, string VersionStatus,
    DateTimeOffset? PublishedAtUtc, bool IsCurrentVersion);
