// Batch92: governance ports (Application owns the seams, Infrastructure implements).

using DentalLab.Domain.Governance;

namespace DentalLab.Application.Governance.Ports;

public interface IGovernanceScopeStore
{
    Task<GovernanceScope?> GetAsync(Guid orgId, CancellationToken ct = default);
    Task AddAsync(GovernanceScope row, CancellationToken ct = default);
    Task UpdateAsync(GovernanceScope row, CancellationToken ct = default);
}

public interface IRegulatorySourceStore
{
    Task<List<RegulatorySource>> ListAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(RegulatorySource row, CancellationToken ct = default);
}

public interface IRiskStore
{
    Task<RiskEntry?> GetAsync(Guid riskId, CancellationToken ct = default);
    Task<List<RiskEntry>> ListAsync(Guid orgId, string? status, int cap, CancellationToken ct = default);
    Task AddAsync(RiskEntry row, CancellationToken ct = default);
    Task UpdateAsync(RiskEntry row, CancellationToken ct = default);
}

public interface IChangeStore
{
    Task<ChangeRecord?> GetAsync(Guid changeId, CancellationToken ct = default);
    Task<List<ChangeRecord>> ListAsync(Guid orgId, string? status, int cap, CancellationToken ct = default);
    Task AddAsync(ChangeRecord row, CancellationToken ct = default);
    Task UpdateAsync(ChangeRecord row, CancellationToken ct = default);
}

public interface ISecurityControlStore
{
    Task<List<SecurityControl>> ListAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(SecurityControl row, CancellationToken ct = default);
    Task UpdateAsync(SecurityControl row, CancellationToken ct = default);
}

public interface ISecurityIncidentStore
{
    Task<SecurityIncident?> GetAsync(Guid incidentId, CancellationToken ct = default);
    Task<List<SecurityIncident>> ListAsync(Guid orgId, string? status, int cap, CancellationToken ct = default);
    Task AddAsync(SecurityIncident row, CancellationToken ct = default);
    Task UpdateAsync(SecurityIncident row, CancellationToken ct = default);
}

public interface IPrivacyDataStore
{
    Task<List<PrivacyDataItem>> ListAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(PrivacyDataItem row, CancellationToken ct = default);
    Task UpdateAsync(PrivacyDataItem row, CancellationToken ct = default);
}

public interface IRetentionPolicyStore
{
    Task<List<RetentionPolicy>> ListAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(RetentionPolicy row, CancellationToken ct = default);
    Task UpdateAsync(RetentionPolicy row, CancellationToken ct = default);
}

public interface IDataRequestStore
{
    Task<DataRequest?> GetAsync(Guid requestId, CancellationToken ct = default);
    Task<List<DataRequest>> ListAsync(Guid orgId, string? status, int cap, CancellationToken ct = default);
    Task AddAsync(DataRequest row, CancellationToken ct = default);
    Task UpdateAsync(DataRequest row, CancellationToken ct = default);
}

public interface IInternalReviewStore
{
    Task<InternalReview?> GetAsync(Guid reviewId, CancellationToken ct = default);
    Task<List<InternalReview>> ListAsync(Guid orgId, string? status, int cap, CancellationToken ct = default);
    Task AddAsync(InternalReview row, CancellationToken ct = default);
    Task UpdateAsync(InternalReview row, CancellationToken ct = default);
}
