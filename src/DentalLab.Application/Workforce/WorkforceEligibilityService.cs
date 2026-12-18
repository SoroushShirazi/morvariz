// Module 06: eligibility API + production assignment gate + assignment history
// recording. Module 05 will also consume the same ITechnicianQualificationProvider.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class WorkforceEligibilityService(
    IWorkforceManagementStore store,
    ITechnicianQualificationProvider provider,
    IOrganizationStore orgs,
    IClock clock)
{
    public async Task<Result<EligibilityEvaluationView>> EvaluateAsync(
        MembershipContext ctx, EligibilityCheckInput input, CancellationToken ct = default)
    {
        if (input.MembershipId == Guid.Empty)
            return Result<EligibilityEvaluationView>.Fail(Errors.Validation("MembershipId is required."));
        if (ctx.MembershipId != input.MembershipId && !ctx.Has("workforce.read"))
            return Result<EligibilityEvaluationView>.Fail(Errors.Forbidden());
        var member = await store.GetMemberIdentityAsync(ctx.OrgId, input.MembershipId, ct);
        if (member is null)
            return Result<EligibilityEvaluationView>.Fail(Errors.NotFound("technician", input.MembershipId.ToString()));
        if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
            return Result<EligibilityEvaluationView>.Fail(Errors.Forbidden("Branch-scoped members may only evaluate technicians in their branch."));
        var context = await BuildContextAsync(ctx.OrgId, input, ct);
        var evaluation = await provider.EvaluateAsync(ctx.OrgId, input.MembershipId, context, clock.UtcNow, ct);
        return Result<EligibilityEvaluationView>.Ok(ToView(evaluation, member.DisplayName));
    }

    private async Task<EligibilityContext> BuildContextAsync(
        Guid orgId, EligibilityCheckInput input, CancellationToken ct)
    {
        string? opKey = input.OperationKey, opName = input.OperationName, reqOp = input.RequiredOperation;
        Guid? workcell = input.WorkcellId, equipment = input.EquipmentId;
        IReadOnlyList<Guid>? legacySkills = null;
        Guid? taskId = input.TaskId;
        if (input.TaskId is { } tid)
        {
            var facts = await store.ListTaskFactsAsync(orgId, null, null, null, null, ct);
            var task = facts.FirstOrDefault(t => t.TaskId == tid);
            if (task is not null)
            {
                opKey ??= task.OperationKey;
                opName ??= task.OperationName;
                workcell ??= task.RequiredWorkcellId;
                equipment ??= task.RequiredEquipmentId;
                reqOp ??= task.OperationName ?? task.OperationKey;
                if (task.RequiredSkillId is { } sid) legacySkills = [sid];
                taskId = task.TaskId;
            }
        }
        return new EligibilityContext(
            OperationKey: WorkforceSupport.BlankToNull(opKey),
            OperationName: WorkforceSupport.BlankToNull(opName),
            WorkcellId: workcell,
            EquipmentId: equipment,
            RequiredOperation: WorkforceSupport.BlankToNull(reqOp),
            LegacyRequiredSkillIds: legacySkills,
            WindowStartUtc: input.FromUtc,
            WindowEndUtc: input.ToUtc,
            TaskId: taskId);
    }

    private static EligibilityEvaluationView ToView(EligibilityEvaluation e, string memberName) => new(
        e.MembershipId, memberName, e.Decision, e.Summary,
        e.Reasons.Select(r => new EligibilityReasonView(r.Code, r.Kind, r.Message, r.SkillId,
            r.CertificationTypeId, r.RequirementId, r.ResourceId)).ToList(),
        e.Satisfied, e.Missing, e.Expired, e.Restricted, e.AppliedRequirementIds,
        e.ProfileVersionHash, WorkforceSupport.Iso(e.EvaluatedAtUtc));
}

