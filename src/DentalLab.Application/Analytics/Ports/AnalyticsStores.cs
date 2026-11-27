// Batch94: analytics ports (Application owns the seams, Infrastructure implements).

using DentalLab.Domain.Analytics;

namespace DentalLab.Application.Analytics.Ports;

public interface ISavedReportStore
{
    Task<SavedReport?> GetAsync(Guid reportId, CancellationToken ct = default);
    Task<List<SavedReport>> ListForOwnerAsync(Guid orgId, Guid ownerMembershipId, CancellationToken ct = default);
    /// <summary>Feature 44: own reports plus reports shared to the organization.</summary>
    Task<List<SavedReport>> ListVisibleAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default);
    Task<List<SavedReport>> ListAllAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(SavedReport row, CancellationToken ct = default);
    Task UpdateAsync(SavedReport row, CancellationToken ct = default);
    Task RemoveAsync(SavedReport row, CancellationToken ct = default);
}

// Feature 44: persisted execution artifacts (bounded per-report history).
public interface IReportRunStore
{
    Task<ReportRun?> GetAsync(Guid runId, CancellationToken ct = default);
    Task<List<ReportRun>> ListForReportAsync(Guid orgId, Guid reportId, int cap, CancellationToken ct = default);
    Task AddAsync(ReportRun row, CancellationToken ct = default);
    Task UpdateAsync(ReportRun row, CancellationToken ct = default);
    Task RemoveAsync(ReportRun row, CancellationToken ct = default);
}

// Feature 44: recurring execution subscriptions.
public interface IReportScheduleStore
{
    Task<ReportSchedule?> GetAsync(Guid scheduleId, CancellationToken ct = default);
    Task<List<ReportSchedule>> ListForReportAsync(Guid orgId, Guid reportId, CancellationToken ct = default);
    Task<List<ReportSchedule>> ListDueAsync(DateTimeOffset now, int cap, CancellationToken ct = default);
    Task AddAsync(ReportSchedule row, CancellationToken ct = default);
    Task UpdateAsync(ReportSchedule row, CancellationToken ct = default);
    Task RemoveAsync(ReportSchedule row, CancellationToken ct = default);
    /// <summary>Feature 44b single-flight: drops a locally staged insert
    /// after a lost unique race so the winner row can be re-read and updated.</summary>
    Task DetachAsync(ReportSchedule row, CancellationToken ct = default);
}
