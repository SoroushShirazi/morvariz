// Module 08: effectiveness planning, observation periods, evidence-based
// effectiveness checks, independent review and failed-result handling.
// Completion of an action never establishes effectiveness by itself.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Capa.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Capa;

public sealed class CapaEffectivenessService(
    ICapaStore store,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static readonly string[] ReviewFrequencies = ["Daily", "Weekly", "Monthly", "Quarterly", "EndOfObservation"];

    private async Task<Result<CapaRecord>> LoadCapaAsync(MembershipContext ctx, Guid capaId, CancellationToken ct)
    {
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CapaRecord>.Fail(Errors.NotFound("capa", capaId.ToString()));
        if (ctx.BranchId.HasValue && capa.BranchId.HasValue && ctx.BranchId != capa.BranchId)
            return Result<CapaRecord>.Fail(Errors.Forbidden());
        return Result<CapaRecord>.Ok(capa);
    }

    public async Task<Result<IReadOnlyList<CapaEffectivenessPlanView>>> ListPlansAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaEffectivenessPlanView>>.Fail(Errors.Forbidden());
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<IReadOnlyList<CapaEffectivenessPlanView>>.Fail(capa.Error);
        var rows = await store.ListEffectivenessPlansAsync(ctx.OrgId, capaId, ct);
        return Result<IReadOnlyList<CapaEffectivenessPlanView>>.Ok(await ToPlanViewsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<CapaEffectivenessPlanView>> GetPlanAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaEffectivenessPlanView>.Fail(Errors.Forbidden());
        var row = await store.GetEffectivenessPlanAsync(ctx.OrgId, planId, ct);
        if (row is null) return Result<CapaEffectivenessPlanView>.Fail(Errors.NotFound("capa-effectiveness-plan", planId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(capa.Error);
        return Result<CapaEffectivenessPlanView>.Ok((await ToPlanViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaEffectivenessPlanView>> CreatePlanAsync(
        MembershipContext ctx, Guid capaId, CapaEffectivenessPlanInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaEffectivenessPlanView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(writable.Error);
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (settings is { Enabled: false }) return Result<CapaEffectivenessPlanView>.Fail(Errors.Conflict("CAPA management is disabled for this organization."));
        var loaded = await LoadCapaAsync(ctx, capaId, ct);
        if (loaded.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(loaded.Error);
        var capa = loaded.Value;
        if (capa.Status is not (CapaStatuses.RootCauseApproved or CapaStatuses.ActionPlanning or CapaStatuses.ActionPlanReview
            or CapaStatuses.ActionPlanApproved or CapaStatuses.ActionsInProgress or CapaStatuses.ActionsCompleted))
            return Result<CapaEffectivenessPlanView>.Fail(Errors.Conflict(
                $"Effectiveness plan must be defined during action planning or implementation (current CAPA status: {capa.Status})."));
        var existing = await store.ListEffectivenessPlansAsync(ctx.OrgId, capaId, ct);
        if (existing.Any(p => p.Status is not (CapaEffectivenessPlanStatuses.Cancelled or CapaEffectivenessPlanStatuses.Superseded)))
            return Result<CapaEffectivenessPlanView>.Fail(Errors.Conflict("An effectiveness plan already exists for this CAPA."));
        var actions = await store.ListActionsAsync(ctx.OrgId, capaId, null, ct);
        var effectiveActions = actions.Where(a => a.Status is not (CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)).ToList();
        if (effectiveActions.Count > 0 && effectiveActions.All(a => a.Status == CapaActionStatuses.Completed))
            return Result<CapaEffectivenessPlanView>.Fail(Errors.Conflict(
                "Effectiveness criteria must be defined before all corrective/preventive actions are completed."));
        var validated = ValidatePlanInput(ctx.OrgId, input, out var criteria, out var baselineJson);
        if (validated.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(validated.Error);
        Guid? verifierId = input.VerifierMembershipId;
        if (verifierId.HasValue)
        {
            var verifier = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, verifierId, "Effectiveness verifier", ct);
            if (verifier.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(verifier.Error);
            if (effectiveActions.Any(a => a.OwnerMembershipId == verifier.Value))
                return Result<CapaEffectivenessPlanView>.Fail(Errors.Validation("Assigned effectiveness verifier cannot be an action owner."));
        }
        var now = clock.UtcNow;
        var row = new CapaEffectivenessPlan
        {
            PlanId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId,
            ExpectedOutcome = CapaSupport.Trim(input.ExpectedOutcome), CriteriaJson = CapaSupport.Serialize(criteria),
            BaselineJson = baselineJson, ObservationStartDate = input.ObservationStartDate,
            ObservationEndDate = input.ObservationEndDate, ReviewFrequency = NormalizeFrequency(input.ReviewFrequency),
            RequiredEvidence = input.RequiredEvidence ?? true, VerifierMembershipId = verifierId,
            Status = CapaEffectivenessPlanStatuses.Draft, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddEffectivenessPlanAsync(row, ct);
        if (capa.Status == CapaStatuses.ActionsCompleted)
            await CapaSupport.TransitionAsync(store, capa, CapaStatuses.EffectivenessPending, ctx.MembershipId, now,
                "Effectiveness plan drafted.", ct, "capa-effectiveness-plan", row.PlanId);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.effectiveness-plan.created", "capa", capaId,
            $"plan={row.PlanId};criteria={criteria.Count};window={row.ObservationStartDate:yyyy-MM-dd}..{row.ObservationEndDate:yyyy-MM-dd}", ct);
        return Result<CapaEffectivenessPlanView>.Ok((await ToPlanViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaEffectivenessPlanView>> UpdatePlanAsync(
        MembershipContext ctx, Guid planId, CapaEffectivenessPlanInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaEffectivenessPlanView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(writable.Error);
        var row = await store.GetEffectivenessPlanAsync(ctx.OrgId, planId, ct);
        if (row is null) return Result<CapaEffectivenessPlanView>.Fail(Errors.NotFound("capa-effectiveness-plan", planId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(capa.Error);
        if (row.Status != CapaEffectivenessPlanStatuses.Draft)
            return Result<CapaEffectivenessPlanView>.Fail(Errors.Conflict("Only a draft effectiveness plan can be edited."));
        var validated = ValidatePlanInput(ctx.OrgId, input, out var criteria, out var baselineJson);
        if (validated.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(validated.Error);
        Guid? verifierId = input.VerifierMembershipId ?? row.VerifierMembershipId;
        if (verifierId.HasValue)
        {
            var verifier = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, verifierId, "Effectiveness verifier", ct);
            if (verifier.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(verifier.Error);
            var actions = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
            if (actions.Any(a => a.OwnerMembershipId == verifier.Value && a.Status is not (CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)))
                return Result<CapaEffectivenessPlanView>.Fail(Errors.Validation("Assigned effectiveness verifier cannot be an action owner."));
        }
        row.ExpectedOutcome = CapaSupport.Trim(input.ExpectedOutcome);
        row.CriteriaJson = CapaSupport.Serialize(criteria);
        row.BaselineJson = baselineJson;
        row.ObservationStartDate = input.ObservationStartDate;
        row.ObservationEndDate = input.ObservationEndDate;
        row.ReviewFrequency = NormalizeFrequency(input.ReviewFrequency);
        row.RequiredEvidence = input.RequiredEvidence ?? row.RequiredEvidence;
        row.VerifierMembershipId = verifierId;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateEffectivenessPlanAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.effectiveness-plan.updated", "capa", row.CapaId,
            $"plan={row.PlanId}", ct);
        return Result<CapaEffectivenessPlanView>.Ok((await ToPlanViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaEffectivenessPlanView>> SubmitPlanAsync(
        MembershipContext ctx, Guid planId, string? expectedRowVersion = null, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaEffectivenessPlanView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(writable.Error);
        var row = await store.GetEffectivenessPlanAsync(ctx.OrgId, planId, ct);
        if (row is null) return Result<CapaEffectivenessPlanView>.Fail(Errors.NotFound("capa-effectiveness-plan", planId.ToString()));
        var ownerCapa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (ownerCapa.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(ownerCapa.Error);
        if (row.Status != CapaEffectivenessPlanStatuses.Draft)
            return Result<CapaEffectivenessPlanView>.Fail(Errors.Conflict("Only a draft effectiveness plan can be submitted."));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<CapaEffectivenessPlanView>.Fail(Errors.Conflict("Effectiveness plan changed concurrently; refresh and retry."));
        row.Status = CapaEffectivenessPlanStatuses.Submitted; row.SubmittedByMembershipId = ctx.MembershipId;
        row.SubmittedAtUtc = clock.UtcNow; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateEffectivenessPlanAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.effectiveness-plan.submitted", "capa", row.CapaId,
            $"plan={row.PlanId}", ct);
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.effectiveness.verify",
            NotificationEvents.CapaEffectivenessDue, "capa-effectiveness-plan", row.PlanId, capa.IsSuccess ? capa.Value.CaseId : null,
            ctx.MembershipId, $"plan-submit:{row.PlanId}:{row.SubmittedAtUtc:O}", ct, uow);
        return Result<CapaEffectivenessPlanView>.Ok((await ToPlanViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaEffectivenessPlanView>> ReviewPlanAsync(
        MembershipContext ctx, Guid planId, CapaEffectivenessPlanReviewRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.effectiveness.verify")) return Result<CapaEffectivenessPlanView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(writable.Error);
        var row = await store.GetEffectivenessPlanAsync(ctx.OrgId, planId, ct);
        if (row is null) return Result<CapaEffectivenessPlanView>.Fail(Errors.NotFound("capa-effectiveness-plan", planId.ToString()));
        var loaded = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaEffectivenessPlanView>.Fail(loaded.Error);
        var capa = loaded.Value;
        if (row.Status != CapaEffectivenessPlanStatuses.Submitted)
            return Result<CapaEffectivenessPlanView>.Fail(Errors.Conflict("Only a submitted effectiveness plan can be reviewed."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaEffectivenessPlanView>.Fail(Errors.Conflict("Effectiveness plan changed concurrently; refresh and retry."));
        if (row.SubmittedByMembershipId == ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaEffectivenessPlanView>.Fail(Errors.Forbidden("Effectiveness plan review requires a reviewer other than the submitter."));
        var actions = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        if (actions.Any(a => a.OwnerMembershipId == ctx.MembershipId && a.Status is not (CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)) && !ctx.IsOwner)
            return Result<CapaEffectivenessPlanView>.Fail(Errors.Forbidden("An action owner cannot approve the effectiveness plan that will verify their own action."));
        var decision = CapaSupport.BlankToNull(input.Decision);
        var note = CapaSupport.Trim(input.Note);
        var now = clock.UtcNow;
        if (string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            if (note.Length is < 3 or > 1000) return Result<CapaEffectivenessPlanView>.Fail(Errors.Validation("Rejection note is required (3-1000 characters)."));
            row.Status = CapaEffectivenessPlanStatuses.Draft; row.SubmittedByMembershipId = null; row.SubmittedAtUtc = null;
            row.ApprovalNote = note; row.UpdatedAtUtc = now;
            await store.UpdateEffectivenessPlanAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.effectiveness-plan.rejected", "capa", row.CapaId,
                $"plan={row.PlanId}", ct, reason: note);
        }
        else if (string.Equals(decision, "Approve", StringComparison.OrdinalIgnoreCase))
        {
            row.Status = CapaEffectivenessPlanStatuses.Approved; row.ApprovedByMembershipId = ctx.MembershipId;
            row.ApprovedAtUtc = now; row.ApprovalNote = CapaSupport.BlankToNull(input.Note); row.UpdatedAtUtc = now;
            await store.UpdateEffectivenessPlanAsync(row, ct);
            if (capa.Status == CapaStatuses.ActionsCompleted)
                await CapaSupport.TransitionAsync(store, capa, CapaStatuses.EffectivenessMonitoring, ctx.MembershipId, now,
                    "Effectiveness plan approved.", ct, "capa-effectiveness-plan", row.PlanId);
            await uow.SaveChangesAsync(ct);
            await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.effectiveness-plan.approved", "capa", row.CapaId,
                $"plan={row.PlanId}", ct);
        }
        else return Result<CapaEffectivenessPlanView>.Fail(Errors.Validation("Decision must be Approve or Reject."));
        return Result<CapaEffectivenessPlanView>.Ok((await ToPlanViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<IReadOnlyList<CapaEffectivenessCheckView>>> ListChecksAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaEffectivenessCheckView>>.Fail(Errors.Forbidden());
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<IReadOnlyList<CapaEffectivenessCheckView>>.Fail(capa.Error);
        var rows = await store.ListEffectivenessChecksAsync(ctx.OrgId, capaId, ct);
        return Result<IReadOnlyList<CapaEffectivenessCheckView>>.Ok(await ToCheckViewsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<CapaEffectivenessCheckView>> GetCheckAsync(
        MembershipContext ctx, Guid checkId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaEffectivenessCheckView>.Fail(Errors.Forbidden());
        var row = await store.GetEffectivenessCheckAsync(ctx.OrgId, checkId, ct);
        if (row is null) return Result<CapaEffectivenessCheckView>.Fail(Errors.NotFound("capa-effectiveness-check", checkId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaEffectivenessCheckView>.Fail(capa.Error);
        return Result<CapaEffectivenessCheckView>.Ok((await ToCheckViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaEffectivenessCheckView>> CreateCheckAsync(
        MembershipContext ctx, Guid planId, CapaEffectivenessCheckInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.effectiveness.verify")) return Result<CapaEffectivenessCheckView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaEffectivenessCheckView>.Fail(writable.Error);
        var plan = await store.GetEffectivenessPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<CapaEffectivenessCheckView>.Fail(Errors.NotFound("capa-effectiveness-plan", planId.ToString()));
        var loaded = await LoadCapaAsync(ctx, plan.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaEffectivenessCheckView>.Fail(loaded.Error);
        var capa = loaded.Value;
        if (!CapaStatuses.IsOpen(capa.Status))
            return Result<CapaEffectivenessCheckView>.Fail(Errors.Conflict("Closed CAPAs cannot record new effectiveness checks; reopen the CAPA first."));
        if (plan.Status is not (CapaEffectivenessPlanStatuses.Approved or CapaEffectivenessPlanStatuses.Active))
            return Result<CapaEffectivenessCheckView>.Fail(Errors.Conflict("Effectiveness plan must be approved before checks begin."));
        if (plan.VerifierMembershipId.HasValue && plan.VerifierMembershipId != ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaEffectivenessCheckView>.Fail(Errors.Forbidden("Only the assigned effectiveness verifier (or organization owner) may record the check."));
        var independence = await VerifyIndependenceAsync(ctx, capa, plan, ct, reviewer: false);
        if (independence is not null) return Result<CapaEffectivenessCheckView>.Fail(independence);
        if (input.PeriodStart > input.PeriodEnd)
            return Result<CapaEffectivenessCheckView>.Fail(Errors.Validation("Check period start cannot be after period end."));
        var measurements = (input.Measurements ?? []).ToList();
        var criteria = CapaSupport.Deserialize<List<CapaCriterionView>>(plan.CriteriaJson) ?? [];
        foreach (var m in measurements)
        {
            if (string.IsNullOrWhiteSpace(m.CriterionCode) || !criteria.Any(c => string.Equals(c.Code, m.CriterionCode, StringComparison.OrdinalIgnoreCase)))
                return Result<CapaEffectivenessCheckView>.Fail(Errors.Validation("Measurement references an unknown criterion."));
        }
        if (input.DataSources is { Length: > 1000 }) return Result<CapaEffectivenessCheckView>.Fail(Errors.Validation("Data sources are limited to 1000 characters."));
        if (input.SampleSize is < 1 or > 1_000_000) return Result<CapaEffectivenessCheckView>.Fail(Errors.Validation("Sample size must be between 1 and 1,000,000."));
        var evidenceIds = (input.EvidenceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        var evError = await ValidateEvidenceAsync(ctx.OrgId, plan.CapaId, evidenceIds, ct);
        if (evError is not null) return Result<CapaEffectivenessCheckView>.Fail(evError);
        var now = clock.UtcNow;
        var row = new CapaEffectivenessCheck
        {
            CheckId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = plan.CapaId, PlanId = planId,
            PeriodStart = input.PeriodStart, PeriodEnd = input.PeriodEnd,
            MeasurementsJson = CapaSupport.Serialize(measurements), DataSources = CapaSupport.Trim(input.DataSources),
            SampleSize = input.SampleSize, EvidenceIdsJson = CapaSupport.SerializeGuidList(evidenceIds),
            EvaluationJson = "{}", ComputedResult = CapaEffectivenessResults.InsufficientEvidence,
            Result = CapaEffectivenessResults.InsufficientEvidence, Status = "Draft",
            SubmittedByMembershipId = ctx.MembershipId, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddEffectivenessCheckAsync(row, ct);
        if (capa.Status is CapaStatuses.ActionsCompleted or CapaStatuses.EffectivenessPending)
        {
            if (CapaStatusRules.CanTransition(capa.Status, CapaStatuses.EffectivenessMonitoring))
                await CapaSupport.TransitionAsync(store, capa, CapaStatuses.EffectivenessMonitoring, ctx.MembershipId, now,
                    "Effectiveness observation check drafted.", ct, "capa-effectiveness-check", row.CheckId);
        }
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.effectiveness-check.created", "capa", row.CapaId,
            $"check={row.CheckId};plan={planId}", ct);
        return Result<CapaEffectivenessCheckView>.Ok((await ToCheckViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaEffectivenessCheckView>> SubmitCheckAsync(
        MembershipContext ctx, Guid checkId, string? expectedRowVersion = null, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.effectiveness.verify")) return Result<CapaEffectivenessCheckView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaEffectivenessCheckView>.Fail(writable.Error);
        var row = await store.GetEffectivenessCheckAsync(ctx.OrgId, checkId, ct);
        if (row is null) return Result<CapaEffectivenessCheckView>.Fail(Errors.NotFound("capa-effectiveness-check", checkId.ToString()));
        var loaded = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaEffectivenessCheckView>.Fail(loaded.Error);
        var capa = loaded.Value;
        if (row.Status != "Draft") return Result<CapaEffectivenessCheckView>.Fail(Errors.Conflict("Only a draft effectiveness check can be submitted."));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<CapaEffectivenessCheckView>.Fail(Errors.Conflict("Effectiveness check changed concurrently; refresh and retry."));
        var plan = await store.GetEffectivenessPlanAsync(ctx.OrgId, row.PlanId, ct);
        if (plan is null || plan.CapaId != row.CapaId) return Result<CapaEffectivenessCheckView>.Fail(Errors.Conflict("Effectiveness plan is unavailable."));
        if (plan.Status is not (CapaEffectivenessPlanStatuses.Approved or CapaEffectivenessPlanStatuses.Active))
            return Result<CapaEffectivenessCheckView>.Fail(Errors.Conflict("Effectiveness plan is not approved."));
        if (plan.VerifierMembershipId.HasValue && plan.VerifierMembershipId != ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaEffectivenessCheckView>.Fail(Errors.Forbidden("Only the assigned effectiveness verifier (or owner) may submit the check."));
        var ind = await VerifyIndependenceAsync(ctx, capa, plan, ct, reviewer: false);
        if (ind is not null) return Result<CapaEffectivenessCheckView>.Fail(ind);
        var actions = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        var required = actions.Where(a => a.Status is not (CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)).ToList();
        if (required.Count == 0)
            return Result<CapaEffectivenessCheckView>.Fail(Errors.Conflict("No required corrective or preventive actions exist to verify."));
        if (required.Any(a => a.Status != CapaActionStatuses.Completed))
            return Result<CapaEffectivenessCheckView>.Fail(Errors.Conflict(
                "All required actions must be implemented and completed before an effectiveness check is submitted."));
        var criteria = CapaSupport.Deserialize<List<CapaCriterionView>>(plan.CriteriaJson) ?? [];
        var measurements = CapaSupport.Deserialize<List<CapaMeasurementInput>>(row.MeasurementsJson) ?? [];
        var evidenceIds = CapaSupport.ParseGuidList(row.EvidenceIdsJson);
        var eval = CapaEffectivenessEngine.Evaluate(criteria, plan.ObservationStartDate, plan.ObservationEndDate,
            null, measurements, row.SampleSize, evidenceIds.Count > 0, plan.RequiredEvidence, row.PeriodStart, row.PeriodEnd);
        if (!eval.Valid) return Result<CapaEffectivenessCheckView>.Fail(Errors.Validation(eval.ErrorMessage ?? "Effectiveness measurements are invalid."));
        var evalRows = eval.Rows.Select(r => new CapaEffectivenessEvaluationRow(
            r.CriterionCode, r.Metric, r.Met, r.ActualValue, r.TargetValue, r.SampleSize, r.MinimumSampleSize, r.Explanation)).ToList();
        var now = clock.UtcNow;
        row.EvaluationJson = CapaSupport.Serialize(new { result = eval.Result, explanation = eval.Explanation, rows = evalRows });
        row.ComputedResult = eval.Result; row.Result = eval.Result; row.Status = "Submitted";
        row.SubmittedAtUtc = now; row.UpdatedAtUtc = now;
        await store.UpdateEffectivenessCheckAsync(row, ct);
        if (capa.Status is CapaStatuses.ActionsInProgress or CapaStatuses.ActionsCompleted or CapaStatuses.EffectivenessPending or CapaStatuses.EffectivenessMonitoring)
        {
            if (capa.Status == CapaStatuses.ActionsInProgress && CapaStatusRules.CanTransition(capa.Status, CapaStatuses.ActionsCompleted))
                await CapaSupport.TransitionAsync(store, capa, CapaStatuses.ActionsCompleted, ctx.MembershipId, now,
                    "All actions complete; effectiveness check submitted.", ct, "capa-effectiveness-check", row.CheckId);
            if (CapaStatusRules.CanTransition(capa.Status, CapaStatuses.EffectivenessReview))
                await CapaSupport.TransitionAsync(store, capa, CapaStatuses.EffectivenessReview, ctx.MembershipId, now,
                    "Effectiveness check submitted for review.", ct, "capa-effectiveness-check", row.CheckId);
        }
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.effectiveness-check.submitted", "capa", row.CapaId,
            $"check={row.CheckId};computed={row.ComputedResult}", ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.effectiveness.submitted",
            row.CapaId, capa.Reference, capa.Status, row.ComputedResult, ct);
        await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.effectiveness.verify",
            NotificationEvents.CapaEffectivenessDue, "capa-effectiveness-check", row.CheckId, capa.CaseId,
            ctx.MembershipId, $"check-submit:{row.CheckId}:{now:O}", ct, uow);
        return Result<CapaEffectivenessCheckView>.Ok((await ToCheckViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaEffectivenessCheckView>> ReviewCheckAsync(
        MembershipContext ctx, Guid checkId, CapaEffectivenessCheckReviewRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.effectiveness.verify")) return Result<CapaEffectivenessCheckView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaEffectivenessCheckView>.Fail(writable.Error);
        var row = await store.GetEffectivenessCheckAsync(ctx.OrgId, checkId, ct);
        if (row is null) return Result<CapaEffectivenessCheckView>.Fail(Errors.NotFound("capa-effectiveness-check", checkId.ToString()));
        var loaded = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaEffectivenessCheckView>.Fail(loaded.Error);
        var capa = loaded.Value;
        if (row.Status != "Submitted") return Result<CapaEffectivenessCheckView>.Fail(Errors.Conflict("Only a submitted effectiveness check can be reviewed."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaEffectivenessCheckView>.Fail(Errors.Conflict("Effectiveness check changed concurrently; refresh and retry."));
        if (row.SubmittedByMembershipId == ctx.MembershipId)
            return Result<CapaEffectivenessCheckView>.Fail(Errors.Forbidden("Independent effectiveness review requires a reviewer other than the verifier who submitted the check."));
        var plan = await store.GetEffectivenessPlanAsync(ctx.OrgId, row.PlanId, ct);
        if (plan is null) return Result<CapaEffectivenessCheckView>.Fail(Errors.Conflict("Effectiveness plan is unavailable."));
        var ind = await VerifyIndependenceAsync(ctx, capa, plan, ct, reviewer: true);
        if (ind is not null) return Result<CapaEffectivenessCheckView>.Fail(ind);
        var decision = CapaSupport.BlankToNull(input.Decision);
        var note = CapaSupport.Trim(input.Note);
        if (string.Equals(decision, "Confirm", StringComparison.OrdinalIgnoreCase))
        {
            if (note.Length > 2000) return Result<CapaEffectivenessCheckView>.Fail(Errors.Validation("Review note is limited to 2000 characters."));
            row.Result = row.ComputedResult;
        }
        else if (string.Equals(decision, "Override", StringComparison.OrdinalIgnoreCase))
        {
            if (note.Length is < 3 or > 2000) return Result<CapaEffectivenessCheckView>.Fail(Errors.Validation("Override review requires a documented reason (3-2000 characters)."));
            var overrideResult = CapaEffectivenessResults.All.FirstOrDefault(r => string.Equals(r, input.OverrideResult?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (overrideResult is null || overrideResult == CapaEffectivenessResults.Effective)
                return Result<CapaEffectivenessCheckView>.Fail(Errors.Validation(
                    "Override may only set a non-Effective result; Effective requires the configured evidence-based computation."));
            row.Result = overrideResult;
        }
        else return Result<CapaEffectivenessCheckView>.Fail(Errors.Validation("Review decision must be Confirm or Override."));
        var now = clock.UtcNow;
        row.ReviewerMembershipId = ctx.MembershipId; row.ReviewedAtUtc = now;
        row.ReviewNote = CapaSupport.BlankToNull(input.Note); row.Status = "Reviewed"; row.UpdatedAtUtc = now;
        await store.UpdateEffectivenessCheckAsync(row, ct);
        var effective = row.Result == CapaEffectivenessResults.Effective;
        if (effective)
        {
            await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.effectiveness-check.reviewed", "capa", row.CapaId,
                $"check={row.CheckId};result=Effective;computed={row.ComputedResult}", ct);
            await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.effectiveness.approved",
                row.CapaId, capa.Reference, capa.Status, row.CheckId.ToString(), ct);
            await CapaSupport.NotifyMembershipsAsync(notifications, memberships, ctx.OrgId,
                [row.SubmittedByMembershipId, capa.OwnerMembershipId ?? Guid.Empty, capa.ResponsibleManagerMembershipId ?? Guid.Empty],
                NotificationEvents.CapaEffectivenessApproved, "capa-effectiveness-check", row.CheckId, capa.CaseId,
                ctx.MembershipId, $"effective:{row.CheckId}:{now:O}", ct, uow);
        }
        else
        {
            var actions = (await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct))
                .Where(a => a.Status == CapaActionStatuses.Completed).ToList();
            foreach (var action in actions)
            {
                action.Status = CapaActionStatuses.Reopened; action.UpdatedAtUtc = now;
                await store.UpdateActionAsync(action, ct);
                await store.AddActionHistoryAsync(new CapaActionHistory
                {
                    HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, ActionId = action.ActionId,
                    Action = "effectiveness-failed-reopened", ActorMembershipId = ctx.MembershipId,
                    OccurredAtUtc = now, Reason = $"Effectiveness check {row.CheckId} result {row.Result}.",
                    DetailsJson = row.Result
                }, ct);
            }
            if (CapaStatusRules.CanTransition(capa.Status, CapaStatuses.ActionPlanning))
                await CapaSupport.TransitionAsync(store, capa, CapaStatuses.ActionPlanning, ctx.MembershipId, now,
                    $"Effectiveness result {row.Result}: additional investigation/actions required. {CapaSupport.BlankToNull(input.Note)}".Trim(),
                    ct, "capa-effectiveness-check", row.CheckId);
            await uow.SaveChangesAsync(ct);
            await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.effectiveness-check.failed", "capa", row.CapaId,
                $"check={row.CheckId};result={row.Result};computed={row.ComputedResult};reopenedActions={actions.Count}", ct);
            await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.effectiveness.failed",
                row.CapaId, capa.Reference, capa.Status, $"{row.Result}:{row.CheckId}", ct);
            await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.manage",
                NotificationEvents.CapaEffectivenessFailed, "capa-effectiveness-check", row.CheckId, capa.CaseId,
                ctx.MembershipId, $"failed:{row.CheckId}:{now:O}", ct, uow);
            return Result<CapaEffectivenessCheckView>.Ok((await ToCheckViewsAsync(ctx.OrgId, [row], ct))[0]);
        }
        await uow.SaveChangesAsync(ct);
        return Result<CapaEffectivenessCheckView>.Ok((await ToCheckViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    private async Task<Error?> VerifyIndependenceAsync(
        MembershipContext ctx, CapaRecord capa, CapaEffectivenessPlan plan, CancellationToken ct, bool reviewer)
    {
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        var requireIndependent = settings?.RequireIndependentEffectivenessVerification ?? true;
        var elevatedRisk = string.Equals(capa.CurrentRiskCategory, CapaRiskCategories.Critical, StringComparison.Ordinal)
            || string.Equals(capa.CurrentRiskCategory, CapaRiskCategories.High, StringComparison.Ordinal);
        if (!requireIndependent && !elevatedRisk) return null;
        var actions = await store.ListActionsAsync(ctx.OrgId, plan.CapaId, null, ct);
        if (actions.Any(a => a.OwnerMembershipId == ctx.MembershipId || a.CompletedByMembershipId == ctx.MembershipId))
            return Errors.Forbidden(reviewer
                ? "Independent effectiveness review cannot be performed by an action owner or the member who completed the action."
                : "Effectiveness verification for this CAPA requires a verifier independent of action ownership and completion.");
        return null;
    }

    private async Task<Error?> ValidateEvidenceAsync(Guid orgId, Guid capaId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return null;
        var rows = await store.ListEvidenceByIdsAsync(orgId, ids, ct);
        return rows.Count != ids.Distinct().Count() || rows.Any(e => e.CapaId != capaId)
            ? Errors.Validation("Effectiveness evidence must belong to this CAPA.") : null;
    }

    private static string NormalizeFrequency(string? value)
    {
        if (value is null) return "Monthly";
        if (!ReviewFrequencies.Contains(value.Trim(), StringComparer.OrdinalIgnoreCase))
            return "Monthly";
        return ReviewFrequencies.First(f => string.Equals(f, value.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static Result ValidatePlanInput(
        Guid orgId, CapaEffectivenessPlanInput input, out List<CapaCriterionView> criteria, out string baselineJson)
    {
        criteria = [];
        baselineJson = "{}";
        var expected = CapaSupport.Trim(input.ExpectedOutcome);
        if (expected.Length is < 10 or > 2000)
            return Result.Fail(Errors.Validation("Expected outcome is required (10-2000 characters)."));
        if (input.Criteria is null || input.Criteria.Count is < 1 or > 20)
            return Result.Fail(Errors.Validation("Effectiveness plan requires 1-20 measurable criteria."));
        if (input.ObservationStartDate > input.ObservationEndDate)
            return Result.Fail(Errors.Validation("Observation period start cannot be after end."));
        if (input.ObservationEndDate < DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3650))
            return Result.Fail(Errors.Validation("Observation period end is unreasonably far in the past."));
        if (input.BaselineNotes is { Length: > 2000 })
            return Result.Fail(Errors.Validation("Baseline notes are limited to 2000 characters."));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var baseline = new Dictionary<string, decimal?>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in input.Criteria)
        {
            var code = CapaSupport.Trim(c.Code);
            if (code.Length is < 2 or > 40 || !seen.Add(code))
                return Result.Fail(Errors.Validation("Each criterion requires a unique code (2-40 characters)."));
            var metric = CapaSupport.Trim(c.Metric);
            if (metric.Length is < 3 or > 200) return Result.Fail(Errors.Validation("Each criterion requires a metric description (3-200 characters)."));
            var comparison = CapaEffectivenessEngine.Comparisons.FirstOrDefault(x => string.Equals(x, c.Comparison?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (comparison is null) return Result.Fail(Errors.Validation("Criterion comparison must be GreaterThanOrEqual, LessThanOrEqual, GreaterThan, LessThan or Equals."));
            if (!c.TargetValue.HasValue) return Result.Fail(Errors.Validation("Each criterion requires an explicit target value."));
            if (CapaSupport.Trim(c.DataSource).Length is < 3 or > 300)
                return Result.Fail(Errors.Validation("Each criterion requires a data source (3-300 characters)."));
            if (c.Unit is { Length: > 40 }) return Result.Fail(Errors.Validation("Criterion unit is limited to 40 characters."));
            if (c.MinimumSampleSize is < 1 or > 1_000_000) return Result.Fail(Errors.Validation("Minimum sample size must be positive."));
            var normalized = new CapaCriterionView(code, metric, c.BaselineValue, c.TargetValue,
                CapaEffectivenessEngine.Comparisons.First(x => string.Equals(x, comparison, StringComparison.OrdinalIgnoreCase)),
                CapaSupport.BlankToNull(c.Unit), CapaSupport.Trim(c.DataSource), c.MinimumSampleSize);
            criteria.Add(normalized);
            baseline[code] = c.BaselineValue;
        }
        baselineJson = CapaSupport.Serialize(new
        {
            notes = CapaSupport.BlankToNull(input.BaselineNotes),
            missingBaseline = baseline.Where(kv => !kv.Value.HasValue).Select(kv => kv.Key).ToList(),
            values = baseline
        });
        return Result.Ok();
    }

    private async Task<IReadOnlyList<CapaEffectivenessPlanView>> ToPlanViewsAsync(
        Guid orgId, IReadOnlyList<CapaEffectivenessPlan> rows, CancellationToken ct)
    {
        var names = await store.GetMemberNamesAsync(orgId, rows.SelectMany(r => new[]
        {
            r.VerifierMembershipId ?? Guid.Empty, r.ApprovedByMembershipId ?? Guid.Empty, r.CreatedByMembershipId
        }).ToList(), ct);
        return rows.Select(p => new CapaEffectivenessPlanView(
            p.PlanId, p.CapaId, p.ExpectedOutcome,
            CapaSupport.Deserialize<List<CapaCriterionView>>(p.CriteriaJson) ?? [],
            CapaSupport.ParseElement(p.BaselineJson), p.ObservationStartDate, p.ObservationEndDate,
            p.ReviewFrequency, p.RequiredEvidence, p.VerifierMembershipId,
            p.VerifierMembershipId.HasValue ? names.GetValueOrDefault(p.VerifierMembershipId.Value) : null,
            p.Status, p.SubmittedAtUtc, p.ApprovedAtUtc, p.ApprovedByMembershipId, p.ApprovalNote,
            p.CreatedByMembershipId, p.CreatedAtUtc, p.UpdatedAtUtc,
            RowVersionCodec.ToToken(p.RowVersion) ?? string.Empty)).ToList();
    }

    private async Task<IReadOnlyList<CapaEffectivenessCheckView>> ToCheckViewsAsync(
        Guid orgId, IReadOnlyList<CapaEffectivenessCheck> rows, CancellationToken ct)
    {
        var names = await store.GetMemberNamesAsync(orgId, rows.SelectMany(r => new[]
        {
            r.SubmittedByMembershipId, r.ReviewerMembershipId ?? Guid.Empty, r.CreatedByMembershipId
        }).ToList(), ct);
        return rows.Select(c => new CapaEffectivenessCheckView(
            c.CheckId, c.CapaId, c.PlanId, c.PeriodStart, c.PeriodEnd,
            CapaSupport.Deserialize<List<CapaMeasurementInput>>(c.MeasurementsJson) ?? [],
            c.DataSources, c.SampleSize, CapaSupport.ParseGuidList(c.EvidenceIdsJson), c.EvaluationJson,
            c.ComputedResult, c.Result, c.Status, c.SubmittedByMembershipId, c.SubmittedAtUtc,
            c.ReviewerMembershipId, c.ReviewerMembershipId.HasValue ? names.GetValueOrDefault(c.ReviewerMembershipId.Value) : null,
            c.ReviewedAtUtc, c.ReviewNote, c.CreatedByMembershipId, c.CreatedAtUtc, c.UpdatedAtUtc,
            RowVersionCodec.ToToken(c.RowVersion) ?? string.Empty)).ToList();
    }
}
