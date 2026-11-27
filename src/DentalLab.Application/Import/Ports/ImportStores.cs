// G44: import store seams (Application owns, Infrastructure implements).

using DentalLab.Domain.Import;

namespace DentalLab.Application.Import.Ports;

public sealed record ImportJobPage(IReadOnlyList<ImportJob> Items, int Total);

public interface IImportJobStore
{
    Task<ImportJob?> GetAsync(Guid jobId, CancellationToken ct = default);
    Task<ImportJobPage> ListAsync(Guid orgId, int page, int pageSize, CancellationToken ct = default);
    Task AddAsync(ImportJob job, CancellationToken ct = default);
    Task UpdateAsync(ImportJob job, CancellationToken ct = default);
}
