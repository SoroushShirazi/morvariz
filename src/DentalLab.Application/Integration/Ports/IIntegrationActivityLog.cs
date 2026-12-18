// Port for out-of-band integration diagnostics. The write must run in its own DI
// scope (fresh DbContext/unit of work) so a diagnostic insert can never join,
// fail, or poison the caller's request transaction. Scope creation is a
// composition-root concern, so it lives behind this port (implemented in
// Infrastructure) instead of inside Application code.

namespace DentalLab.Application.Integration.Ports;

public interface IIntegrationActivityLog
{
    Task LogAsync(
        Guid orgId, Guid? partnerId, string kind, string? endpoint, string? method,
        string outcome, int? httpStatus, long? durationMs, string? errorCategory,
        string? correlationId, CancellationToken ct = default);
}
