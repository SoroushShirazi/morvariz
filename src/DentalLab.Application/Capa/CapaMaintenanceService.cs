// Module 08: idempotent CAPA maintenance sweep (overdue actions/escalation,
// containment review reminders, effectiveness due reminders and recurrence
// monitor review escalation). Runs synchronously via endpoint/job or tests.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Capa.Ports;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Capa;

public static class CapaJobTypes
{
    public const string MaintenanceScan = "capa.maintenance-scan";
}

public sealed class CapaMaintenanceService(
    ICapaStore store,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<CapaMaintenanceScanResult>> ScanAsync(
        Guid orgId, Guid actorMembershipId, CancellationToken ct = default)
    {
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null) return Result<CapaMaintenanceScanResult>.Fail(Errors.NotFound("organization", orgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result<CapaMaintenanceScanResult>.Fail(Errors.Forbidden("CAPA maintenance is skipped for a suspended organization."));
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var capas = await store.ListAllCapasAsync(orgId, ct);
        var capaById = capas.ToDictionary(c => c.CapaId);
        var actions = await store.ListAllActionsAsync(orgId, ct);
        var containments = await store.ListAllContainmentsAsync(orgId, ct);
        var plans = await store.ListAllEffectivenessPlansAsync(orgId, ct);
        var checks = await store.ListAllEffectivenessChecksAsync(orgId, ct);
        var monitors = await store.ListAllRecurrenceMonitorsAsync(orgId, ct);

        int overdueMarked = 0, escalations = 0, containmentReminders = 0, effectivenessReminders = 0, recurrenceReviews = 0;
        foreach (var action in actions)
        {
            if (!action.DueDate.HasValue || action.DueDate >= today) continue;
            if (action.Status is not (CapaActionStatuses.Approved or CapaActionStatuses.InProgress)) continue;
            var previous = action.Status;
            action.Status = CapaActionStatuses.Overdue;
            action.UpdatedAtUtc = now;
            await store.UpdateActionAsync(action, ct);
            await store.AddActionHistoryAsync(new CapaActionHistory
            {
                HistoryId = Guid.NewGuid(), OrgId = orgId, ActionId = action.ActionId,
                Action = "marked-overdue", ActorMembershipId = actorMembershipId, OccurredAtUtc = now,
                Reason = $"Due date {action.DueDate:yyyy-MM-dd} passed.", DetailsJson = previous.ToString()
            }, ct);
            overdueMarked++;
            var capa = capaById.GetValueOrDefault(action.CapaId);
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, orgId, action.OwnerMembershipId,
                NotificationEvents.CapaActionOverdue, "capa-action", action.ActionId, capa?.CaseId,
                actorMembershipId == Guid.Empty ? null : actorMembershipId,
                $"overdue:{action.ActionId}:{action.DueDate:yyyy-MM-dd}", ct, uow);
            await CapaSupport.NotifyPermissionAsync(notifications, memberships, orgId, "capa.manage",
                NotificationEvents.CapaActionOverdue, "capa-action", action.ActionId, capa?.CaseId,
                actorMembershipId == Guid.Empty ? null : actorMembershipId,
                $"overdue-escalation:{action.ActionId}:{action.DueDate:yyyy-MM-dd}", ct, uow);
            escalations++;
            await CapaSupport.PublishEventAsync(outbox, orgId, actorMembershipId, "capa.action.overdue",
                action.CapaId, capa?.Reference ?? string.Empty, capa?.Status, action.ActionId.ToString(), ct);
        }

        foreach (var containment in containments)
        {
            if (containment.Status is not (CapaContainmentStatuses.Approved or CapaContainmentStatuses.InProgress or CapaContainmentStatuses.Completed))
                continue;
            if (!containment.NextReviewDate.HasValue || containment.NextReviewDate > today) continue;
            var capa = capaById.GetValueOrDefault(containment.CapaId);
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, orgId, containment.OwnerMembershipId,
                NotificationEvents.CapaContainmentOverdue, "capa-containment", containment.ContainmentId,
                capa?.CaseId, actorMembershipId == Guid.Empty ? null : actorMembershipId,
                $"containment-review:{containment.ContainmentId}:{containment.NextReviewDate:yyyy-MM-dd}", ct, uow);
            await CapaSupport.NotifyPermissionAsync(notifications, memberships, orgId, "capa.containment.approve",
                NotificationEvents.CapaContainmentOverdue, "capa-containment", containment.ContainmentId,
                capa?.CaseId, actorMembershipId == Guid.Empty ? null : actorMembershipId,
                $"containment-review-approver:{containment.ContainmentId}:{containment.NextReviewDate:yyyy-MM-dd}", ct, uow);
            containmentReminders++;
            await CapaSupport.PublishEventAsync(outbox, orgId, actorMembershipId, "capa.containment.review-due",
                containment.CapaId, capa?.Reference ?? string.Empty, capa?.Status, containment.Reference, ct);
        }

        foreach (var plan in plans.Where(p => p.Status is CapaEffectivenessPlanStatuses.Approved or CapaEffectivenessPlanStatuses.Active))
        {
            if (plan.ObservationEndDate > today) continue;
            var latest = checks.Where(c => c.PlanId == plan.PlanId && c.ReviewedAtUtc.HasValue)
                .OrderByDescending(c => c.ReviewedAtUtc).FirstOrDefault();
            if (latest is not null && latest.Result == CapaEffectivenessResults.Effective) continue;
            var capa = capaById.GetValueOrDefault(plan.CapaId);
            var recipient = plan.VerifierMembershipId ?? capa?.OwnerMembershipId ?? Guid.Empty;
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, orgId, recipient,
                NotificationEvents.CapaEffectivenessDue, "capa-effectiveness-plan", plan.PlanId, capa?.CaseId,
                actorMembershipId == Guid.Empty ? null : actorMembershipId,
                $"effectiveness-due:{plan.PlanId}:{plan.ObservationEndDate:yyyy-MM-dd}", ct, uow);
            effectivenessReminders++;
            await CapaSupport.PublishEventAsync(outbox, orgId, actorMembershipId, "capa.effectiveness.due",
                plan.CapaId, capa?.Reference ?? string.Empty, capa?.Status, plan.PlanId.ToString(), ct);
        }

        foreach (var monitor in monitors.Where(m => m.Status == CapaRecurrenceMonitorStatuses.Active && m.EndDate <= today))
        {
            monitor.Status = CapaRecurrenceMonitorStatuses.Escalated;
            monitor.LastCheckedAtUtc = now;
            monitor.LastCheckSummary = "Observation period ended; review recurrence evidence and close or extend the monitor.";
            monitor.UpdatedAtUtc = now;
            await store.UpdateRecurrenceMonitorAsync(monitor, ct);
            var capa = capaById.GetValueOrDefault(monitor.CapaId);
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, orgId, monitor.OwnerMembershipId,
                NotificationEvents.CapaRecurrenceReviewDue, "capa-recurrence-monitor", monitor.MonitorId,
                capa?.CaseId, actorMembershipId == Guid.Empty ? null : actorMembershipId,
                $"recurrence-due:{monitor.MonitorId}:{monitor.EndDate:yyyy-MM-dd}", ct, uow);
            recurrenceReviews++;
            await CapaSupport.PublishEventAsync(outbox, orgId, actorMembershipId, "capa.recurrence.review-due",
                monitor.CapaId, capa?.Reference ?? string.Empty, capa?.Status, monitor.MonitorId.ToString(), ct);
        }

        await uow.SaveChangesAsync(ct);
        if (overdueMarked + containmentReminders + effectivenessReminders + recurrenceReviews > 0)
            await audit.WriteAsync(orgId, "membership", actorMembershipId.ToString(), "capa.maintenance.scanned",
                "capa-maintenance", orgId.ToString(), "success",
                detail: $"overdueActions={overdueMarked};containmentReminders={containmentReminders};effectivenessReminders={effectivenessReminders};recurrenceReviews={recurrenceReviews}",
                ct: ct);
        return Result<CapaMaintenanceScanResult>.Ok(new CapaMaintenanceScanResult(
            now, overdueMarked, escalations, containmentReminders, effectivenessReminders,
            recurrenceReviews, 0));
    }
}
