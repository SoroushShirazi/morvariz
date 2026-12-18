// Module 06: safe, read-only workforce context for staff Case 360. Only the
// assigned technician's display name, job title, task-relevant verified skills,
// current assignment/planning status and an eligibility explanation are exposed.
// Clinic portal views never receive this context.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Scheduling;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class CaseWorkforceContextProvider(
    IWorkforceManagementStore store,
    IWorkforceSchedulePort schedule,
    WorkforceRosterLoader loader,
    IClock clock) : ICaseWorkforceContextProvider
{
    public async Task<IReadOnlyDictionary<Guid, CaseWorkforceAssignmentContext>> LoadForCaseAsync(
        Guid orgId, IReadOnlyCollection<Guid> taskIds, CancellationToken ct = default)
    {
        var result = new Dictionary<Guid, CaseWorkforceAssignmentContext>();
        if (taskIds.Count == 0) return result;
        var idSet = taskIds.ToHashSet();
        var roster = await loader.LoadRosterAsync(orgId, ct);
        var requirements = await loader.LoadRequirementModelsAsync(orgId, ct);
        var skills = (await store.ListSkillsAsync(orgId, ct)).ToDictionary(s => s.SkillId, s => s.Name);
        var allFacts = await store.ListTaskFactsAsync(orgId, null, null, null, null, ct);
        var facts = allFacts.Where(f => idSet.Contains(f.TaskId)).GroupBy(f => f.TaskId)
            .ToDictionary(g => g.Key, g => g.First());
        var runs = await schedule.ListRunsForRevalidationAsync(orgId, ct);
        var publishedAllocs = runs.Where(r => r.Status == OptimizationRunStatuses.Published)
            .SelectMany(r => r.Allocations).Where(a => idSet.Contains(a.TaskId)).ToList();
        var now = clock.UtcNow;
        var memberById = roster.Members.ToDictionary(m => m.MembershipId);
        foreach (var taskId in taskIds)
        {
            if (!facts.TryGetValue(taskId, out var task) || task.AssignedMembershipId is not { } memberId) continue;
            if (!memberById.TryGetValue(memberId, out var member)) continue;
            roster.Profiles.TryGetValue(memberId, out var profile);
            var profileFacts = loader.BuildProfile(roster, member, [], now);
            var context = new EligibilityContext(
                OperationKey: task.OperationKey, OperationName: task.OperationName,
                WorkcellId: task.RequiredWorkcellId, EquipmentId: task.RequiredEquipmentId,
                RequiredOperation: task.OperationName ?? task.OperationKey,
                LegacyRequiredSkillIds: task.RequiredSkillId is { } rsid ? [rsid] : null,
                TaskId: task.TaskId);
            var evaluation = WorkforceEligibilityEngine.Evaluate(profileFacts, requirements, context, now);
            var relevantSkillIds = requirements
                .Where(r => WorkforceEligibilityEngine.RequirementApplies(r, context))
                .SelectMany(r => r.Skills.Select(s => s.SkillId))
                .Concat(task.RequiredSkillId.HasValue ? [task.RequiredSkillId.Value] : [])
                .Distinct().ToList();
            var verifiedRelevant = profileFacts.Skills
                .Where(s => relevantSkillIds.Contains(s.SkillId)
                    && CompetencyStatuses.IsVerifiedState(s.Status)
                    && (s.EffectiveFromUtc is null || s.EffectiveFromUtc <= now)
                    && (s.ExpiresAtUtc is null || s.ExpiresAtUtc > now))
                .Select(s => skills.GetValueOrDefault(s.SkillId)).Where(n => n is not null)
                .Select(n => n!).Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Take(6).ToList();
            var allocation = publishedAllocs.Where(a => a.TaskId == taskId && a.TechnicianMembershipId == memberId)
                .OrderByDescending(a => a.PublishedAtOrStart()).FirstOrDefault()
                ?? publishedAllocs.Where(a => a.TaskId == taskId).OrderByDescending(a => a.StartUtc).FirstOrDefault();
            var summary = evaluation.Decision is EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions
                ? "Verified qualifications and assignment checks passed."
                : evaluation.Summary + (evaluation.Reasons.Count > 0
                    ? " " + string.Join(" ", evaluation.Reasons.Select(r => r.Message).Distinct().Take(2))
                    : "");
            result[taskId] = new CaseWorkforceAssignmentContext(
                taskId, memberId, member.DisplayName, profile?.JobTitle, verifiedRelevant,
                task.Status, task.OperationName ?? (task.RequiredSkillId is { } sid ? skills.GetValueOrDefault(sid) : null),
                allocation?.StartUtc, allocation?.EndUtc, allocation?.WorkcellName, summary);
        }
        return result;
    }
}

internal static class WorkforceRunAllocationExtensions
{
    public static DateTimeOffset PublishedAtOrStart(this WorkforceRunAllocationRow a) => a.StartUtc;
}