public sealed class WorkforceAssignmentGateService(
    IWorkforceManagementStore store,
    ITechnicianQualificationProvider provider,
    IWorkforceSchedulePort schedule,
    WorkforceRosterLoader loader,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IClock clock) : IWorkforceAssignmentGate
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private async Task<WorkforceSettings> SettingsAsync(Guid orgId, CancellationToken ct) =>
        await store.GetSettingsAsync(orgId, ct) ?? new WorkforceSettings { OrgId = orgId };

    public async Task<WorkforceAssignmentGateResult> CheckAsync(
        WorkforceAssignmentCheckRequest request, CancellationToken ct = default)
    {
        var now = request.AtUtc ?? clock.UtcNow;
        var member = await store.GetMemberIdentityAsync(request.OrgId, request.MembershipId, ct);
        if (member is null || member.MembershipStatus != "Active")
            return new WorkforceAssignmentGateResult(false, EligibilityDecisions.Unqualified,
                "Assignment requires an active member of this organization.",
                ["technician-not-found-or-inactive"], null);
        var roster = await loader.LoadRosterAsync(request.OrgId, ct);
        if (!roster.Profiles.TryGetValue(request.MembershipId, out var profile))
        {
            // Legacy members without a Module 06 profile default to membership status.
        }
        else if (!string.Equals(profile.OperationalStatus, WorkforceOperationalStatuses.Active, StringComparison.OrdinalIgnoreCase))
        {
            return new WorkforceAssignmentGateResult(false, profile.OperationalStatus == WorkforceOperationalStatuses.Suspended
                    ? EligibilityDecisions.Suspended : EligibilityDecisions.Unqualified,
                $"Technician operational status is {profile.OperationalStatus}; assignment is blocked.",
                [$"technician-status-{profile.OperationalStatus.ToLowerInvariant()}"], null);
        }
        var settings = await SettingsAsync(request.OrgId, ct);
        string? opKey = WorkforceSupport.BlankToNull(request.OperationKey);
        string? opName = WorkforceSupport.BlankToNull(request.OperationName);
        Guid? workcell = request.WorkcellId;
        Guid? equipment = request.EquipmentId;
        var requiredSkillId = request.RequiredSkillId;
        if (request.TaskId != Guid.Empty && opKey is null && opName is null && workcell is null && equipment is null)
        {
            var facts = await store.ListTaskFactsAsync(request.OrgId, null, null, null, null, ct);
            var task = facts.FirstOrDefault(t => t.TaskId == request.TaskId);
            if (task is not null)
            {
                opKey = WorkforceSupport.BlankToNull(task.OperationKey);
                opName = WorkforceSupport.BlankToNull(task.OperationName);
                workcell = task.RequiredWorkcellId;
                equipment = task.RequiredEquipmentId;
                requiredSkillId ??= task.RequiredSkillId;
            }
        }
        var baseContext = new EligibilityContext(
            OperationKey: opKey,
            OperationName: opName,
            WorkcellId: workcell,
            EquipmentId: equipment,
            RequiredOperation: opName ?? opKey,
            LegacyRequiredSkillIds: null);
        var requirements = await provider.GetRequirementsAsync(request.OrgId, ct);
        var opEval = await provider.EvaluateAsync(request.OrgId, request.MembershipId, baseContext, now, ct);
        var applied = requirements.Count(r => WorkforceEligibilityEngine.RequirementApplies(
            WorkforceRosterLoader.ToModel(r), baseContext));
        var reasons = opEval.Reasons.Select(r => $"{r.Code}: {r.Message}").Distinct().ToList();
        if (opEval.Reasons.Count > 0 && applied > 0
            && opEval.Decision is not (EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions))
        {
            return new WorkforceAssignmentGateResult(false, opEval.Decision, opEval.Summary, reasons, opEval.ProfileVersionHash);
        }
        if (requiredSkillId is { } requiredSkill)
        {
            var comp = await store.GetMemberSkillAsync(request.OrgId, request.MembershipId, requiredSkill, ct);
            if (comp is null)
                return new WorkforceAssignmentGateResult(false, EligibilityDecisions.Unqualified,
                    "Assignment requires the configured skill, which this member does not hold.",
                    ["qualification-missing"], opEval.ProfileVersionHash);
            var effective = WorkforceSupport.EffectiveCompetencyStatus(comp, now);
            if (effective == CompetencyStatuses.LegacyUnverified && !settings.EnforceStrictVerificationOnAssignment)
            {
                // Backward compatibility for pre-Module-06 direct grants: accepted only
                // for the legacy task RequiredSkillId gate while no Module 06 operation
                // requirement is configured/applied. Module 05 and new declarations are
                // always strict.
                if (applied == 0)
                    return new WorkforceAssignmentGateResult(true, EligibilityDecisions.EligibleWithConditions,
                        "Legacy manager-granted skill accepted for backward compatibility; Module 06 verification is still pending.",
                        ["legacy-skill-grant-unverified"], opEval.ProfileVersionHash);
            }
            var fullContext = baseContext with { LegacyRequiredSkillIds = [requiredSkill], LegacyMinLevelOrdinal = 1 };
            var fullEval = await provider.EvaluateAsync(request.OrgId, request.MembershipId, fullContext, now, ct);
            if (fullEval.Decision is not (EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions))
                return new WorkforceAssignmentGateResult(false, fullEval.Decision, fullEval.Summary,
                    fullEval.Reasons.Select(r => $"{r.Code}: {r.Message}").Distinct().ToList(), fullEval.ProfileVersionHash);
            return new WorkforceAssignmentGateResult(true, fullEval.Decision,
                fullEval.Reasons.Count == 0 ? fullEval.Summary : string.Join(" ", fullEval.Reasons.Select(r => r.Message).Distinct()),
                fullEval.Reasons.Select(r => r.Code).Distinct().ToList(), fullEval.ProfileVersionHash);
        }
        var allowed = opEval.Decision is EligibilityDecisions.Eligible or EligibilityDecisions.EligibleWithConditions;
        return new WorkforceAssignmentGateResult(allowed, opEval.Decision, opEval.Summary,
            opEval.Reasons.Select(r => $"{r.Code}: {r.Message}").Distinct().ToList(), opEval.ProfileVersionHash);
    }

    public async Task RecordAssignmentAsync(
        WorkforceAssignmentHistoryRequest request, CancellationToken ct = default)
    {
        try
        {
            var now = clock.UtcNow;
            string snapshot = "{}";
            try
            {
                var context = new EligibilityContext(
                    OperationKey: request.OperationKey, OperationName: request.OperationName,
                    WorkcellId: request.WorkcellId, EquipmentId: request.EquipmentId,
                    RequiredOperation: request.OperationName ?? request.OperationKey,
                    LegacyRequiredSkillIds: request.RequiredSkillId is { } sid ? [sid] : null,
                    WindowStartUtc: request.StartUtc, WindowEndUtc: request.EndUtc);
                if (request.TechnicianMembershipId is { } tid)
                {
                    var eval = await provider.EvaluateAsync(request.OrgId, tid, context, now, ct);
                    snapshot = JsonSerializer.Serialize(new
                    {
                        eval.Decision, eval.Summary, eval.ProfileVersionHash, eval.EvaluatedAtUtc,
                        Reasons = eval.Reasons.Select(r => new { r.Code, r.Kind, r.Message, r.SkillId, r.CertificationTypeId }).ToList(),
                        eval.Satisfied, eval.Missing, eval.Expired, eval.Restricted
                    }, Json);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { /* snapshot is best effort */ }
            await store.AddAssignmentHistoryAsync(new TechnicianAssignmentHistory
            {
                HistoryId = Guid.NewGuid(), OrgId = request.OrgId, TaskId = request.TaskId, CaseId = request.CaseId,
                OperationKey = WorkforceSupport.BlankToNull(request.OperationKey),
                OperationName = WorkforceSupport.BlankToNull(request.OperationName),
                TechnicianMembershipId = request.TechnicianMembershipId,
                PreviousTechnicianMembershipId = request.PreviousTechnicianMembershipId,
                Source = request.Source, Action = request.Action, PlannedMinutes = request.PlannedMinutes,
                StartUtc = request.StartUtc, EndUtc = request.EndUtc,
                Reason = WorkforceSupport.BlankToNull(request.Reason),
                QualificationSnapshotJson = snapshot, ActorMembershipId = request.ActorMembershipId,
                OccurredAtUtc = now
            }, ct);
            await store.SaveChangesAsync(ct);
            await WorkforceSupport.AuditAsync(audit, request.OrgId, request.ActorMembershipId,
                "workforce.assignment.recorded", "task", request.TaskId, "success",
                $"action={request.Action};technician={request.TechnicianMembershipId};previous={request.PreviousTechnicianMembershipId};source={request.Source}", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Assignment history must never break the owning production transaction.
        }
    }
}
