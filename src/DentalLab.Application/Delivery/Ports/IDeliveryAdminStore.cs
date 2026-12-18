// Application port (module-local contract lives under a Ports namespace).

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Saas;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Delivery.Ports;

public interface IDeliveryAdminStore
{
    Task<IReadOnlyList<DeliveryAdminRow>> ListAsync(
        DeliveryAdminFilter filter, CancellationToken ct = default);
    Task<DeliveryAdminSummary> SummaryAsync(Guid? tenantId, CancellationToken ct = default);
    /// <summary>Cancels only a Queued message; the job row is closed and its
    /// secret payload is redacted. Any other state is a conflict.</summary>
    Task<Result<DeliveryMessageSnapshot>> CancelAsync(
        Guid messageId, CancellationToken ct = default);
    Task<bool> RemoveSuppressionAsync(
        DeliveryChannel channel, string recipientHash, CancellationToken ct = default);
}
