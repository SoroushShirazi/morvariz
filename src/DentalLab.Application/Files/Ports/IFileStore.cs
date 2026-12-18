// Application port (module-local contract lives under a Ports namespace).

using DentalLab.Domain.Common;

namespace DentalLab.Application.Files.Ports;

public interface IFileStore
{
    Task<Result<StoredFile>> StoreAsync(
        Stream content, string contentType, string suggestedName, Guid tenantId,
        CancellationToken cancellationToken = default);

    Task<Result<OpenedFile>> OpenReadAsync(
        string key, Guid tenantId, CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(
        string key, Guid tenantId, CancellationToken cancellationToken = default);
}
