// M03 foundation: production clock + shared diagnostics (ActivitySource/Meter consumed by OTel).

using System.Diagnostics;
using System.Diagnostics.Metrics;
using DentalLab.Domain.Common;

namespace DentalLab.Infrastructure.Diagnostics;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public static class DentalLabDiagnostics
{
    public static readonly ActivitySource ActivitySource = new("DentalLab");
    public static readonly Meter Meter = new("DentalLab");

    public static readonly Counter<long> OutboxDispatched = Meter.CreateCounter<long>("dentalab.outbox.dispatched");
    public static readonly Counter<long> OutboxDeadLettered = Meter.CreateCounter<long>("dentalab.outbox.deadlettered");
    public static readonly Counter<long> JobsExecuted = Meter.CreateCounter<long>("dentalab.jobs.executed");
    public static readonly Counter<long> JobsFailed = Meter.CreateCounter<long>("dentalab.jobs.failed");
    public static readonly Counter<long> JobsDeadLettered = Meter.CreateCounter<long>("dentalab.jobs.deadlettered");

    // Delivery lifecycle (channel/template/provider/outcome tags; never PII).
    public static readonly Counter<long> DeliveryEnqueued = Meter.CreateCounter<long>("dentalab.delivery.enqueued");
    public static readonly Counter<long> DeliverySent = Meter.CreateCounter<long>("dentalab.delivery.sent");
    public static readonly Counter<long> DeliveryFailed = Meter.CreateCounter<long>("dentalab.delivery.failed");
    public static readonly Counter<long> DeliveryExpired = Meter.CreateCounter<long>("dentalab.delivery.expired");
    public static readonly Counter<long> DeliverySuppressed = Meter.CreateCounter<long>("dentalab.delivery.suppressed");
    public static readonly Counter<long> DeliveryReceipts = Meter.CreateCounter<long>("dentalab.delivery.receipts");
    public static readonly Histogram<double> DeliverySendDuration =
        Meter.CreateHistogram<double>("dentalab.delivery.send.duration", unit: "s");
}
