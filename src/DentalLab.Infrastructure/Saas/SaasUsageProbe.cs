// Batch96: usage-probe adapter — delegates to the existing ops store so
// file-storage accounting is never duplicated.

using DentalLab.Application.Ops.Ports;
using DentalLab.Application.Saas;

namespace DentalLab.Infrastructure.Saas;

public sealed class SaasUsageProbe(IOpsStore ops) : IUsageProbe
{
    public async Task<(long UsedBytes, int FileCount)> StorageAsync(Guid orgId, CancellationToken ct = default)
    {
        var state = await ops.GetStorageStateAsync(orgId, ct);
        return (state.UsedBytes, state.FileCount);
    }
}
