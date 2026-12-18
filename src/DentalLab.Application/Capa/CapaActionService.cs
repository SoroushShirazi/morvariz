// Module 08: corrective and preventive action lifecycle. Actions are tied to
// verified root causes (corrective) or documented risk/exposure (preventive),
// have independent approval, dependency DAG validation, evidence-gated
// completion, change-control verification against owning modules and audited
// extension approvals. Completion is never treated as effectiveness.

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

public sealed class CapaActionService(
    ICapaStore store,
    ICapaChangeControlVerifier changeVerifier,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private readonly object _lock = new();

    private async Task<Result<CapaRecord>> LoadCapaAsync(MembershipContext ctx, Guid capaId, CancellationToken ct)
    {
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CapaRecord>.Fail(Errors.NotFound("capa", capaId.ToString()));
        if (ctx.BranchId.HasValue && capa.BranchId.HasValue && ctx.BranchId != capa.BranchId)
            return Result<CapaRecord>.Fail(Errors.Forbidden());
        return Result<CapaRecord>.Ok(capa);
    }

    public async Task<Result<IReadOnlyList<CapaActionView>>> ListAsync(
        MembershipContext ctx, Guid capaId, string? type = null, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaActionView>>.Fail(Errors.Forbidden());
        var capa = await LoadCapaAsync(ctx, capaId, ct);
        if (capa.IsFailure) return Result<IReadOnlyList<CapaActionView>>.Fail(capa.Error);
        if (!string.IsNullOrWhiteSpace(type))
        {
            var norm = CapaActionTypes.All.FirstOrDefault(t => string.Equals(t, type.Trim(), StringComparison.OrdinalIgnoreCase));
            if (norm is null) return Result<IReadOnlyList<CapaActionView>>.Fail(Errors.Validation("Action type must be Corrective or Preventive."));
            type = norm;
        }
        var rows = await store.ListActionsAsync(ctx.OrgId, capaId, type, ct);
        return Result<IReadOnlyList<CapaActionView>>.Ok(await ToActionViewsAsync(ctx.OrgId, capaId, rows, ct));
    }

    public async Task<Result<CapaActionView>> GetAsync(
        MembershipContext ctx, Guid actionId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsFailure) return Result<CapaActionView>.Fail(capa.Error);
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == actionId));
    }

    public async Task<Result<CapaActionView>> CreateAsync(
        MembershipContext ctx, Guid capaId, CapaActionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (settings is { Enabled: false }) return Result<CapaActionView>.Fail(Errors.Conflict("CAPA management is disabled for this organization."));
        var loaded = await LoadCapaAsync(ctx, capaId, ct);
        if (loaded.IsFailure) return Result<CapaActionView>.Fail(loaded.Error);
        var capa = loaded.Value;
        if (capa.Status is not (CapaStatuses.RootCauseApproved or CapaStatuses.ActionPlanning or CapaStatuses.ActionPlanReview
            or CapaStatuses.ActionPlanApproved or CapaStatuses.ActionsInProgress or CapaStatuses.ActionsCompleted
            or CapaStatuses.EffectivenessPending or CapaStatuses.EffectivenessMonitoring or CapaStatuses.EffectivenessReview
            or CapaStatuses.Reopened))
            return Result<CapaActionView>.Fail(Errors.Conflict(
                $"Actions require an approved root cause phase (current CAPA status: {capa.Status})."));
        var type = CapaActionTypes.All.FirstOrDefault(t => string.Equals(t, input.Type?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (type is null) return Result<CapaActionView>.Fail(Errors.Validation("Action type must be Corrective or Preventive."));
        var cause = input.RootCauseId.HasValue ? await store.GetRootCauseAsync(ctx.OrgId, input.RootCauseId.Value, ct) : null;
        if (type == CapaActionTypes.Corrective)
        {
            if (cause is null || cause.CapaId != capaId)
                return Result<CapaActionView>.Fail(Errors.Validation("A corrective action must reference a root cause belonging to this CAPA."));
            if (cause.Status != CapaRootCauseStatuses.Verified)
                return Result<CapaActionView>.Fail(Errors.Conflict($"Corrective action requires a Verified root cause (current: {cause.Status})."));
        }
        else
        {
            if (cause is not null && cause.CapaId != capaId)
                return Result<CapaActionView>.Fail(Errors.Validation("Root cause does not belong to this CAPA."));
            if (cause is not null && cause.Status != CapaRootCauseStatuses.Verified)
                return Result<CapaActionView>.Fail(Errors.Conflict("A linked root cause must be Verified."));
            var assessments = await store.ListRiskAssessmentsAsync(ctx.OrgId, capaId, ct);
            if (!assessments.Any(a => a.Status == CapaRiskAssessmentStatuses.Approved))
                return Result<CapaActionView>.Fail(Errors.Conflict("A preventive action requires an approved risk assessment documenting exposure."));
        }
        var validated = await ValidateInputAsync(ctx, capa, input, ct);
        if (validated.IsFailure) return Result<CapaActionView>.Fail(validated.Error);
        var v = validated.Value;
        var now = clock.UtcNow;
        var row = new CapaAction
        {
            ActionId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId, RootCauseId = input.RootCauseId,
            Type = type, Category = v.Category, Title = v.Title, Description = v.Description,
            ExpectedOutcome = v.ExpectedOutcome, Rationale = v.Rationale, OwnerMembershipId = v.OwnerId,
            DepartmentOrgUnitId = v.DepartmentOrgUnitId, WorkcellId = v.WorkcellId, TargetScope = v.TargetScope,
            AffectedRecordIdsJson = v.AffectedJson, Priority = v.Priority, TargetStartDate = input.TargetStartDate,
            OriginalDueDate = input.DueDate, DueDate = input.DueDate, RequiresEvidence = v.RequiresEvidence,
            Status = CapaActionStatuses.Draft, ChangeType = v.ChangeType, ChangeTargetId = input.ChangeTargetId,
            ChangeTargetReference = CapaSupport.BlankToNull(input.ChangeTargetReference), ChangePlanJson = v.ChangePlanJson,
            ChangeStatus = v.ChangeType == CapaChangeTypes.None ? CapaChangeStatuses.NotRequired : CapaChangeStatuses.Pending,
            PreventiveCoverageJson = v.CoverageJson, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddActionAsync(row, ct);
        await AddHistoryAsync(ctx.OrgId, row.ActionId, "created", ctx.MembershipId, now, null,
            $"{type};{row.Category};owner={row.OwnerMembershipId}", ct);
        if (capa.Status != CapaStatuses.ActionPlanning)
            await CapaSupport.TransitionAsync(store, capa, CapaStatuses.ActionPlanning, ctx.MembershipId, now,
                $"Action {row.Title} added.", ct, "capa-action", row.ActionId);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.created", "capa-action", row.ActionId,
            $"{row.Type};{row.Title}", ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.action.created",
            capaId, capa.Reference, capa.Status, $"{row.Type}:{row.ActionId}", ct);
        await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.OwnerMembershipId,
            NotificationEvents.CapaActionCreated, "capa-action", row.ActionId, capa.CaseId, ctx.MembershipId, "created", ct, uow);
        var all = await store.ListActionsAsync(ctx.OrgId, capaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, capaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<CapaActionView>> UpdateDraftAsync(
        MembershipContext ctx, Guid actionId, CapaActionUpdateRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var loaded = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaActionView>.Fail(loaded.Error);
        if (row.Status != CapaActionStatuses.Draft)
            return Result<CapaActionView>.Fail(Errors.Conflict("Only a draft action can be edited; create a new action or use documented lifecycle for later changes."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        var merged = new CapaActionInput(
            row.RootCauseId, row.Type, input.Category ?? row.Category, input.Title ?? row.Title,
            input.Description ?? row.Description, input.ExpectedOutcome ?? row.ExpectedOutcome,
            input.Rationale, input.OwnerMembershipId ?? row.OwnerMembershipId,
            input.DepartmentOrgUnitId ?? row.DepartmentOrgUnitId, input.WorkcellId ?? row.WorkcellId,
            input.TargetScope ?? row.TargetScope, input.AffectedRecordIds,
            input.Priority ?? row.Priority, input.TargetStartDate ?? row.TargetStartDate,
            input.DueDate ?? row.DueDate, input.RequiresEvidence ?? row.RequiresEvidence,
            input.ChangeType ?? row.ChangeType, input.ChangeTargetId ?? row.ChangeTargetId,
            input.ChangeTargetReference ?? row.ChangeTargetReference, input.ChangePlan,
            input.PreventiveCoverage, input.ExpectedRowVersion);
        var validated = await ValidateInputAsync(ctx, loaded.Value, merged, ct, row);
        if (validated.IsFailure) return Result<CapaActionView>.Fail(validated.Error);
        var v = validated.Value;
        var now = clock.UtcNow;
        var oldOwner = row.OwnerMembershipId;
        row.Category = v.Category; row.Title = v.Title; row.Description = v.Description;
        row.ExpectedOutcome = v.ExpectedOutcome; row.Rationale = v.Rationale; row.OwnerMembershipId = v.OwnerId;
        row.DepartmentOrgUnitId = v.DepartmentOrgUnitId; row.WorkcellId = v.WorkcellId;
        row.TargetScope = v.TargetScope; row.AffectedRecordIdsJson = v.AffectedJson; row.Priority = v.Priority;
        row.TargetStartDate = merged.TargetStartDate; row.DueDate = merged.DueDate;
        if (!row.OriginalDueDate.HasValue) row.OriginalDueDate = merged.DueDate;
        row.RequiresEvidence = v.RequiresEvidence; row.ChangeType = v.ChangeType;
        row.ChangeTargetId = merged.ChangeTargetId; row.ChangeTargetReference = CapaSupport.BlankToNull(merged.ChangeTargetReference);
        row.ChangePlanJson = v.ChangePlanJson;
        row.ChangeStatus = v.ChangeType == CapaChangeTypes.None ? CapaChangeStatuses.NotRequired : CapaChangeStatuses.Pending;
        row.PreventiveCoverageJson = v.CoverageJson; row.UpdatedAtUtc = now;
        await store.UpdateActionAsync(row, ct);
        await AddHistoryAsync(ctx.OrgId, row.ActionId, "updated", ctx.MembershipId, now, null, null, ct);
        if (oldOwner != row.OwnerMembershipId)
            await AddHistoryAsync(ctx.OrgId, row.ActionId, "owner-changed", ctx.MembershipId, now,
                "Owner changed in draft edit.", $"{oldOwner}->{row.OwnerMembershipId}", ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.updated", "capa-action", row.ActionId, row.Title, ct);
        if (oldOwner != row.OwnerMembershipId)
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.OwnerMembershipId,
                NotificationEvents.CapaActionAssigned, "capa-action", row.ActionId, loaded.Value.CaseId, ctx.MembershipId,
                $"reassigned:{row.UpdatedAtUtc:O}", ct, uow);
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<CapaActionView>> SubmitAsync(
        MembershipContext ctx, Guid actionId, string? expectedRowVersion = null, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var loaded = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaActionView>.Fail(loaded.Error);
        var capa = loaded.Value;
        if (row.Status != CapaActionStatuses.Draft)
            return Result<CapaActionView>.Fail(Errors.Conflict("Only a draft action can be submitted."));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        if (!row.DueDate.HasValue) return Result<CapaActionView>.Fail(Errors.Validation("A due date is required before submitting an action."));
        if (row.DueDate < DateOnly.FromDateTime(clock.UtcNow.UtcDateTime))
            return Result<CapaActionView>.Fail(Errors.Validation("Due date cannot be in the past when submitting."));
        if (row.ChangeType != CapaChangeTypes.None && row.ChangeStatus != CapaChangeStatuses.Pending)
            return Result<CapaActionView>.Fail(Errors.Conflict("A change-control action requires a pending change plan."));
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        var now = clock.UtcNow;
        if (settings is { RequireActionApproval: false })
        {
            row.Status = CapaActionStatuses.Approved;
            row.UpdatedAtUtc = now;
            await store.UpdateActionAsync(row, ct);
            await store.AddActionApprovalAsync(new CapaActionApproval
            {
                ApprovalId = Guid.NewGuid(), OrgId = ctx.OrgId, ActionId = row.ActionId,
                Decision = "Approved", ReviewerMembershipId = ctx.MembershipId, DecidedAtUtc = now,
                Reason = "Auto-approved by organization policy (RequireActionApproval=false).",
                ActionStatusSnapshot = row.Status
            }, ct);
            await AddHistoryAsync(ctx.OrgId, row.ActionId, "approved-by-policy", ctx.MembershipId, now, null, null, ct);
            if (capa.Status == CapaStatuses.ActionPlanning || capa.Status == CapaStatuses.ActionPlanReview)
                await CapaSupport.TransitionAsync(store, capa, CapaStatuses.ActionPlanApproved, ctx.MembershipId, now,
                    $"Action {row.Title} approved by policy.", ct, "capa-action", row.ActionId);
        }
        else
        {
            row.Status = CapaActionStatuses.Submitted;
            row.UpdatedAtUtc = now;
            await store.UpdateActionAsync(row, ct);
            await AddHistoryAsync(ctx.OrgId, row.ActionId, "submitted", ctx.MembershipId, now, null, null, ct);
            if (capa.Status == CapaStatuses.ActionPlanning)
                await CapaSupport.TransitionAsync(store, capa, CapaStatuses.ActionPlanReview, ctx.MembershipId, now,
                    $"Action {row.Title} submitted for approval.", ct, "capa-action", row.ActionId);
        }
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.submitted", "capa-action", row.ActionId,
            $"{row.Title};status={row.Status}", ct);
        if (row.Status == CapaActionStatuses.Submitted)
        {
            await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.actions.approve",
                NotificationEvents.CapaActionCreated, "capa-action", row.ActionId, capa.CaseId, ctx.MembershipId,
                $"submit:{row.ActionId}:{row.UpdatedAtUtc:O}", ct, uow);
        }
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<CapaActionView>> ReviewAsync(
        MembershipContext ctx, Guid actionId, CapaActionDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.actions.approve")) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var loaded = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaActionView>.Fail(loaded.Error);
        var capa = loaded.Value;
        if (row.Status is not (CapaActionStatuses.Submitted or CapaActionStatuses.UnderReview))
            return Result<CapaActionView>.Fail(Errors.Conflict($"Only a submitted action can be decided (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        if ((ctx.MembershipId == row.OwnerMembershipId || ctx.MembershipId == row.CreatedByMembershipId) && !ctx.IsOwner)
            return Result<CapaActionView>.Fail(Errors.Forbidden("Action approval requires a reviewer other than the action owner and creator."));
        var decision = CapaSupport.BlankToNull(input.Reason);
        var now = clock.UtcNow;
        if (decision is not null && string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            var note = CapaSupport.Trim(input.Note ?? input.Reason);
            if (note.Length is < 3 or > 1000) return Result<CapaActionView>.Fail(Errors.Validation("Rejection note is required (3-1000 characters)."));
            row.Status = CapaActionStatuses.Rejected; row.UpdatedAtUtc = now;
            await store.UpdateActionAsync(row, ct);
            await store.AddActionApprovalAsync(new CapaActionApproval
            {
                ApprovalId = Guid.NewGuid(), OrgId = ctx.OrgId, ActionId = row.ActionId, Decision = "Rejected",
                ReviewerMembershipId = ctx.MembershipId, DecidedAtUtc = now, Reason = note, ActionStatusSnapshot = row.Status
            }, ct);
            await AddHistoryAsync(ctx.OrgId, row.ActionId, "rejected", ctx.MembershipId, now, note, null, ct);
            if (capa.Status == CapaStatuses.ActionPlanReview)
                await CapaSupport.TransitionAsync(store, capa, CapaStatuses.ActionPlanning, ctx.MembershipId, now,
                    $"Action {row.Title} rejected: {note}", ct, "capa-action", row.ActionId);
            await uow.SaveChangesAsync(ct);
            await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.rejected", "capa-action", row.ActionId, note, ct, reason: note);
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.OwnerMembershipId,
                NotificationEvents.CapaActionAssigned, "capa-action", row.ActionId, capa.CaseId, ctx.MembershipId,
                $"rejected:{row.ActionId}:{row.UpdatedAtUtc:O}", ct, uow);
        }
        else if (decision is null || string.Equals(decision, "Approve", StringComparison.OrdinalIgnoreCase))
        {
            if (row.ChangeType != CapaChangeTypes.None && string.IsNullOrWhiteSpace(row.ChangePlanJson))
                return Result<CapaActionView>.Fail(Errors.Validation("Change-control action requires a documented change plan."));
            row.Status = CapaActionStatuses.Approved; row.UpdatedAtUtc = now;
            await store.UpdateActionAsync(row, ct);
            await store.AddActionApprovalAsync(new CapaActionApproval
            {
                ApprovalId = Guid.NewGuid(), OrgId = ctx.OrgId, ActionId = row.ActionId, Decision = "Approved",
                ReviewerMembershipId = ctx.MembershipId, DecidedAtUtc = now,
                Reason = CapaSupport.BlankToNull(input.Note) ?? "Approved after review.", ActionStatusSnapshot = row.Status
            }, ct);
            await AddHistoryAsync(ctx.OrgId, row.ActionId, "approved", ctx.MembershipId, now,
                CapaSupport.BlankToNull(input.Note), ctx.IsOwner && (ctx.MembershipId == row.OwnerMembershipId || ctx.MembershipId == row.CreatedByMembershipId)
                    ? "owner-break-glass" : null, ct);
            if (capa.Status is CapaStatuses.ActionPlanning or CapaStatuses.ActionPlanReview)
                await CapaSupport.TransitionAsync(store, capa, CapaStatuses.ActionPlanApproved, ctx.MembershipId, now,
                    $"Action {row.Title} approved.", ct, "capa-action", row.ActionId);
            await uow.SaveChangesAsync(ct);
            await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.approved", "capa-action", row.ActionId,
                $"{row.Type};{row.Title}", ct);
            await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId,
                row.Type == CapaActionTypes.Preventive ? "capa.preventive-action.approved" : "capa.action.approved",
                row.CapaId, capa.Reference, capa.Status, $"{row.Title}", ct);
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.OwnerMembershipId,
                row.Type == CapaActionTypes.Preventive ? NotificationEvents.CapaPreventiveActionApproved : NotificationEvents.CapaActionAssigned,
                "capa-action", row.ActionId, capa.CaseId, ctx.MembershipId, $"approved:{row.ActionId}:{row.UpdatedAtUtc:O}", ct, uow);
        }
        else return Result<CapaActionView>.Fail(Errors.Validation("Decision must be Approve or Reject."));
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<CapaActionView>> AssignAsync(
        MembershipContext ctx, Guid actionId, CapaActionAssignRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var loaded = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaActionView>.Fail(loaded.Error);
        if (row.Status is CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)
            return Result<CapaActionView>.Fail(Errors.Conflict("Completed, cancelled or rejected actions cannot be reassigned."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        var owner = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, input.OwnerMembershipId, "Action owner", ct);
        if (owner.IsFailure) return Result<CapaActionView>.Fail(owner.Error);
        var reason = CapaSupport.Trim(input.Reason);
        if (reason.Length is < 3 or > 1000) return Result<CapaActionView>.Fail(Errors.Validation("Reassignment reason is required (3-1000 characters)."));
        var old = row.OwnerMembershipId;
        row.OwnerMembershipId = owner.Value; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateActionAsync(row, ct);
        await AddHistoryAsync(ctx.OrgId, row.ActionId, "owner-changed", ctx.MembershipId, row.UpdatedAtUtc, reason, $"{old}->{owner.Value}", ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.reassigned", "capa-action", row.ActionId,
            $"owner={owner.Value}", ct, reason: reason);
        await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, owner.Value,
            NotificationEvents.CapaActionAssigned, "capa-action", row.ActionId, loaded.Value.CaseId, ctx.MembershipId,
            $"assigned:{row.ActionId}:{row.UpdatedAtUtc:O}", ct, uow);
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<CapaActionView>> StartAsync(
        MembershipContext ctx, Guid actionId, CapaActionDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage") && !ctx.Has("capa.actions.approve")) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var loaded = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaActionView>.Fail(loaded.Error);
        if (row.Status is not (CapaActionStatuses.Approved or CapaActionStatuses.Reopened))
            return Result<CapaActionView>.Fail(Errors.Conflict($"Only an approved action can start (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        if (!await store.IsActiveMemberAsync(ctx.OrgId, row.OwnerMembershipId, ct))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action owner is not active; reassign the action before starting."));
        var deps = await BlockingDependenciesAsync(ctx.OrgId, row.ActionId, ct);
        if (deps.Count > 0)
            return Result<CapaActionView>.Fail(Errors.Conflict(
                "Action is blocked by unfinished prerequisites: " + string.Join(", ", deps.Select(d => $"{d.Title} ({d.Status})"))));
        var now = clock.UtcNow;
        row.Status = CapaActionStatuses.InProgress; row.ActualStartAtUtc = now; row.UpdatedAtUtc = now;
        await store.UpdateActionAsync(row, ct);
        await AddHistoryAsync(ctx.OrgId, row.ActionId, "started", ctx.MembershipId, now, null, null, ct);
        if (loaded.Value.Status is CapaStatuses.ActionPlanning or CapaStatuses.ActionPlanApproved or CapaStatuses.ActionsCompleted
            or CapaStatuses.EffectivenessPending or CapaStatuses.EffectivenessMonitoring or CapaStatuses.EffectivenessReview)
        {
            if (CapaStatusRules.CanTransition(loaded.Value.Status, CapaStatuses.ActionsInProgress))
                await CapaSupport.TransitionAsync(store, loaded.Value, CapaStatuses.ActionsInProgress, ctx.MembershipId, now,
                    $"Action {row.Title} implementation started.", ct, "capa-action", row.ActionId);
        }
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.started", "capa-action", row.ActionId, row.Title, ct);
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<CapaActionView>> BlockAsync(
        MembershipContext ctx, Guid actionId, CapaActionDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage") && !ctx.Has("capa.actions.approve")) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        if (row.Status is not (CapaActionStatuses.Approved or CapaActionStatuses.InProgress or CapaActionStatuses.Overdue))
            return Result<CapaActionView>.Fail(Errors.Conflict("Only an active action can be blocked."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        var reason = CapaSupport.Trim(input.Reason);
        if (reason.Length is < 3 or > 1000) return Result<CapaActionView>.Fail(Errors.Validation("Block reason is required (3-1000 characters)."));
        var now = clock.UtcNow;
        row.Status = CapaActionStatuses.Blocked; row.BlockedReason = reason; row.BlockedAtUtc = now;
        row.BlockedByMembershipId = ctx.MembershipId; row.UpdatedAtUtc = now;
        await store.UpdateActionAsync(row, ct);
        await AddHistoryAsync(ctx.OrgId, row.ActionId, "blocked", ctx.MembershipId, now, reason, null, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.blocked", "capa-action", row.ActionId, reason, ct, reason: reason);
        var capa = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capa.IsSuccess)
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.OwnerMembershipId,
                NotificationEvents.CapaActionBlocked, "capa-action", row.ActionId, capa.Value.CaseId,
                ctx.MembershipId, $"blocked:{row.ActionId}:{now:O}", ct, uow);
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<CapaActionView>> UnblockAsync(
        MembershipContext ctx, Guid actionId, CapaActionDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage") && !ctx.Has("capa.actions.approve")) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        if (row.Status != CapaActionStatuses.Blocked) return Result<CapaActionView>.Fail(Errors.Conflict("Only a blocked action can be unblocked."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        var note = CapaSupport.Trim(input.Note);
        if (note.Length is < 3 or > 1000) return Result<CapaActionView>.Fail(Errors.Validation("Unblock note is required (3-1000 characters)."));
        row.Status = row.ActualStartAtUtc.HasValue ? CapaActionStatuses.InProgress : CapaActionStatuses.Approved;
        row.BlockedReason = null; row.BlockedAtUtc = null; row.BlockedByMembershipId = null;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateActionAsync(row, ct);
        await AddHistoryAsync(ctx.OrgId, row.ActionId, "unblocked", ctx.MembershipId, row.UpdatedAtUtc, note, null, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.unblocked", "capa-action", row.ActionId, note, ct);
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<CapaActionView>> CompleteAsync(
        MembershipContext ctx, Guid actionId, CapaActionDecisionRequest input, CancellationToken ct = default)
    {
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        if (!ctx.Has("capa.manage") && ctx.MembershipId != row.OwnerMembershipId) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var loaded = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaActionView>.Fail(loaded.Error);
        if (row.Status is not (CapaActionStatuses.InProgress or CapaActionStatuses.Overdue))
            return Result<CapaActionView>.Fail(Errors.Conflict($"Only an in-progress or overdue action can complete (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        var note = CapaSupport.Trim(input.Note ?? input.Reason);
        if (note.Length is < 3 or > 2000) return Result<CapaActionView>.Fail(Errors.Validation("Completion note is required (3-2000 characters)."));
        var deps = await BlockingDependenciesAsync(ctx.OrgId, row.ActionId, ct);
        if (deps.Count > 0)
            return Result<CapaActionView>.Fail(Errors.Conflict(
                "Action cannot complete while prerequisites remain unfinished: " + string.Join(", ", deps.Select(d => $"{d.Title} ({d.Status})"))));
        if (row.ChangeType != CapaChangeTypes.None && row.ChangeStatus != CapaChangeStatuses.AppliedVerified)
            return Result<CapaActionView>.Fail(Errors.Conflict(
                "The operational change must be verified as approved/applied by its owning module before this action completes."));
        var coverage = ParseCoverage(row.PreventiveCoverageJson);
        if (coverage is { Count: > 0 } && coverage.Any(t => !string.Equals(t.Status, "Verified", StringComparison.OrdinalIgnoreCase)))
            return Result<CapaActionView>.Fail(Errors.Conflict(
                "Preventive action completion is blocked until every required target area is verified: " +
                string.Join(", ", coverage.Where(t => !string.Equals(t.Status, "Verified", StringComparison.OrdinalIgnoreCase)).Select(t => t.TargetLabel))));
        var evidence = (await store.ListEvidenceAsync(ctx.OrgId, row.CapaId, null, row.ActionId, ct))
            .Where(e => e.ActionId == row.ActionId).ToList();
        if (row.RequiresEvidence && evidence.Count == 0)
            return Result<CapaActionView>.Fail(Errors.Validation("Implementation evidence is required before this action can complete."));
        var now = clock.UtcNow;
        row.Status = CapaActionStatuses.Completed; row.CompletedAtUtc = now; row.CompletedByMembershipId = ctx.MembershipId;
        row.CompletionNote = note; row.UpdatedAtUtc = now;
        await store.UpdateActionAsync(row, ct);
        await AddHistoryAsync(ctx.OrgId, row.ActionId, "completed", ctx.MembershipId, now, note, $"evidence={evidence.Count}", ct);
        var allOthers = (await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct))
            .Where(a => a.ActionId != row.ActionId && a.Status is not (CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)).ToList();
        var allDone = allOthers.All(a => a.Status == CapaActionStatuses.Completed);
        if (allDone && loaded.Value.Status is CapaStatuses.ActionsInProgress or CapaStatuses.ActionPlanApproved or CapaStatuses.ActionPlanning)
        {
            if (CapaStatusRules.CanTransition(loaded.Value.Status, CapaStatuses.ActionsCompleted))
                await CapaSupport.TransitionAsync(store, loaded.Value, CapaStatuses.ActionsCompleted, ctx.MembershipId, now,
                    $"All required actions completed for {row.Title}.", ct, "capa-action", row.ActionId);
        }
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.completed", "capa-action", row.ActionId, note, ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.action.completed",
            row.CapaId, loaded.Value.Reference, loaded.Value.Status, $"{row.ActionId}", ct);
        await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.actions.approve",
            NotificationEvents.CapaActionCompleted, "capa-action", row.ActionId, loaded.Value.CaseId, ctx.MembershipId,
            $"completed:{row.ActionId}:{now:O}", ct, uow);
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<CapaActionView>> LinkEvidenceAsync(
        MembershipContext ctx, Guid actionId, CapaActionEvidenceRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage") && ctx.MembershipId != Guid.Empty) { /* owner permission checked after load */ }
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var capaForLink = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capaForLink.IsFailure) return Result<CapaActionView>.Fail(capaForLink.Error);
        if (!ctx.Has("capa.manage") && ctx.MembershipId != row.OwnerMembershipId)
            return Result<CapaActionView>.Fail(Errors.Forbidden());
        if (row.Status is CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)
            return Result<CapaActionView>.Fail(Errors.Conflict("Cancelled or rejected actions cannot gain evidence."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        var evidence = await store.GetEvidenceAsync(ctx.OrgId, input.EvidenceId, ct);
        if (evidence is null || evidence.CapaId != row.CapaId)
            return Result<CapaActionView>.Fail(Errors.Validation("Evidence must belong to this CAPA."));
        if (evidence.ActionId.HasValue && evidence.ActionId != actionId)
            return Result<CapaActionView>.Fail(Errors.Conflict("Evidence is already linked to a different action."));
        evidence.ActionId = actionId;
        await store.UpdateEvidenceAsync(evidence, ct);
        await AddHistoryAsync(ctx.OrgId, row.ActionId, "evidence-linked", ctx.MembershipId, clock.UtcNow,
            CapaSupport.BlankToNull(input.Note), $"evidence={evidence.EvidenceId}", ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.evidence-linked", "capa-action", row.ActionId,
            evidence.EvidenceId.ToString(), ct);
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<CapaActionView>> UpdateCoverageAsync(
        MembershipContext ctx, Guid actionId, CapaActionCoverageRequest input, CancellationToken ct = default)
    {
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var capaForCoverage = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capaForCoverage.IsFailure) return Result<CapaActionView>.Fail(capaForCoverage.Error);
        if (!ctx.Has("capa.manage") && ctx.MembershipId != row.OwnerMembershipId) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        if (row.Type != CapaActionTypes.Preventive) return Result<CapaActionView>.Fail(Errors.Validation("Coverage targets apply only to preventive actions."));
        if (row.Status is CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)
            return Result<CapaActionView>.Fail(Errors.Conflict("Coverage cannot change after the action is closed."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        var targets = input.Targets ?? [];
        if (targets.Count is < 1 or > 50) return Result<CapaActionView>.Fail(Errors.Validation("Provide 1-50 preventive coverage targets."));
        if (targets.Select(t => t.TargetKey.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != targets.Count)
            return Result<CapaActionView>.Fail(Errors.Validation("Coverage target keys must be unique."));
        foreach (var t in targets)
        {
            if (string.IsNullOrWhiteSpace(t.TargetKey) || t.TargetKey.Trim().Length > 120 || string.IsNullOrWhiteSpace(t.TargetLabel) || t.TargetLabel.Trim().Length > 200)
                return Result<CapaActionView>.Fail(Errors.Validation("Coverage targets require a key and label."));
            if (t.Status is not ("Pending" or "Verified"))
                return Result<CapaActionView>.Fail(Errors.Validation("Coverage target status must be Pending or Verified."));
            if (t.Status == "Verified" && (string.IsNullOrWhiteSpace(t.Note) || t.Note.Trim().Length < 3 || t.Note.Trim().Length > 500))
                return Result<CapaActionView>.Fail(Errors.Validation("A verified coverage target requires evidence/verification note (3-500 characters)."));
        }
        row.PreventiveCoverageJson = CapaSupport.Serialize(targets.Select(t => new
        {
            targetKey = t.TargetKey.Trim(), targetLabel = t.TargetLabel.Trim(), status = t.Status,
            note = CapaSupport.BlankToNull(t.Note)
        }).ToList());
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateActionAsync(row, ct);
        await AddHistoryAsync(ctx.OrgId, row.ActionId, "coverage-updated", ctx.MembershipId, row.UpdatedAtUtc, null,
            $"{targets.Count(t => t.Status == "Verified")}/{targets.Count} verified", ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.coverage-updated", "capa-action", row.ActionId,
            $"{targets.Count(t => t.Status == "Verified")}/{targets.Count}", ct);
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<IReadOnlyList<CapaActionDependencyView>>> ListDependenciesAsync(
        MembershipContext ctx, Guid actionId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaActionDependencyView>>.Fail(Errors.Forbidden());
        var action = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (action is null) return Result<IReadOnlyList<CapaActionDependencyView>>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var loaded = await LoadCapaAsync(ctx, action.CapaId, ct);
        if (loaded.IsFailure) return Result<IReadOnlyList<CapaActionDependencyView>>.Fail(loaded.Error);
        var deps = await store.ListDependenciesForActionAsync(ctx.OrgId, actionId, ct);
        var views = new List<CapaActionDependencyView>();
        foreach (var d in deps)
        {
            var target = await store.GetActionAsync(ctx.OrgId, d.DependsOnActionId, ct);
            views.Add(new CapaActionDependencyView(d.DependencyId, d.ActionId, d.DependsOnActionId,
                target?.Title, target?.Status, d.CreatedByMembershipId, d.CreatedAtUtc));
        }
        return Result<IReadOnlyList<CapaActionDependencyView>>.Ok(views);
    }

    // ---- Dependencies ----
    public async Task<Result<CapaActionDependencyView>> AddDependencyAsync(
        MembershipContext ctx, Guid actionId, CapaActionDependencyRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaActionDependencyView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionDependencyView>.Fail(writable.Error);
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionDependencyView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var loaded = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaActionDependencyView>.Fail(loaded.Error);
        if (row.Status is CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)
            return Result<CapaActionDependencyView>.Fail(Errors.Conflict("Final actions cannot gain dependencies."));
        if (input.DependsOnActionId == actionId || input.DependsOnActionId == Guid.Empty)
            return Result<CapaActionDependencyView>.Fail(Errors.Validation("An action cannot depend on itself."));
        var dependency = await store.GetActionAsync(ctx.OrgId, input.DependsOnActionId, ct);
        if (dependency is null || dependency.CapaId != row.CapaId)
            return Result<CapaActionDependencyView>.Fail(Errors.Validation("Dependency must be another action of this CAPA."));
        var existing = await store.ListDependenciesForCapaAsync(ctx.OrgId, row.CapaId, ct);
        if (existing.Any(d => d.ActionId == actionId && d.DependsOnActionId == input.DependsOnActionId))
            return Result<CapaActionDependencyView>.Fail(Errors.Conflict("This dependency already exists."));
        var graph = existing.GroupBy(d => d.ActionId).ToDictionary(g => g.Key, g => g.Select(d => d.DependsOnActionId).ToList());
        if (Reachable(graph, input.DependsOnActionId, actionId))
            return Result<CapaActionDependencyView>.Fail(Errors.Conflict("Dependency would create a circular action dependency."));
        var dep = new CapaActionDependency
        {
            DependencyId = Guid.NewGuid(), OrgId = ctx.OrgId, ActionId = actionId,
            DependsOnActionId = input.DependsOnActionId, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddDependencyAsync(dep, ct);
        await AddHistoryAsync(ctx.OrgId, actionId, "dependency-added", ctx.MembershipId, dep.CreatedAtUtc, input.Note, dependency.ActionId.ToString(), ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.dependency-added", "capa-action", actionId,
            dependency.ActionId.ToString(), ct);
        return Result<CapaActionDependencyView>.Ok(new CapaActionDependencyView(dep.DependencyId, dep.ActionId,
            dep.DependsOnActionId, dependency.Title, dependency.Status, dep.CreatedByMembershipId, dep.CreatedAtUtc));
    }

    public async Task<Result> RemoveDependencyAsync(
        MembershipContext ctx, Guid dependencyId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var dep = await store.GetDependencyAsync(ctx.OrgId, dependencyId, ct);
        if (dep is null) return Result.Fail(Errors.NotFound("capa-action-dependency", dependencyId.ToString()));
        var action = await store.GetActionAsync(ctx.OrgId, dep.ActionId, ct);
        if (action is null) return Result.Fail(Errors.NotFound("capa-action", dep.ActionId.ToString()));
        var loaded = await LoadCapaAsync(ctx, action.CapaId, ct);
        if (loaded.IsFailure) return Result.Fail(loaded.Error);
        if (action.Status is CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)
            return Result.Fail(Errors.Conflict("Final actions cannot remove dependencies."));
        await store.RemoveDependencyAsync(dep, ct);
        await AddHistoryAsync(ctx.OrgId, action.ActionId, "dependency-removed", ctx.MembershipId, clock.UtcNow, null, dep.DependsOnActionId.ToString(), ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.dependency-removed", "capa-action", action.ActionId,
            dependencyId.ToString(), ct);
        return Result.Ok();
    }

    private static bool Reachable(Dictionary<Guid, List<Guid>> graph, Guid from, Guid target)
    {
        var seen = new HashSet<Guid>();
        var stack = new Stack<Guid>([from]);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            if (!seen.Add(n)) continue;
            if (n == target) return true;
            if (graph.TryGetValue(n, out var next))
                foreach (var x in next) stack.Push(x);
        }
        return false;
    }

    private async Task<List<CapaAction>> BlockingDependenciesAsync(Guid orgId, Guid actionId, CancellationToken ct)
    {
        var deps = await store.ListDependenciesForActionAsync(orgId, actionId, ct);
        var blocking = new List<CapaAction>();
        foreach (var dep in deps)
        {
            var prereq = await store.GetActionAsync(orgId, dep.DependsOnActionId, ct);
            if (prereq is not null && prereq.Status != CapaActionStatuses.Completed) blocking.Add(prereq);
        }
        return blocking;
    }

    // ---- Deadline extensions ----
    public async Task<Result<CapaDeadlineExtensionView>> RequestExtensionAsync(
        MembershipContext ctx, Guid actionId, CapaDeadlineExtensionRequest input, CancellationToken ct = default)
    {
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaDeadlineExtensionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var capaForExt = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (capaForExt.IsFailure) return Result<CapaDeadlineExtensionView>.Fail(capaForExt.Error);
        if (!ctx.Has("capa.manage") && ctx.MembershipId != row.OwnerMembershipId) return Result<CapaDeadlineExtensionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDeadlineExtensionView>.Fail(writable.Error);
        if (row.Status is CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)
            return Result<CapaDeadlineExtensionView>.Fail(Errors.Conflict("Final actions cannot extend their deadline."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaDeadlineExtensionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        if (!row.DueDate.HasValue) return Result<CapaDeadlineExtensionView>.Fail(Errors.Validation("Action has no due date to extend."));
        if (input.RequestedDueDate <= row.DueDate.Value)
            return Result<CapaDeadlineExtensionView>.Fail(Errors.Validation("Requested due date must be after the current due date."));
        var reason = CapaSupport.Trim(input.Reason);
        if (reason.Length is < 5 or > 1000) return Result<CapaDeadlineExtensionView>.Fail(Errors.Validation("Extension reason is required (5-1000 characters)."));
        var now = clock.UtcNow;
        var extension = new CapaDeadlineExtension
        {
            ExtensionId = Guid.NewGuid(), OrgId = ctx.OrgId, ActionId = actionId,
            PreviousDueDate = row.DueDate.Value, RequestedDueDate = input.RequestedDueDate,
            Reason = reason, RequestedByMembershipId = ctx.MembershipId, RequestedAtUtc = now,
            Status = CapaDeadlineExtensionStatuses.Pending
        };
        await store.AddDeadlineExtensionAsync(extension, ct);
        await AddHistoryAsync(ctx.OrgId, actionId, "deadline-extension-requested", ctx.MembershipId, now, reason,
            $"{extension.PreviousDueDate:yyyy-MM-dd}->{extension.RequestedDueDate:yyyy-MM-dd}", ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.extension-requested", "capa-action", actionId,
            $"{extension.PreviousDueDate:yyyy-MM-dd}->{extension.RequestedDueDate:yyyy-MM-dd}", ct, reason: reason);
        var capa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.actions.approve",
            NotificationEvents.CapaActionAssigned, "capa-action", actionId, capa?.CaseId, ctx.MembershipId,
            $"extension-request:{extension.ExtensionId}", ct, uow);
        return Result<CapaDeadlineExtensionView>.Ok(ToExtensionView(extension));
    }

    public async Task<Result<CapaDeadlineExtensionView>> DecideExtensionAsync(
        MembershipContext ctx, Guid extensionId, CapaDeadlineExtensionDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.actions.approve")) return Result<CapaDeadlineExtensionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDeadlineExtensionView>.Fail(writable.Error);
        var ext = await store.GetDeadlineExtensionAsync(ctx.OrgId, extensionId, ct);
        if (ext is null) return Result<CapaDeadlineExtensionView>.Fail(Errors.NotFound("capa-deadline-extension", extensionId.ToString()));
        if (ext.Status != CapaDeadlineExtensionStatuses.Pending)
            return Result<CapaDeadlineExtensionView>.Fail(Errors.Conflict("Only a pending extension request can be decided."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, ext.RowVersion))
            return Result<CapaDeadlineExtensionView>.Fail(Errors.Conflict("Extension request changed concurrently; refresh and retry."));
        if (ext.RequestedByMembershipId == ctx.MembershipId && !ctx.IsOwner)
            return Result<CapaDeadlineExtensionView>.Fail(Errors.Forbidden("Deadline extension approval requires a reviewer other than the requester."));
        var action = await store.GetActionAsync(ctx.OrgId, ext.ActionId, ct);
        if (action is null) return Result<CapaDeadlineExtensionView>.Fail(Errors.NotFound("capa-action", ext.ActionId.ToString()));
        var capaForExtDecision = await LoadCapaAsync(ctx, action.CapaId, ct);
        if (capaForExtDecision.IsFailure) return Result<CapaDeadlineExtensionView>.Fail(capaForExtDecision.Error);
        if (action.Status is CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)
            return Result<CapaDeadlineExtensionView>.Fail(Errors.Conflict("Final actions cannot extend their deadline."));
        var decision = CapaSupport.BlankToNull(input.Decision);
        var now = clock.UtcNow;
        if (string.Equals(decision, "Approve", StringComparison.OrdinalIgnoreCase))
        {
            if (action.DueDate != ext.PreviousDueDate)
                return Result<CapaDeadlineExtensionView>.Fail(Errors.Conflict("Action due date changed since the extension was requested."));
            action.DueDate = ext.RequestedDueDate;
            if (action.Status == CapaActionStatuses.Overdue)
                action.Status = action.ActualStartAtUtc.HasValue ? CapaActionStatuses.InProgress : CapaActionStatuses.Approved;
            action.UpdatedAtUtc = now;
            await store.UpdateActionAsync(action, ct);
            await AddHistoryAsync(ctx.OrgId, action.ActionId, "deadline-extended", ctx.MembershipId, now,
                ext.Reason, $"{ext.PreviousDueDate:yyyy-MM-dd}->{ext.RequestedDueDate:yyyy-MM-dd}", ct);
            ext.Status = CapaDeadlineExtensionStatuses.Approved;
        }
        else if (string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(input.Note)) return Result<CapaDeadlineExtensionView>.Fail(Errors.Validation("Rejection note is required."));
            ext.Status = CapaDeadlineExtensionStatuses.Rejected;
            await AddHistoryAsync(ctx.OrgId, action.ActionId, "deadline-extension-rejected", ctx.MembershipId, now, input.Note, null, ct);
        }
        else return Result<CapaDeadlineExtensionView>.Fail(Errors.Validation("Decision must be Approve or Reject."));
        ext.DecidedByMembershipId = ctx.MembershipId; ext.DecidedAtUtc = now; ext.DecisionNote = CapaSupport.BlankToNull(input.Note);
        await store.UpdateDeadlineExtensionAsync(ext, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.extension-decided", "capa-action", action.ActionId,
            $"{ext.Status};{ext.RequestedDueDate:yyyy-MM-dd}", ct);
        await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, ext.RequestedByMembershipId,
            NotificationEvents.CapaActionAssigned, "capa-action", action.ActionId, null, ctx.MembershipId,
            $"extension-decided:{ext.ExtensionId}:{ext.Status}", ct, uow);
        return Result<CapaDeadlineExtensionView>.Ok(ToExtensionView(ext));
    }

    public async Task<Result<IReadOnlyList<CapaDeadlineExtensionView>>> ListExtensionsAsync(
        MembershipContext ctx, Guid actionId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaDeadlineExtensionView>>.Fail(Errors.Forbidden());
        var action = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (action is null) return Result<IReadOnlyList<CapaDeadlineExtensionView>>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var loaded = await LoadCapaAsync(ctx, action.CapaId, ct);
        if (loaded.IsFailure) return Result<IReadOnlyList<CapaDeadlineExtensionView>>.Fail(loaded.Error);
        var rows = await store.ListDeadlineExtensionsAsync(ctx.OrgId, actionId, ct);
        return Result<IReadOnlyList<CapaDeadlineExtensionView>>.Ok(rows.Select(ToExtensionView).ToList());
    }

    // ---- Change verification ----
    public async Task<Result<CapaActionView>> VerifyChangeAsync(
        MembershipContext ctx, Guid actionId, CapaActionChangeVerifyRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage") && !ctx.Has("capa.actions.approve")) return Result<CapaActionView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaActionView>.Fail(writable.Error);
        var row = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (row is null) return Result<CapaActionView>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var loaded = await LoadCapaAsync(ctx, row.CapaId, ct);
        if (loaded.IsFailure) return Result<CapaActionView>.Fail(loaded.Error);
        if (row.ChangeType == CapaChangeTypes.None)
            return Result<CapaActionView>.Fail(Errors.Validation("This action has no operational change to verify."));
        if (row.Status is CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected or CapaActionStatuses.Completed)
            return Result<CapaActionView>.Fail(Errors.Conflict("Change verification is not available for a final action."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaActionView>.Fail(Errors.Conflict("Action changed concurrently; refresh and retry."));
        var verification = await changeVerifier.VerifyAsync(ctx.OrgId, row.ChangeType, row.ChangeTargetId,
            row.ChangeTargetReference, ct);
        var now = clock.UtcNow;
        if (!verification.Verified)
        {
            row.ChangeStatus = CapaChangeStatuses.Failed;
            row.ChangeFailureReason = verification.Summary;
            row.UpdatedAtUtc = now;
            await store.UpdateActionAsync(row, ct);
            await AddHistoryAsync(ctx.OrgId, row.ActionId, "change-verification-failed", ctx.MembershipId, now,
                verification.Summary, verification.Status, ct);
            await uow.SaveChangesAsync(ct);
            await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.change-verification-failed", "capa-action",
                row.ActionId, verification.Summary, ct, "failure");
            return Result<CapaActionView>.Fail(Errors.Conflict(
                "Owning module did not verify the change as active: " + verification.Summary));
        }
        row.ChangeStatus = CapaChangeStatuses.AppliedVerified;
        row.ChangeVerifiedAtUtc = now; row.ChangeVerifiedByMembershipId = ctx.MembershipId;
        row.ChangeFailureReason = null;
        if (!string.IsNullOrWhiteSpace(verification.TargetReference) && string.IsNullOrWhiteSpace(row.ChangeTargetReference))
            row.ChangeTargetReference = verification.TargetReference;
        row.UpdatedAtUtc = now;
        await store.UpdateActionAsync(row, ct);
        await AddHistoryAsync(ctx.OrgId, row.ActionId, "change-verified", ctx.MembershipId, now,
            CapaSupport.BlankToNull(input.Note) ?? verification.Summary, verification.TargetReference, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.action.change-verified", "capa-action", row.ActionId,
            $"{row.ChangeType};{verification.TargetReference ?? row.ChangeTargetId?.ToString()}", ct);
        var all = await store.ListActionsAsync(ctx.OrgId, row.CapaId, null, ct);
        return Result<CapaActionView>.Ok((await ToActionViewsAsync(ctx.OrgId, row.CapaId, all, ct)).First(a => a.ActionId == row.ActionId));
    }

    public async Task<Result<IReadOnlyList<CapaActionHistoryView>>> ListHistoryAsync(
        MembershipContext ctx, Guid actionId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaActionHistoryView>>.Fail(Errors.Forbidden());
        var action = await store.GetActionAsync(ctx.OrgId, actionId, ct);
        if (action is null) return Result<IReadOnlyList<CapaActionHistoryView>>.Fail(Errors.NotFound("capa-action", actionId.ToString()));
        var loaded = await LoadCapaAsync(ctx, action.CapaId, ct);
        if (loaded.IsFailure) return Result<IReadOnlyList<CapaActionHistoryView>>.Fail(loaded.Error);
        var rows = await store.ListActionHistoryAsync(ctx.OrgId, actionId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.ActorMembershipId).ToList(), ct);
        return Result<IReadOnlyList<CapaActionHistoryView>>.Ok(rows.Select(h => new CapaActionHistoryView(
            h.HistoryId, h.ActionId, h.Action, h.ActorMembershipId, names.GetValueOrDefault(h.ActorMembershipId),
            h.OccurredAtUtc, h.Reason, h.DetailsJson)).ToList());
    }

    // ---- Validation/helpers ----
    private sealed record ValidatedAction(
        string Category, string Title, string Description, string ExpectedOutcome, string Rationale,
        Guid OwnerId, Guid? DepartmentOrgUnitId, Guid? WorkcellId, string TargetScope, string AffectedJson,
        string Priority, bool RequiresEvidence, string ChangeType, string? ChangePlanJson, string? CoverageJson);

    private static readonly JsonSerializerOptions Json = CapaSupport.Json;

    private async Task<Result<ValidatedAction>> ValidateInputAsync(
        MembershipContext ctx, CapaRecord capa, CapaActionInput input, CancellationToken ct, CapaAction? existing = null)
    {
        var category = CapaActionCategories.All.FirstOrDefault(c => string.Equals(c, input.Category?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (category is null) return Result<ValidatedAction>.Fail(Errors.Validation("Unknown action category."));
        var title = CapaSupport.Trim(input.Title);
        var description = CapaSupport.Trim(input.Description);
        var expected = CapaSupport.Trim(input.ExpectedOutcome);
        var rationale = CapaSupport.Trim(input.Rationale);
        if (title.Length is < 5 or > 200) return Result<ValidatedAction>.Fail(Errors.Validation("Action title is required (5-200 characters)."));
        if (description.Length is < 10 or > 2000) return Result<ValidatedAction>.Fail(Errors.Validation("Action description must state what will change (10-2000 characters)."));
        if (expected.Length is < 5 or > 1000) return Result<ValidatedAction>.Fail(Errors.Validation("Expected outcome is required (5-1000 characters)."));
        if (rationale.Length is < 8 or > 1500) return Result<ValidatedAction>.Fail(Errors.Validation("Action rationale is required (8-1500 characters)."));
        var owner = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, input.OwnerMembershipId, "Action owner", ct);
        if (owner.IsFailure) return Result<ValidatedAction>.Fail(owner.Error);
        var targetScope = CapaSupport.Trim(input.TargetScope);
        if (targetScope.Length is < 3 or > 300) return Result<ValidatedAction>.Fail(Errors.Validation("Target scope is required (3-300 characters)."));
        var affected = (input.AffectedRecordIds ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct().ToList();
        if (affected.Count > 100 || affected.Any(s => s.Length > 300))
            return Result<ValidatedAction>.Fail(Errors.Validation("Affected records allow at most 100 entries of 300 characters."));
        var priority = CapaSupport.NormalizePriorityOrNull(input.Priority);
        if (!string.IsNullOrWhiteSpace(input.Priority) && priority is null)
            return Result<ValidatedAction>.Fail(Errors.Validation("Priority must be Low, Medium, High or Urgent."));
        priority ??= existing?.Priority ?? CapaPriorities.Medium;
        if (input.TargetStartDate.HasValue && input.DueDate.HasValue && input.DueDate < input.TargetStartDate)
            return Result<ValidatedAction>.Fail(Errors.Validation("Due date cannot precede target start date."));
        if (input.DueDate.HasValue && input.DueDate < DateOnly.FromDateTime(clock.UtcNow.UtcDateTime))
            return Result<ValidatedAction>.Fail(Errors.Validation("Due date cannot be in the past."));
        if (input.TargetStartDate.HasValue && input.TargetStartDate < DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.AddDays(-1)))
            return Result<ValidatedAction>.Fail(Errors.Validation("Target start date cannot be in the past."));
        if (input.PreventiveCoverage.HasValue && input.PreventiveCoverage.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
        {
            var targets = ParseCoverage(input.PreventiveCoverage.Value.GetRawText());
            if (targets is null) return Result<ValidatedAction>.Fail(Errors.Validation("Preventive coverage must be an array of targets."));
            if (targets.Count is < 1 or > 50) return Result<ValidatedAction>.Fail(Errors.Validation("Preventive coverage allows 1-50 target areas."));
            if (targets.Select(t => t.TargetKey.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != targets.Count)
                return Result<ValidatedAction>.Fail(Errors.Validation("Coverage target keys must be unique."));
            foreach (var target in targets)
            {
                if (string.IsNullOrWhiteSpace(target.TargetKey) || target.TargetKey.Trim().Length > 120 || string.IsNullOrWhiteSpace(target.TargetLabel) || target.TargetLabel.Trim().Length > 200)
                    return Result<ValidatedAction>.Fail(Errors.Validation("Coverage targets require key and label."));
                if (target.Status is not ("Pending" or "Verified"))
                    return Result<ValidatedAction>.Fail(Errors.Validation("Coverage target status must be Pending or Verified."));
                if (target.Status == "Verified" && (string.IsNullOrWhiteSpace(target.Note) || target.Note.Trim().Length < 3))
                    return Result<ValidatedAction>.Fail(Errors.Validation("Verified coverage target requires verification note."));
            }
        }
        var changeType = CapaChangeTypes.All.FirstOrDefault(t => string.Equals(t, input.ChangeType?.Trim() ?? CapaChangeTypes.None, StringComparison.OrdinalIgnoreCase));
        if (changeType is null) return Result<ValidatedAction>.Fail(Errors.Validation("Unknown change type."));
        string? changePlanJson = null;
        if (changeType != CapaChangeTypes.None)
        {
            if (!input.ChangeTargetId.HasValue && string.IsNullOrWhiteSpace(input.ChangeTargetReference))
                return Result<ValidatedAction>.Fail(Errors.Validation("A change action requires an owning target id or reference."));
            if (!input.ChangePlan.HasValue || input.ChangePlan.Value.ValueKind != JsonValueKind.Object)
                return Result<ValidatedAction>.Fail(Errors.Validation("A change action requires a structured change plan."));
            if (!TryProp(input.ChangePlan.Value, "proposedChange", out var pc) || pc.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(pc.GetString()))
                return Result<ValidatedAction>.Fail(Errors.Validation("Change plan requires proposedChange."));
            if (!TryProp(input.ChangePlan.Value, "verificationRequirements", out var vr) || vr.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(vr.GetString()))
                return Result<ValidatedAction>.Fail(Errors.Validation("Change plan requires verificationRequirements."));
            changePlanJson = input.ChangePlan.Value.GetRawText();
            if (changePlanJson.Length > 50_000) return Result<ValidatedAction>.Fail(Errors.Validation("Change plan exceeds the structured size limit."));
        }
        if (changeType != CapaChangeTypes.None && input.RequiresEvidence == false)
            return Result<ValidatedAction>.Fail(Errors.Validation("Operational change actions require implementation evidence."));
        if (existing is not null && existing.Type == CapaActionTypes.Preventive && string.IsNullOrWhiteSpace(rationale))
            return Result<ValidatedAction>.Fail(Errors.Validation("Preventive action requires documented exposure/similarity rationale."));
        return Result<ValidatedAction>.Ok(new ValidatedAction(category, title, description, expected, rationale,
            owner.Value, input.DepartmentOrgUnitId, input.WorkcellId, targetScope,
            CapaSupport.SerializeStringList(affected), priority!, input.RequiresEvidence ?? true, changeType!,
            changePlanJson, input.PreventiveCoverage.HasValue
                ? input.PreventiveCoverage.Value.GetRawText() : null));
    }

    private static bool TryProp(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.TryGetProperty(name, out value)) return true;
        foreach (var p in obj.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) { value = p.Value; return true; }
        value = default; return false;
    }

    private sealed record CoverageTargetDto(string TargetKey, string TargetLabel, string Status, string? Note);

    private static List<CoverageTargetDto>? ParseCoverage(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
            var list = new List<CoverageTargetDto>();
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) return null;
                string key = "", label = "", status = "";
                foreach (var p in item.EnumerateObject())
                {
                    if (string.Equals(p.Name, "targetKey", StringComparison.OrdinalIgnoreCase)) key = p.Value.GetString() ?? "";
                    else if (string.Equals(p.Name, "targetLabel", StringComparison.OrdinalIgnoreCase)) label = p.Value.GetString() ?? "";
                    else if (string.Equals(p.Name, "status", StringComparison.OrdinalIgnoreCase)) status = p.Value.GetString() ?? "";
                }
                string? note = null;
                foreach (var p in item.EnumerateObject())
                    if (string.Equals(p.Name, "note", StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.String) note = p.Value.GetString();
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(status)) return null;
                list.Add(new CoverageTargetDto(key.Trim(), label.Trim(), status.Trim(), note));
            }
            return list;
        }
        catch (JsonException) { return null; }
    }

    private async Task AddHistoryAsync(Guid orgId, Guid actionId, string action, Guid actorMembershipId,
        DateTimeOffset occurredAtUtc, string? reason, string? detailsJson, CancellationToken ct)
    {
        await store.AddActionHistoryAsync(new CapaActionHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = orgId, ActionId = actionId, Action = action,
            ActorMembershipId = actorMembershipId, OccurredAtUtc = occurredAtUtc,
            Reason = CapaSupport.BlankToNull(reason), DetailsJson = detailsJson
        }, ct);
    }

    private static CapaDeadlineExtensionView ToExtensionView(CapaDeadlineExtension e) => new(
        e.ExtensionId, e.ActionId, e.PreviousDueDate, e.RequestedDueDate, e.Reason,
        e.RequestedByMembershipId, e.RequestedAtUtc, e.Status, e.DecidedByMembershipId,
        e.DecidedAtUtc, e.DecisionNote, RowVersionCodec.ToToken(e.RowVersion) ?? string.Empty);

    private async Task<IReadOnlyList<CapaActionView>> ToActionViewsAsync(
        Guid orgId, Guid capaId, IReadOnlyList<CapaAction> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var allActions = await store.ListActionsAsync(orgId, capaId, null, ct);
        var actionById = allActions.ToDictionary(a => a.ActionId);
        var approvals = await store.ListActionApprovalsForCapaAsync(orgId, capaId, ct);
        var deps = await store.ListDependenciesForCapaAsync(orgId, capaId, ct);
        var evidence = await store.ListEvidenceAsync(orgId, capaId, null, null, ct);
        var memberIds = rows.SelectMany(r => new[] { r.OwnerMembershipId, r.CreatedByMembershipId, r.CompletedByMembershipId ?? Guid.Empty,
                r.ChangeVerifiedByMembershipId ?? Guid.Empty, r.BlockedByMembershipId ?? Guid.Empty })
            .Concat(approvals.Select(a => a.ReviewerMembershipId)).ToList();
        var names = await store.GetMemberNamesAsync(orgId, memberIds, ct);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var approvalByAction = approvals.GroupBy(a => a.ActionId).ToDictionary(g => g.Key, g => g
            .OrderByDescending(a => a.DecidedAtUtc).Select(a => new CapaActionApprovalView(
                a.ApprovalId, a.ActionId, a.Decision, a.ReviewerMembershipId,
                names.GetValueOrDefault(a.ReviewerMembershipId), a.DecidedAtUtc, a.Reason, a.ActionStatusSnapshot)).ToList());
        var depByAction = deps.GroupBy(d => d.ActionId).ToDictionary(g => g.Key, g => g.Select(d =>
        {
            actionById.TryGetValue(d.DependsOnActionId, out var target);
            return new CapaActionDependencyView(d.DependencyId, d.ActionId, d.DependsOnActionId,
                target?.Title, target?.Status, d.CreatedByMembershipId, d.CreatedAtUtc);
        }).ToList());
        var coverageMap = new Dictionary<Guid, JsonElement?>();
        foreach (var r in rows)
        {
            coverageMap[r.ActionId] = string.IsNullOrWhiteSpace(r.PreventiveCoverageJson)
                ? null : CapaSupport.ParseElement(r.PreventiveCoverageJson);
        }
        var views = new List<CapaActionView>();
        foreach (var r in rows)
        {
            var actionDeps = depByAction.GetValueOrDefault(r.ActionId) ?? [];
            var isOverdue = r.DueDate.HasValue && r.DueDate < today
                && r.Status is not (CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected);
            var blockedByDep = actionDeps.Any(d => d.DependsOnStatus != CapaActionStatuses.Completed);
            var blockedByChange = r.ChangeType != CapaChangeTypes.None && r.ChangeStatus != CapaChangeStatuses.AppliedVerified;
            views.Add(new CapaActionView(
                r.ActionId, r.CapaId, r.RootCauseId, r.Type, r.Category, r.Title, r.Description,
                r.ExpectedOutcome, r.Rationale, r.OwnerMembershipId, names.GetValueOrDefault(r.OwnerMembershipId),
                r.DepartmentOrgUnitId, r.WorkcellId, r.TargetScope, CapaSupport.ParseStringList(r.AffectedRecordIdsJson),
                r.Priority, r.TargetStartDate, r.OriginalDueDate, r.DueDate, r.ActualStartAtUtc, r.CompletedAtUtc,
                r.CompletedByMembershipId, r.CompletionNote, r.RequiresEvidence, r.Status, r.BlockedReason,
                r.BlockedAtUtc, r.ChangeType, r.ChangeTargetId, r.ChangeTargetReference,
                r.ChangePlanJson is null ? null : CapaSupport.ParseElement(r.ChangePlanJson), r.ChangeStatus,
                r.ChangeVerifiedAtUtc, r.ChangeFailureReason, coverageMap.GetValueOrDefault(r.ActionId),
                evidence.Where(e => e.ActionId == r.ActionId).Select(e => e.EvidenceId).ToList(),
                approvalByAction.GetValueOrDefault(r.ActionId) ?? [], actionDeps, isOverdue,
                blockedByDep, blockedByChange, r.CreatedByMembershipId, r.CreatedAtUtc, r.UpdatedAtUtc,
                RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty));
        }
        return views;
    }
}
