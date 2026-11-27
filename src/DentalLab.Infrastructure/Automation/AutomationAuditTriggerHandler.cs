// Phase 28: audit-stream trigger bridge. The existing outbox/AuditRecorded
// event is the real domain-event source; no second event bus is introduced.

using DentalLab.Application.Audit;
using DentalLab.Application.Automation;
using DentalLab.Application.Events;

namespace DentalLab.Infrastructure.Automation;

public sealed class AutomationAuditTriggerHandler(AutomationRuntimeService runtime)
    : IIntegrationEventHandler<AuditRecorded>
{
    public Task HandleAsync(AuditRecorded @event, CancellationToken cancellationToken) =>
        runtime.HandleAuditEventAsync(@event, cancellationToken);
}
