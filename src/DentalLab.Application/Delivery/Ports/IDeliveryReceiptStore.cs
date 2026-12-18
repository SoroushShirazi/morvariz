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

public interface IDeliveryReceiptStore
{
    /// <summary>True when inserted; false for a duplicate provider event.</summary>
    Task<bool> TryAddAsync(DeliveryReceiptRecord receipt, CancellationToken ct = default);
}
