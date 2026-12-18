// Module 08: immediate containment actions. Quality holds are executed by
// Module 07's authoritative hold workflow (which also mirrors the legacy hold);
// completion verifies the owning module's operational result instead of trusting
// a status flag. A CAPA status change never releases a quality hold.

using System.Data;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Capa.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Application.Quality;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Capa;

public sealed class CapaContainmentService(
    ICapaStore store,
    IAdvancedQualityStore qualityStore,
    QualityPlanHoldService qualityHolds,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<CapaContainmentView>>> ListAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaContainmentView>>.Fail(Errors.Forbidden());
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<IReadOnlyList<CapaContainmentView>>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<IReadOnlyList<CapaContainmentView>>.Fail(branchDenied);
        var rows = await store.ListContainmentsAsync(ctx.OrgId, capaId, ct);
        return Result<IReadOnlyList<CapaContainmentView>>.Ok(await ToViewsAsync(ctx.OrgId, rows, ct));
    }

    public async Task<Result<CapaContainmentView>> GetAsync(
        MembershipContext ctx, Guid containmentId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaContainmentView>.Fail(Errors.Forbidden());
        var row = await store.GetContainmentAsync(ctx.OrgId, containmentId, ct);
        if (row is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa-containment", containmentId.ToString()));
        var ownerCapa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        var branchDenied = ownerCapa is null ? Errors.NotFound("capa", row.CapaId.ToString()) : CapaSupport.BranchDenial(ctx, ownerCapa);
        if (branchDenied is not null) return Result<CapaContainmentView>.Fail(branchDenied);
        return Result<CapaContainmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaContainmentView>> CreateAsync(
        MembershipContext ctx, Guid capaId, CapaContainmentInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaContainmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaContainmentView>.Fail(writable.Error);
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (settings is { Enabled: false }) return Result<CapaContainmentView>.Fail(Errors.Conflict("CAPA management is disabled for this organization."));
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaContainmentView>.Fail(branchDenied);
        if (!CapaStatuses.IsOpen(capa.Status) || capa.Status is CapaStatuses.Draft or CapaStatuses.Rejected or CapaStatuses.Cancelled)
            return Result<CapaContainmentView>.Fail(Errors.Conflict("Containment can only be added to a submitted open CAPA."));
        var validated = await ValidateInputAsync(ctx.OrgId, capa, input, ct);
        if (validated.IsFailure) return Result<CapaContainmentView>.Fail(validated.Error);
        var v = validated.Value;
        var existing = await store.ListContainmentsAsync(ctx.OrgId, capaId, ct);
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var interval = settings?.ContainmentReviewIntervalDays ?? 30;
        var nextReview = input.ReviewDate ?? today.AddDays(interval);
        if (nextReview < today) return Result<CapaContainmentView>.Fail(Errors.Validation("Containment review date cannot be in the past."));
        var row = new CapaContainmentAction
        {
            ContainmentId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId,
            Reference = $"CONT-{capa.Reference}-{existing.Count + 1:00}", Description = v.Description,
            TargetScope = v.TargetScope, AffectedRecordIdsJson = v.AffectedJson,
            OwnerMembershipId = v.OwnerId, Priority = v.Priority, Status = CapaContainmentStatuses.Proposed,
            RequiredApproval = v.RequiredApproval, IntegrationType = v.IntegrationType,
            CaseId = v.CaseId, IntegrationTargetId = v.IntegrationTargetId,
            EvidenceIdsJson = v.EvidenceJson, TargetCompletionDate = input.TargetCompletionDate,
            ReviewDate = nextReview, NextReviewDate = nextReview,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddContainmentAsync(row, ct);
        if (capa.Status == CapaStatuses.UnderInitialReview)
            await CapaSupport.TransitionAsync(store, capa, CapaStatuses.ContainmentRequired, ctx.MembershipId, now,
                $"Containment action {row.Reference} requires control.", ct, "capa-containment", row.ContainmentId);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.containment.created", "capa", capaId,
            $"{row.Reference};{row.IntegrationType};status={row.Status}", ct);
        await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.OwnerMembershipId,
            NotificationEvents.CapaContainmentCreated, "capa-containment", row.ContainmentId, capa.CaseId,
            ctx.MembershipId, $"created:{row.ContainmentId}", ct, uow);
        if (row.RequiredApproval)
            await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.containment.approve",
                NotificationEvents.CapaContainmentCreated, "capa-containment", row.ContainmentId, capa.CaseId,
                ctx.MembershipId, $"approval:{row.ContainmentId}", ct, uow);
        return Result<CapaContainmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaContainmentView>> UpdateAsync(
        MembershipContext ctx, Guid containmentId, CapaContainmentInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaContainmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaContainmentView>.Fail(writable.Error);
        var row = await store.GetContainmentAsync(ctx.OrgId, containmentId, ct);
        if (row is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa-containment", containmentId.ToString()));
        if (row.Status is not (CapaContainmentStatuses.Proposed or CapaContainmentStatuses.PendingApproval))
            return Result<CapaContainmentView>.Fail(Errors.Conflict("Only a proposed containment action can be edited."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaContainmentView>.Fail(Errors.Conflict("Containment action changed concurrently; refresh and retry."));
        var capa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        if (capa is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa", row.CapaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaContainmentView>.Fail(branchDenied);
        if (!CapaStatuses.IsOpen(capa.Status)) return Result<CapaContainmentView>.Fail(Errors.Conflict("Closed CAPAs cannot edit containment."));
        var validated = await ValidateInputAsync(ctx.OrgId, capa, input, ct);
        if (validated.IsFailure) return Result<CapaContainmentView>.Fail(validated.Error);
        var v = validated.Value;
        row.Description = v.Description; row.TargetScope = v.TargetScope;
        row.AffectedRecordIdsJson = v.AffectedJson; row.OwnerMembershipId = v.OwnerId;
        row.Priority = v.Priority; row.RequiredApproval = v.RequiredApproval;
        row.IntegrationType = v.IntegrationType; row.CaseId = v.CaseId;
        row.IntegrationTargetId = v.IntegrationTargetId; row.EvidenceIdsJson = v.EvidenceJson;
        row.TargetCompletionDate = input.TargetCompletionDate;
        row.ReviewDate = input.ReviewDate ?? row.ReviewDate; row.NextReviewDate = row.ReviewDate;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateContainmentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.containment.updated", "capa-containment", row.ContainmentId, row.Reference, ct);
        return Result<CapaContainmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaContainmentView>> ApproveAsync(
        MembershipContext ctx, Guid containmentId, CapaContainmentDecisionRequest input, CancellationToken ct = default)
    {
        var row = await store.GetContainmentAsync(ctx.OrgId, containmentId, ct);
        if (row is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa-containment", containmentId.ToString()));
        if (!ctx.Has("capa.containment.approve") && !(row.RequiredApproval == false && ctx.Has("capa.manage")))
            return Result<CapaContainmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaContainmentView>.Fail(writable.Error);
        if (row.Status is not (CapaContainmentStatuses.Proposed or CapaContainmentStatuses.PendingApproval))
            return Result<CapaContainmentView>.Fail(Errors.Conflict($"Only a proposed containment action can be approved (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaContainmentView>.Fail(Errors.Conflict("Containment action changed concurrently; refresh and retry."));
        if (row.CreatedByMembershipId == ctx.MembershipId && row.RequiredApproval && !ctx.IsOwner)
            return Result<CapaContainmentView>.Fail(Errors.Forbidden("Containment approval requires a reviewer other than the creator."));
        var capa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        if (capa is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa", row.CapaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaContainmentView>.Fail(branchDenied);
        if (!CapaStatuses.IsOpen(capa.Status)) return Result<CapaContainmentView>.Fail(Errors.Conflict("Closed CAPAs cannot approve containment."));

        if (row.IntegrationType == CapaContainmentIntegrationTypes.QualityHold)
        {
            if (!row.CaseId.HasValue) return Result<CapaContainmentView>.Fail(Errors.Validation("Quality hold containment requires a case."));
            await using var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            // Module 07 is authoritative: its own permission, branch and prior-hold checks apply.
            if (!ctx.Has("quality.inspect"))
                return Result<CapaContainmentView>.Fail(Errors.Forbidden(
                    "Approving a quality-hold containment requires quality.inspect because the hold is executed by Module 07."));
            var hold = await qualityHolds.CreateAsync(ctx, new CreatePlanHoldRequest(
                row.CaseId.Value, null, null, "Case", row.CaseId.Value,
                $"CAPA {capa.Reference} containment: {row.Description}",
                $"Containment {row.Reference} requires review before release: {row.TargetScope}",
                row.OwnerMembershipId), ct);
            if (hold.IsFailure) return Result<CapaContainmentView>.Fail(hold.Error);
            row.LinkedQualityHoldId = hold.Value.HoldId;
            row.IntegrationTargetId = hold.Value.HoldId;
            row.Status = CapaContainmentStatuses.Approved;
            row.UpdatedAtUtc = clock.UtcNow;
            await store.UpdateContainmentAsync(row, ct);
            if (capa.Status == CapaStatuses.ContainmentRequired)
                await CapaSupport.TransitionAsync(store, capa, CapaStatuses.ContainmentInProgress, ctx.MembershipId,
                    row.UpdatedAtUtc, $"Containment {row.Reference} approved; quality hold applied.", ct,
                    "capa-containment", row.ContainmentId);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        else
        {
            row.Status = CapaContainmentStatuses.Approved; row.UpdatedAtUtc = clock.UtcNow;
            await store.UpdateContainmentAsync(row, ct);
            if (capa.Status == CapaStatuses.ContainmentRequired)
                await CapaSupport.TransitionAsync(store, capa, CapaStatuses.ContainmentInProgress, ctx.MembershipId,
                    row.UpdatedAtUtc, $"Containment {row.Reference} approved.", ct, "capa-containment", row.ContainmentId);
            await uow.SaveChangesAsync(ct);
        }
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.containment.approved", "capa-containment",
            row.ContainmentId, row.Reference, ct);
        await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.OwnerMembershipId,
            NotificationEvents.CapaContainmentCreated, "capa-containment", row.ContainmentId, capa.CaseId,
            ctx.MembershipId, $"approved:{row.ContainmentId}", ct, uow);
        return Result<CapaContainmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaContainmentView>> RejectAsync(
        MembershipContext ctx, Guid containmentId, CapaContainmentDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.containment.approve")) return Result<CapaContainmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaContainmentView>.Fail(writable.Error);
        var row = await store.GetContainmentAsync(ctx.OrgId, containmentId, ct);
        if (row is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa-containment", containmentId.ToString()));
        var capa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        if (capa is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa", row.CapaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaContainmentView>.Fail(branchDenied);
        if (row.Status is not (CapaContainmentStatuses.Proposed or CapaContainmentStatuses.PendingApproval))
            return Result<CapaContainmentView>.Fail(Errors.Conflict("Only a proposed containment action can be rejected."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaContainmentView>.Fail(Errors.Conflict("Containment action changed concurrently; refresh and retry."));
        var note = CapaSupport.Trim(input.Note);
        if (note.Length is < 3 or > 1000) return Result<CapaContainmentView>.Fail(Errors.Validation("Rejection note is required (3-1000 characters)."));
        row.Status = CapaContainmentStatuses.Rejected; row.CompletionNote = note; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateContainmentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.containment.rejected", "capa-containment",
            row.ContainmentId, note, ct, reason: note);
        return Result<CapaContainmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaContainmentView>> StartAsync(
        MembershipContext ctx, Guid containmentId, CapaContainmentDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage") && !ctx.Has("capa.containment.approve")) return Result<CapaContainmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaContainmentView>.Fail(writable.Error);
        var row = await store.GetContainmentAsync(ctx.OrgId, containmentId, ct);
        if (row is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa-containment", containmentId.ToString()));
        var capa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        if (capa is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa", row.CapaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaContainmentView>.Fail(branchDenied);
        if (row.Status != CapaContainmentStatuses.Approved)
            return Result<CapaContainmentView>.Fail(Errors.Conflict($"Only an approved containment action can start (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaContainmentView>.Fail(Errors.Conflict("Containment action changed concurrently; refresh and retry."));
        row.Status = CapaContainmentStatuses.InProgress; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateContainmentAsync(row, ct);
        if (capa.Status == CapaStatuses.ContainmentRequired)
            await CapaSupport.TransitionAsync(store, capa, CapaStatuses.ContainmentInProgress, ctx.MembershipId,
                row.UpdatedAtUtc, $"Containment {row.Reference} started.", ct, "capa-containment", row.ContainmentId);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.containment.started", "capa-containment", row.ContainmentId, row.Reference, ct);
        return Result<CapaContainmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaContainmentView>> CompleteAsync(
        MembershipContext ctx, Guid containmentId, CapaContainmentDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage") && !ctx.Has("capa.containment.approve")) return Result<CapaContainmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaContainmentView>.Fail(writable.Error);
        var row = await store.GetContainmentAsync(ctx.OrgId, containmentId, ct);
        if (row is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa-containment", containmentId.ToString()));
        var capa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        if (capa is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa", row.CapaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaContainmentView>.Fail(branchDenied);
        if (row.Status is not (CapaContainmentStatuses.Approved or CapaContainmentStatuses.InProgress))
            return Result<CapaContainmentView>.Fail(Errors.Conflict($"Only an approved or in-progress containment can complete (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaContainmentView>.Fail(Errors.Conflict("Containment action changed concurrently; refresh and retry."));
        var note = CapaSupport.Trim(input.Note);
        if (note.Length is < 3 or > 1000) return Result<CapaContainmentView>.Fail(Errors.Validation("Completion note is required (3-1000 characters)."));
        string? linkedHoldStatus = null;
        if (row.IntegrationType == CapaContainmentIntegrationTypes.QualityHold)
        {
            if (!row.LinkedQualityHoldId.HasValue)
                return Result<CapaContainmentView>.Fail(Errors.Conflict("No quality hold was created for this containment; approve it first."));
            var hold = await qualityStore.GetHoldAsync(ctx.OrgId, row.LinkedQualityHoldId.Value, ct);
            if (hold is null) return Result<CapaContainmentView>.Fail(Errors.Conflict("The linked quality hold no longer exists."));
            if (hold.Status is QualityPlanHoldStatus.Released or QualityPlanHoldStatus.Cancelled)
                return Result<CapaContainmentView>.Fail(Errors.Conflict(
                    "The linked Module 07 quality hold is already released or cancelled; containment is not active."));
            linkedHoldStatus = hold.Status.ToString();
        }
        else if (CapaSupport.ParseGuidList(row.EvidenceIdsJson).Count == 0)
        {
            return Result<CapaContainmentView>.Fail(Errors.Validation(
                "Complete containment requires supporting operational evidence for this integration type."));
        }
        row.Status = CapaContainmentStatuses.Completed; row.CompletedAtUtc = clock.UtcNow;
        row.CompletedByMembershipId = ctx.MembershipId; row.CompletionNote = note;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateContainmentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.containment.completed", "capa-containment",
            row.ContainmentId, $"{row.Reference};verified={linkedHoldStatus ?? row.IntegrationType}", ct);
        await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.OwnerMembershipId,
            NotificationEvents.CapaContainmentCompleted, "capa-containment", row.ContainmentId, capa?.CaseId,
            ctx.MembershipId, $"completed:{row.ContainmentId}", ct, uow);
        return Result<CapaContainmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaContainmentView>> ReviewAsync(
        MembershipContext ctx, Guid containmentId, CapaContainmentReviewRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.containment.approve") && !ctx.Has("capa.manage"))
            return Result<CapaContainmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaContainmentView>.Fail(writable.Error);
        var row = await store.GetContainmentAsync(ctx.OrgId, containmentId, ct);
        if (row is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa-containment", containmentId.ToString()));
        var capa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        if (capa is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa", row.CapaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaContainmentView>.Fail(branchDenied);
        if (row.Status is not (CapaContainmentStatuses.Approved or CapaContainmentStatuses.InProgress or CapaContainmentStatuses.Completed))
            return Result<CapaContainmentView>.Fail(Errors.Conflict($"Containment cannot be reviewed in status {row.Status}."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaContainmentView>.Fail(Errors.Conflict("Containment action changed concurrently; refresh and retry."));
        var note = CapaSupport.Trim(input.Note);
        if (note.Length is < 3 or > 1000) return Result<CapaContainmentView>.Fail(Errors.Validation("Review note is required (3-1000 characters)."));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var interval = (await store.GetSettingsAsync(ctx.OrgId, ct))?.ContainmentReviewIntervalDays ?? 30;
        var next = input.NextReviewDate ?? today.AddDays(interval);
        if (next < today) return Result<CapaContainmentView>.Fail(Errors.Validation("Next review date cannot be in the past."));
        row.LastReviewedAtUtc = clock.UtcNow; row.LastReviewedByMembershipId = ctx.MembershipId;
        row.LastReviewNote = note; row.ReviewDate = next; row.NextReviewDate = next;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateContainmentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.containment.reviewed", "capa-containment",
            row.ContainmentId, $"continue={input.Continue ?? true};next={next:yyyy-MM-dd}", ct);
        return Result<CapaContainmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<CapaContainmentView>> ReleaseAsync(
        MembershipContext ctx, Guid containmentId, CapaContainmentReleaseRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.containment.approve") && !ctx.Has("capa.release") && !ctx.Has("quality.release"))
            return Result<CapaContainmentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaContainmentView>.Fail(writable.Error);
        var row = await store.GetContainmentAsync(ctx.OrgId, containmentId, ct);
        if (row is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa-containment", containmentId.ToString()));
        if (row.Status is not (CapaContainmentStatuses.Approved or CapaContainmentStatuses.InProgress or CapaContainmentStatuses.Completed))
            return Result<CapaContainmentView>.Fail(Errors.Conflict($"Containment cannot be released in status {row.Status}."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaContainmentView>.Fail(Errors.Conflict("Containment action changed concurrently; refresh and retry."));
        var reason = CapaSupport.Trim(input.Reason);
        if (reason.Length is < 3 or > 1000) return Result<CapaContainmentView>.Fail(Errors.Validation("Release reason is required (3-1000 characters)."));
        var capa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        if (capa is null) return Result<CapaContainmentView>.Fail(Errors.NotFound("capa", row.CapaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaContainmentView>.Fail(branchDenied);
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        if (row.IntegrationType == CapaContainmentIntegrationTypes.QualityHold && row.LinkedQualityHoldId.HasValue)
        {
            if (!ctx.Has("quality.release") && !ctx.Has("quality.override"))
                return Result<CapaContainmentView>.Fail(Errors.Forbidden(
                    "Releasing a quality-hold containment requires quality.release because Module 07 gates hold release."));
            var hold = await qualityStore.GetHoldAsync(ctx.OrgId, row.LinkedQualityHoldId.Value, ct);
            if (hold is null) return Result<CapaContainmentView>.Fail(Errors.Conflict("The linked quality hold no longer exists."));
            if (hold.Status is not (QualityPlanHoldStatus.Released or QualityPlanHoldStatus.Cancelled))
            {
                var released = await qualityHolds.ReleaseAsync(ctx, hold.HoldId,
                    new PlanHoldDecisionRequest($"CAPA {capa.Reference} containment release: {reason}", RowVersionCodec.ToToken(hold.RowVersion)), ct);
                if (released.IsFailure) return Result<CapaContainmentView>.Fail(released.Error);
            }
        }
        row.Status = CapaContainmentStatuses.Released; row.ReleaseReason = reason;
        row.ReleasedByMembershipId = ctx.MembershipId; row.ReleasedAtUtc = clock.UtcNow;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateContainmentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.containment.released", "capa-containment",
            row.ContainmentId, reason, ct, reason: reason);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.containment.released",
            row.CapaId, capa.Reference, capa.Status, row.Reference, ct);
        return Result<CapaContainmentView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    private sealed record ValidatedContainment(
        string Description, string TargetScope, string AffectedJson, Guid OwnerId, string Priority,
        bool RequiredApproval, string IntegrationType, Guid? CaseId, Guid? IntegrationTargetId,
        string EvidenceJson);

    private async Task<Result<ValidatedContainment>> ValidateInputAsync(
        Guid orgId, CapaRecord capa, CapaContainmentInput input, CancellationToken ct)
    {
        var description = CapaSupport.Trim(input.Description);
        var targetScope = CapaSupport.Trim(input.TargetScope);
        if (description.Length is < 5 or > 2000) return Result<ValidatedContainment>.Fail(Errors.Validation("Containment description is required (5-2000 characters)."));
        if (targetScope.Length is < 3 or > 500) return Result<ValidatedContainment>.Fail(Errors.Validation("Containment target scope is required (3-500 characters)."));
        var affected = (input.AffectedRecordIds ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct().ToList();
        if (affected.Count > 100 || affected.Any(s => s.Length > 100))
            return Result<ValidatedContainment>.Fail(Errors.Validation("Affected record references allow at most 100 entries of 100 characters."));
        var owner = await CapaSupport.EnsureActiveMemberAsync(store, orgId, input.OwnerMembershipId, "Containment owner", ct);
        if (owner.IsFailure) return Result<ValidatedContainment>.Fail(owner.Error);
        var priority = CapaSupport.NormalizePriorityOrNull(input.Priority);
        if (!string.IsNullOrWhiteSpace(input.Priority) && priority is null)
            return Result<ValidatedContainment>.Fail(Errors.Validation("Priority must be Low, Medium, High or Urgent."));
        priority ??= CapaPriorities.High;
        var integration = CapaContainmentIntegrationTypes.All.FirstOrDefault(t =>
            string.Equals(t, input.IntegrationType?.Trim() ?? CapaContainmentIntegrationTypes.Manual, StringComparison.OrdinalIgnoreCase));
        if (integration is null) return Result<ValidatedContainment>.Fail(Errors.Validation("Unknown containment integration type."));
        Guid? caseId = input.CaseId ?? capa.CaseId;
        if (caseId.HasValue)
        {
            var cases = await store.GetCaseNumbersAsync(orgId, [caseId.Value], ct);
            if (!cases.ContainsKey(caseId.Value)) return Result<ValidatedContainment>.Fail(Errors.Validation("Containment case does not belong to this organization."));
        }
        if (integration == CapaContainmentIntegrationTypes.QualityHold && !caseId.HasValue)
            return Result<ValidatedContainment>.Fail(Errors.Validation("Quality-hold containment requires a case reference."));
        var evidenceIds = (input.EvidenceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (evidenceIds.Count > 0)
        {
            var evidence = await store.ListEvidenceByIdsAsync(orgId, evidenceIds, ct);
            if (evidence.Count != evidenceIds.Count || evidence.Any(e => e.CapaId != capa.CapaId))
                return Result<ValidatedContainment>.Fail(Errors.Validation("Containment evidence must belong to this CAPA."));
        }
        return Result<ValidatedContainment>.Ok(new ValidatedContainment(
            description, targetScope, CapaSupport.SerializeStringList(affected), owner.Value, priority!,
            input.RequiredApproval ?? true, integration!, caseId, input.IntegrationTargetId,
            CapaSupport.SerializeGuidList(evidenceIds)));
    }

    private async Task<IReadOnlyList<CapaContainmentView>> ToViewsAsync(
        Guid orgId, IReadOnlyList<CapaContainmentAction> rows, CancellationToken ct)
    {
        var names = await store.GetMemberNamesAsync(orgId, rows.SelectMany(r => new[]
        {
            r.OwnerMembershipId, r.CreatedByMembershipId, r.CompletedByMembershipId ?? Guid.Empty,
            r.ReleasedByMembershipId ?? Guid.Empty, r.LastReviewedByMembershipId ?? Guid.Empty
        }).ToList(), ct);
        var views = new List<CapaContainmentView>();
        foreach (var r in rows)
        {
            string? holdStatus = null;
            if (r.LinkedQualityHoldId.HasValue)
            {
                var hold = await qualityStore.GetHoldAsync(orgId, r.LinkedQualityHoldId.Value, ct);
                holdStatus = hold?.Status.ToString();
            }
            views.Add(new CapaContainmentView(
                r.ContainmentId, r.CapaId, r.Reference, r.Description, r.TargetScope,
                CapaSupport.ParseStringList(r.AffectedRecordIdsJson), r.OwnerMembershipId,
                names.GetValueOrDefault(r.OwnerMembershipId), r.Priority, r.Status, r.RequiredApproval,
                r.IntegrationType, r.CaseId, r.IntegrationTargetId, r.LinkedQualityHoldId, holdStatus,
                CapaSupport.ParseGuidList(r.EvidenceIdsJson), r.TargetCompletionDate, r.CompletedAtUtc,
                r.CompletedByMembershipId, r.CompletionNote, r.ReviewDate, r.NextReviewDate,
                r.LastReviewedAtUtc, r.LastReviewNote, r.ReleaseReason, r.ReleasedByMembershipId,
                r.ReleasedAtUtc, r.CreatedByMembershipId, r.CreatedAtUtc, r.UpdatedAtUtc,
                RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty));
        }
        return views;
    }
}
