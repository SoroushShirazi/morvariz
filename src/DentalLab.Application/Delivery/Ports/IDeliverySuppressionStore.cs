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

public interface IDeliverySuppressionStore
{
    Task<bool> IsSuppressedAsync(
        DeliveryChannel channel, string recipientHash, DateTimeOffset now,
        CancellationToken ct = default);

    Task AddAsync(
        Guid tenantId, DeliveryChannel channel, string recipientHash,
        string reasonCode, DateTimeOffset? expiresAtUtc,
        CancellationToken ct = default);

    Task<bool> RemoveAsync(
        DeliveryChannel channel, string recipientHash, CancellationToken ct = default);

    Task<(bool Found, Guid TenantId, string ReasonCode)> FindAsync(
        DeliveryChannel channel, string recipientHash, CancellationToken ct = default);
}
