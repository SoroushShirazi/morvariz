// Module 06: idempotent maintenance sweep for time-dependent workforce state:
// certification/competency expiry, configurable expiry warnings, development
// reminders, coverage risk notifications and Module 05 revalidation markers.
// Runs synchronously in tests or via the durable workforce.maintenance-scan job.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class WorkforceMaintenanceService(
    IWorkforceManagementStore store,
    IWorkforceSchedulePort schedule,
    WorkforceRosterLoader loader,
    WorkforceRevalidationService revalidation,
    WorkforceIntelligenceService intelligence,
    NotificationService notifications,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IClock clock)
{
    private async Task<(WorkforceSettings Settings, IReadOnlyList<int> WarningDays, string Tz, DateOnly Today)>
        ContextAsync(Guid orgId, CancellationToken ct)
    {
        var s = await store.GetSettingsAsync(orgId, ct) ?? new WorkforceSettings { OrgId = orgId, UpdatedAtUtc = clock.UtcNow };
        var tz = await WorkforceSupport.OrgTimeZoneAsync(orgs, orgId, ct);
        DateOnly today;
        try { today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(tz)).DateTime); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        { today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime); }
        return (s, s.WarningDays(), tz, today);
    }

    private static int WarningThreshold(IReadOnlyList<int> warningDays, int daysToExpiry)
    {
        if (daysToExpiry < 0) return -1;
        var candidates = warningDays.Where(d => daysToExpiry <= d).ToList();
        if (candidates.Count > 0) return candidates.Min();
        return daysToExpiry == 0 && warningDays.Count > 0 ? 0 : -1;
    }

    public async Task<Result<WorkforceExpiryScanResult>> ScanAsync(
        Guid orgId, Guid actorMembershipId, CancellationToken ct = default)
    {
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null) return Result<WorkforceExpiryScanResult>.Fail(Errors.NotFound("organization", orgId.ToString()));
        var (settings, warningDays, tz, today) = await ContextAsync(orgId, ct);
        var now = clock.UtcNow;
        var roster = await loader.LoadRosterAsync(orgId, ct);
        var identities = roster.Members.ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var affectedMembers = new HashSet<Guid>();
        var certExpired = 0;
        var warningsSent = 0;
        var milestonesDue = 0;
        var plansOverdue = 0;
        var compExpired = 0;
        var pendingNotifications = new List<(Guid UserId, string EventType, string ResourceType, Guid ResourceId, string Suffix)>();

        // ---- Certifications ----
        foreach (var cert in roster.Certifications.Where(c => c.Status == CertificationStatuses.Verified))
        {
            if (cert.MembershipId == Guid.Empty) continue;
            if (cert.ExpiryDate is not { } expiry) continue;
            var days = expiry.DayNumber - today.DayNumber;
            if (days < 0)
            {
                var prev = cert.Status;
                cert.Status = CertificationStatuses.Expired;
                cert.UpdatedAtUtc = now;
                await store.UpdateTechnicianCertificationAsync(cert, ct);
                await store.AddCertificationHistoryAsync(new CertificationStateHistory
                {
                    HistoryId = Guid.NewGuid(), OrgId = orgId, CertificationId = cert.CertificationId,
                    PreviousStatus = prev, NewStatus = CertificationStatuses.Expired,
                    ActorMembershipId = actorMembershipId, Note = "Expired by maintenance sweep (time-dependent validity).",
                    OccurredAtUtc = now
                }, ct);
                certExpired++;
                affectedMembers.Add(cert.MembershipId);
                var member = roster.Members.FirstOrDefault(m => m.MembershipId == cert.MembershipId);
                if (member is not null)
                    pendingNotifications.Add((member.UserId, NotificationEvents.WorkforceCertificationExpired,
                        "certification", cert.CertificationId, $"{cert.CertificationId:N}:expired"));
            }
            else
            {
                var threshold = WarningThreshold(warningDays, days);
                if (threshold >= 0)
                {
                    // Idempotent per threshold: each configured interval warns once as it is reached.
                    var member = roster.Members.FirstOrDefault(m => m.MembershipId == cert.MembershipId);
                    if (member is not null)
                    {
                        pendingNotifications.Add((member.UserId, NotificationEvents.WorkforceCertificationExpiring,
                            "certification", cert.CertificationId, $"{cert.CertificationId:N}:warn:{threshold}"));
                        warningsSent++;
                    }
                }
            }
        }

        // ---- Competencies expiring (time-dependent) ----
        foreach (var ms in roster.MemberSkills.Where(s => CompetencyStatuses.IsVerifiedState(s.Status)
                     && s.ExpiresAtUtc is { } e && e <= now))
        {
            var tracked = await store.GetMemberSkillAsync(orgId, ms.MembershipId, ms.SkillId, ct);
            if (tracked is null || !CompetencyStatuses.IsVerifiedState(tracked.Status)) continue;
            var prev = tracked.Status;
            tracked.Status = CompetencyStatuses.Expired;
            tracked.UpdatedAtUtc = now;
            await store.UpdateMemberSkillAsync(tracked, ct);
            await store.AddCompetencyHistoryAsync(new CompetencyStateHistory
            {
                HistoryId = Guid.NewGuid(), OrgId = orgId, MembershipId = tracked.MembershipId,
                SkillId = tracked.SkillId, PreviousStatus = prev, NewStatus = CompetencyStatuses.Expired,
                PreviousLevelOrdinal = tracked.VerifiedLevelOrdinal, NewLevelOrdinal = tracked.VerifiedLevelOrdinal,
                ActorMembershipId = actorMembershipId, Reason = "Expired by maintenance sweep (time-dependent validity).",
                OccurredAtUtc = now
            }, ct);
            compExpired++;
            affectedMembers.Add(tracked.MembershipId);
            var member = roster.Members.FirstOrDefault(m => m.MembershipId == tracked.MembershipId);
            if (member is not null)
                pendingNotifications.Add((member.UserId, NotificationEvents.WorkforceCompetencyExpired,
                    "competency", tracked.MembershipId, $"{tracked.SkillId:N}:expired:{tracked.ExpiresAtUtc:O}"));
        }

        // ---- Development reminders ----
        var plans = await store.ListDevelopmentPlansAsync(orgId, null, ct);
        var activePlans = plans.Where(p => p.Status is DevelopmentPlanStatuses.Planned or DevelopmentPlanStatuses.InProgress
            or DevelopmentPlanStatuses.OnHold or DevelopmentPlanStatuses.AwaitingAssessment).ToList();
        var activePlanIds = activePlans.Select(p => p.PlanId).ToHashSet();
        var milestones = (await store.ListMilestonesAsync(orgId, null, ct))
            .Where(m => activePlanIds.Contains(m.PlanId) && m.Status != DevelopmentMilestoneStatuses.Completed
                && m.DueDate is { } d && d <= today.AddDays(7)).ToList();
        foreach (var m in milestones)
        {
            var plan = activePlans.First(p => p.PlanId == m.PlanId);
            var recipients = new List<Guid> { plan.MembershipId };
            if (plan.MentorMembershipId.HasValue) recipients.Add(plan.MentorMembershipId.Value);
            if (plan.SupervisorMembershipId.HasValue) recipients.Add(plan.SupervisorMembershipId.Value);
            foreach (var rid in recipients.Distinct())
            {
                var rm = roster.Members.FirstOrDefault(x => x.MembershipId == rid);
                if (rm is null) continue;
                var overdue = m.DueDate is { } d && d < today;
                pendingNotifications.Add((rm.UserId, NotificationEvents.WorkforceDevelopmentMilestoneDue,
                    "development-plan", plan.PlanId, $"{m.MilestoneId:N}:{(overdue ? "overdue" : "due")}:{m.DueDate:yyyy-MM-dd}"));
            }
            milestonesDue++;
        }
        foreach (var p in activePlans.Where(p => p.TargetCompletionDate is { } d && d < today))
        {
            var recipients = new List<Guid> { p.MembershipId };
            if (p.MentorMembershipId.HasValue) recipients.Add(p.MentorMembershipId.Value);
            if (p.SupervisorMembershipId.HasValue) recipients.Add(p.SupervisorMembershipId.Value);
            foreach (var rid in recipients.Distinct())
            {
                var rm = roster.Members.FirstOrDefault(x => x.MembershipId == rid);
                if (rm is null) continue;
                pendingNotifications.Add((rm.UserId, NotificationEvents.WorkforceDevelopmentPlanOverdue,
                    "development-plan", p.PlanId, $"{p.PlanId:N}:overdue:{p.TargetCompletionDate:yyyy-MM-dd}"));
            }
            plansOverdue++;
        }

        await store.SaveChangesAsync(ct);

        // ---- Revalidation markers for expired certs/competencies ----
        var revalidationsCreated = 0;
        foreach (var memberId in affectedMembers)
        {
            try
            {
                var outcome = await revalidation.RevalidateForMembershipAsync(orgId, actorMembershipId, memberId,
                    "maintenance-expiry", "A qualification/certification expired during the maintenance sweep.", ct);
                if (outcome.IsSuccess) revalidationsCreated += outcome.Value;
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { /* non-blocking review marker */ }
        }

        // ---- Notifications (best effort, idempotent dedupe keys) ----
        var managerUsers = (await store.ListUserIdsForPermissionAsync(orgId, "workforce.manage", ct))
            .Concat(await store.ListUserIdsForPermissionAsync(orgId, "workforce.verify", ct))
            .Distinct().ToList();
        foreach (var n in pendingNotifications)
        {
            var suffix = n.Suffix;
            if (n.UserId == Guid.Empty) continue;
            await WorkforceSupport.SafeNotifyAsync(store, notifications, orgId, [n.UserId], n.EventType,
                "workforce", n.ResourceType, n.ResourceId, actorMembershipId, suffix, ct);
            if (n.EventType is NotificationEvents.WorkforceCertificationExpiring or NotificationEvents.WorkforceCertificationExpired)
            {
                foreach (var managerUserId in managerUsers.Take(50))
                    await WorkforceSupport.SafeNotifyAsync(store, notifications, orgId, [managerUserId], n.EventType,
                        "workforce", n.ResourceType, n.ResourceId, actorMembershipId, suffix + ":mgr", ct);
            }
        }

        // ---- Coverage risk notification (daily idempotent summary) ----
        try
        {
            var sysCtx = new MembershipContext(Guid.Empty, actorMembershipId == Guid.Empty ? Guid.NewGuid() : actorMembershipId,
                orgId, null, true, ["workforce.read", "workforce.manage"], 1);
            var coverage = await intelligence.GetCoverageAsync(sysCtx, null, now, now.AddDays(7), ct);
            if (coverage.IsSuccess && coverage.Value.OverallRisk != CoverageRisks.AdequateCoverage)
            {
                var suffix = $"coverage:{today:yyyy-MM-dd}:{coverage.Value.OverallRisk}:{coverage.Value.Gaps.Count}";
                await WorkforceSupport.SafeNotifyAsync(store, notifications, orgId, managerUsers,
                    NotificationEvents.WorkforceCoverageRisk, "workforce", "workforce-coverage", null,
                    actorMembershipId, suffix, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { /* coverage notification is best effort */ }

        var result = new WorkforceExpiryScanResult(certExpired, warningsSent, milestonesDue, plansOverdue,
            revalidationsCreated, 0, WorkforceSupport.Iso(now), compExpired);
        await WorkforceSupport.AuditAsync(audit, orgId, actorMembershipId == Guid.Empty ? orgId : actorMembershipId,
            "workforce.maintenance.scanned", "workforce-maintenance", orgId, "success",
            $"certExpired={certExpired};compExpired={compExpired};warnings={warningsSent};milestones={milestonesDue};plansOverdue={plansOverdue};revalidations={revalidationsCreated};tz={tz}", ct);
        return Result<WorkforceExpiryScanResult>.Ok(result);
    }
}
