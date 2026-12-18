// Module 06: detects active/proposed production allocations affected by a
// qualification, certification, status, workcenter or availability change.
// It only marks the schedule for review — the active published schedule is
// never silently rewritten; replacement still flows through Module 05 review.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Notifications;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class WorkforceRevalidationService(
    IWorkforceManagementStore store,
    IWorkforceSchedulePort schedule,
    WorkforceRosterLoader loader,
    NotificationService notifications,
    IAuditWriter audit,
    IClock clock)
{
    public async Task<Result<int>> RevalidateForMembershipAsync(
        Guid orgId, Guid actorMembershipId, Guid membershipId, string triggerEvent, string reason,
        CancellationToken ct = default)
    {
        var roster = await loader.LoadRosterAsync(orgId, ct);
        if (roster.Members.All(m => m.MembershipId != membershipId))
            return Result<int>.Fail(Errors.NotFound("technician", membershipId.ToString()));
        var requirements = await loader.LoadRequirementModelsAsync(orgId, ct);
        var runs = await schedule.ListRunsForRevalidationAsync(orgId, ct);
        var relevant = runs
            .Select(run => new
            {
                Run = run,
                Allocations = run.Allocations.Where(a => a.TechnicianMembershipId == membershipId).ToList()
            })
            .Where(x => x.Allocations.Count > 0).ToList();
        if (relevant.Count == 0) return Result<int>.Ok(0);

        var minStart = relevant.SelectMany(r => r.Allocations).Min(a => a.StartUtc);
        var maxEnd = relevant.SelectMany(r => r.Allocations).Max(a => a.EndUtc);
        var unavail = await loader.LoadUnavailableByMemberAsync(orgId, [membershipId], minStart, maxEnd, ct);
        var profile = loader.BuildProfile(roster, roster.Members.First(m => m.MembershipId == membershipId),
            unavail.GetValueOrDefault(membershipId) ?? [], clock.UtcNow);
        var facts = (await store.ListTaskFactsAsync(orgId, null, null, null, null, ct))
            .GroupBy(t => t.TaskId).ToDictionary(g => g.Key, g => g.First());
        var existing = await store.ListRevalidationsAsync(orgId, null, null, null, 500, ct);
        var openKeys = existing.Where(r => r.Status is RevalidationStatuses.Open or RevalidationStatuses.Acknowledged)
            .Select(r => (r.RunId, r.TaskId, r.MembershipId)).ToHashSet();
        var created = new List<WorkforceScheduleRevalidation>();
        var now = clock.UtcNow;
        var truncatedTrigger = triggerEvent.Length > 64 ? triggerEvent[..64] : triggerEvent;
        foreach (var item in relevant)
        {
            foreach (var alloc in item.Allocations)
            {
                if (openKeys.Contains((item.Run.RunId, alloc.TaskId, membershipId))) continue;
                if (facts.TryGetValue(alloc.TaskId, out var fact)
                    && fact.Status is "Completed" or "Cancelled") continue;
                var context = new EligibilityContext(
                    OperationKey: alloc.OperationKey,
                    OperationName: alloc.OperationName,
                    WorkcellId: alloc.WorkcellId,
                    EquipmentId: alloc.EquipmentId,
                    RequiredOperation: alloc.OperationName ?? alloc.OperationKey,
                    LegacyRequiredSkillIds: fact?.RequiredSkillId is { } rsid ? [rsid] : null,
                    WindowStartUtc: alloc.StartUtc,
                    WindowEndUtc: alloc.EndUtc,
                    EvaluationDate: DateOnly.FromDateTime(alloc.StartUtc.UtcDateTime));
                var evaluation = WorkforceEligibilityEngine.Evaluate(profile, requirements, context, now);
                if (evaluation.Decision is EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions)
                    continue;
                var codes = string.Join(",", evaluation.Reasons.Select(r => r.Code).Distinct().OrderBy(x => x));
                var detail = $"Allocation for task '{alloc.TaskTitle}' ({alloc.StartUtc:O}-{alloc.EndUtc:O}) requires review: "
                    + $"{reason} | {evaluation.Summary} ({codes})";
                if (detail.Length > 1000) detail = detail[..1000];
                var row = new WorkforceScheduleRevalidation
                {
                    RevalidationId = Guid.NewGuid(), OrgId = orgId, RunId = item.Run.RunId,
                    TaskId = alloc.TaskId, MembershipId = membershipId,
                    TriggerEvent = truncatedTrigger, Reason = detail, Status = RevalidationStatuses.Open,
                    DetectedAtUtc = now
                };
                await store.AddRevalidationAsync(row, ct);
                created.Add(row);
                openKeys.Add((item.Run.RunId, alloc.TaskId, membershipId));
            }
        }
        if (created.Count == 0) return Result<int>.Ok(0);
        await store.SaveChangesAsync(ct);
        foreach (var row in created)
        {
            await WorkforceSupport.AuditAsync(audit, orgId, actorMembershipId,
                "workforce.schedule-revalidation.created", "optimization-run", row.RunId ?? Guid.Empty,
                "success", $"revalidation={row.RevalidationId};task={row.TaskId};trigger={row.TriggerEvent}", ct);
        }
        var managers = await store.ListUserIdsForPermissionAsync(orgId, "workforce.manage", ct);
        var schedulerOwners = await store.ListUserIdsForPermissionAsync(orgId, "scheduling.manage", ct);
        foreach (var row in created)
        {
            await WorkforceSupport.SafeNotifyAsync(store, notifications, orgId,
                managers.Concat(schedulerOwners).Distinct(), NotificationEvents.WorkforceScheduleRevalidationRequired,
                "workforce", "optimization-run", row.RunId, actorMembershipId, row.RevalidationId.ToString("N"), ct);
        }
        return Result<int>.Ok(created.Count);
    }

    public async Task<Result<IReadOnlyList<WorkforceRevalidationView>>> ListAsync(
        MembershipContext ctx, string? status = null, Guid? membershipId = null, Guid? runId = null,
        CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.read")) return Result<IReadOnlyList<WorkforceRevalidationView>>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) && !RevalidationStatuses.IsKnown(status))
            return Result<IReadOnlyList<WorkforceRevalidationView>>.Fail(Errors.Validation("Unknown revalidation status."));
        var rows = await store.ListRevalidationsAsync(ctx.OrgId, status, membershipId, runId, 200, ct);
        var identities = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var names = new Dictionary<Guid, string>();
        foreach (var name in rows.Where(r => r.ResolvedByMembershipId.HasValue))
        {
            if (names.ContainsKey(name.ResolvedByMembershipId!.Value)) continue;
            var member = await store.GetMemberIdentityAsync(ctx.OrgId, name.ResolvedByMembershipId.Value, ct);
            if (member is not null) names[member.MembershipId] = member.DisplayName;
        }
        return Result<IReadOnlyList<WorkforceRevalidationView>>.Ok(rows.Select(r => ToView(r, identities, names)).ToList());
    }

    public async Task<Result<WorkforceRevalidationView>> ResolveAsync(
        MembershipContext ctx, Guid revalidationId, WorkforceRevalidationResolveInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.manage"))
            return Result<WorkforceRevalidationView>.Fail(Errors.Forbidden());
        var row = await store.GetRevalidationAsync(ctx.OrgId, revalidationId, ct);
        if (row is null) return Result<WorkforceRevalidationView>.Fail(Errors.NotFound("schedule-revalidation", revalidationId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<WorkforceRevalidationView>.Fail(Errors.Conflict("Revalidation marker changed concurrently; reload and retry."));
        var status = (input.Status ?? string.Empty).Trim();
        if (status is not (RevalidationStatuses.Acknowledged or RevalidationStatuses.Resolved))
            return Result<WorkforceRevalidationView>.Fail(Errors.Validation("Status must be Acknowledged or Resolved."));
        if (status == RevalidationStatuses.Resolved && string.IsNullOrWhiteSpace(input.Note))
            return Result<WorkforceRevalidationView>.Fail(Errors.Validation("Resolving a revalidation marker requires a note."));
        var previous = row.Status;
        row.Status = status;
        row.ResolvedByMembershipId = ctx.MembershipId;
        row.ResolutionNote = WorkforceSupport.BlankToNull(input.Note);
        if (status == RevalidationStatuses.Resolved) row.ResolvedAtUtc = clock.UtcNow;
        await store.UpdateRevalidationAsync(row, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.schedule-revalidation.resolved",
            "optimization-run", row.RunId ?? Guid.Empty, "success",
            $"revalidation={row.RevalidationId};{previous}->{status};{row.ResolutionNote}", ct);
        var identities = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var resolvedMember = await store.GetMemberIdentityAsync(ctx.OrgId, ctx.MembershipId, ct);
        var names = resolvedMember is null ? [] : new Dictionary<Guid, string> { [ctx.MembershipId] = resolvedMember.DisplayName };
        return Result<WorkforceRevalidationView>.Ok(ToView(row, identities, names));
    }

    private static WorkforceRevalidationView ToView(
        WorkforceScheduleRevalidation r, Dictionary<Guid, string> identities, Dictionary<Guid, string> resolvedNames) => new(
        r.RevalidationId, r.RunId, r.TaskId, r.MembershipId, identities.GetValueOrDefault(r.MembershipId, "?"),
        r.TriggerEvent, r.Reason, r.Status, WorkforceSupport.Iso(r.DetectedAtUtc),
        r.ResolvedAtUtc.HasValue ? WorkforceSupport.Iso(r.ResolvedAtUtc) : null,
        r.ResolvedByMembershipId,
        r.ResolvedByMembershipId is { } rid ? resolvedNames.GetValueOrDefault(rid) : null,
        r.ResolutionNote, RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty);
}
