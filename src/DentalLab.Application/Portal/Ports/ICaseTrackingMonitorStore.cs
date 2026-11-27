// Feature 37: bounded system read used only by the delay monitor. Kept as a
// dedicated seam so a cross-tenant query never leaks into normal case stores.

namespace DentalLab.Application.Portal.Ports;

public sealed record CaseTrackingMonitorCase(Guid OrgId, Guid CaseId, Guid ClinicId);

public interface ICaseTrackingMonitorStore
{
    /// <summary>Active cases with an authoritative due date, newest due first.
    /// This is a bounded system read for delay evaluation; it never mutates.</summary>
    Task<List<CaseTrackingMonitorCase>> ListActiveWithDueDateAsync(
        int take, CancellationToken ct = default);
}
