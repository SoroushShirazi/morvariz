// Batch86: integration ports (Application owns the seams, Infrastructure implements them).

using DentalLab.Domain.Integration;

namespace DentalLab.Application.Integration.Ports;

public interface IExternalSystemStore
{
    Task<ExternalSystem?> GetAsync(Guid connectorId, CancellationToken ct = default);
    Task<ExternalSystem?> GetByNameAsync(Guid orgId, string name, CancellationToken ct = default);
    Task<List<ExternalSystem>> SearchAsync(Guid orgId, string? query, ExternalSystemCategory? category,
        ConnectorStatus? status, int cap, CancellationToken ct = default);
    Task AddAsync(ExternalSystem system, CancellationToken ct = default);
    Task UpdateAsync(ExternalSystem system, CancellationToken ct = default);
}

public interface IExchangePackageStore
{
    Task<ExchangePackage?> GetAsync(Guid packageId, CancellationToken ct = default);
    Task<List<ExchangePackage>> ListForCaseAsync(Guid orgId, Guid caseId, int cap, CancellationToken ct = default);
    Task<List<ExchangePackage>> ListRecentAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(ExchangePackage package, CancellationToken ct = default);
}

public interface IIntegrationJobStore
{
    Task<IntegrationJob?> GetAsync(Guid jobId, CancellationToken ct = default);
    Task<IntegrationJob?> GetByKeyAsync(Guid orgId, string idempotencyKey, CancellationToken ct = default);
    Task<List<IntegrationJob>> ListForConnectorAsync(Guid orgId, Guid connectorId, int cap, CancellationToken ct = default);
    Task<List<IntegrationJob>> ListRecentAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(IntegrationJob job, CancellationToken ct = default);
    Task UpdateAsync(IntegrationJob job, CancellationToken ct = default);
}
