// G36 (fazes 351-360): manual dispatch lifecycle (REQ-SHIP).
// Reads need shipping.read; draft/ready/handover shipping.dispatch;
// deliver/fail/return shipping.confirm. Cross-org/unknown ids are blind 404s.
// One live shipment per case (Draft/Ready/HandedOver exclusive); terminal
// states are history, never physically deleted. Tracking refs are operator
// entries (manual tracking) — never presented as live carrier state.

using System.Globalization;
using System.Text.RegularExpressions;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Portal;
using DentalLab.Application.Quality;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Dispatch;
using DentalLab.Domain.Organization;
using DentalLab.Application.Quality.Ports;

namespace DentalLab.Application.Dispatch;

public sealed class ShipmentService(
    IShipmentStore shipments,
    ICaseStore cases,
    IClinicStore clinics,
    IOrganizationStore orgs,
    IQualityReleaseStore qualityReleases,
    QualityPlanGateService qualityPlanGates,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    Integration.DeliveryService partnerEvents,
    ICaseTrackingRealtimePublisher trackingRealtime)
{
    private static readonly Regex TrackingRefAllowed = new(
        @"^[\p{L}\p{N}][\p{L}\p{N} ._\-/:]{0,99}$", RegexOptions.CultureInvariant);

    public async Task<Result<ShipmentDetails>> CreateDraftAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("shipping.dispatch")) return Result<ShipmentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ShipmentDetails>.Fail(writable.Error);

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<ShipmentDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        // Only finished work ships: drafts/submits/accepts still in production must
        // complete first; cancelled/rejected cases never ship.
        if (kase.Status != CaseStatus.Completed)
            return Result<ShipmentDetails>.Fail(Errors.Conflict(
                $"Only completed cases can ship (current: {kase.Status})."));
        // Physical dispatch requires an approved quality release. Completion is a
        // case-state transition, not a QC decision; without this guard a product
        // could leave the lab with no final inspection, an open hold, or a
        // release that was explicitly restricted.
        var approvedRelease = await qualityReleases.FindApprovedAsync(ctx.OrgId, caseId, ct);
        if (approvedRelease is null)
            return Result<ShipmentDetails>.Fail(Errors.Conflict(
                "This case has no approved quality release; it cannot be dispatched."));
        var planGate = await EnsureQualityPlanGateAsync(ctx.OrgId, caseId, ct);
        if (planGate.IsFailure) return Result<ShipmentDetails>.Fail(planGate.Error);

        var live = await shipments.FindLiveByCaseAsync(ctx.OrgId, caseId, ct);
        if (live is not null)
            return Result<ShipmentDetails>.Fail(Errors.Conflict(
                $"Case already has live shipment {live.ShipmentNumber} ({live.Status}). Resolve it first."));

        var clinic = await clinics.GetAsync(kase.ClinicId, ct);
        var shipment = new Shipment
        {
            OrgId = ctx.OrgId,
            ShipmentNumber = await NextShipmentNumberAsync(ctx.OrgId, ct),
            CaseId = kase.CaseId,
            ClinicId = kase.ClinicId,
            AddressSnapshot = clinic?.Address,
            Status = ShipmentStatus.Draft,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await shipments.AddAsync(shipment, ct);
        const int maxAttempts = 3;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await uow.SaveChangesAsync(ct);
                break;
            }
            catch (UniqueIndexConflictException ex) when (ex.IndexName == "UX_Shipment_Org_Case_Live")
            {
                var liveNow = await shipments.FindLiveByCaseAsync(ctx.OrgId, caseId, ct);
                return Result<ShipmentDetails>.Fail(Errors.Conflict(
                    liveNow is not null
                        ? $"Case already has live shipment {liveNow.ShipmentNumber} ({liveNow.Status}). Resolve it first."
                        : "Case already has a live shipment. Resolve it first."));
            }
            catch (UniqueIndexConflictException ex)
                when ((ex.IndexName is null || ex.IndexName == "UX_Shipment_Org_Number") && attempt + 1 < maxAttempts)
            {
                // A number collision can mask a concurrent live insert for the
                // same case that won the live-per-case index first; recheck live
                // state before minting the next candidate.
                var liveNow = await shipments.FindLiveByCaseAsync(ctx.OrgId, caseId, ct);
                if (liveNow is not null && liveNow.ShipmentId != shipment.ShipmentId)
                    return Result<ShipmentDetails>.Fail(Errors.Conflict(
                        $"Case already has live shipment {liveNow.ShipmentNumber} ({liveNow.Status}). Resolve it first."));
                shipment.ShipmentNumber = await NextShipmentNumberAsync(ctx.OrgId, ct, attempt + 1);
            }
            catch (ConcurrencyConflictException)
            { return Result<ShipmentDetails>.Fail(Errors.Conflict("Shipment number collided concurrently; retry.")); }
        }

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "shipment.created",
            "shipment", shipment.ShipmentId.ToString(), "success", detail: shipment.ShipmentNumber, ct: ct);
        trackingRealtime.Publish(ctx.OrgId, shipment.ClinicId, shipment.CaseId, "shipment");
        return Result<ShipmentDetails>.Ok(await ToDetailsAsync(ctx.OrgId, shipment, ct));
    }

    public async Task<Result<ShipmentDetails>> MarkReadyAsync(
        MembershipContext ctx, Guid shipmentId, CancellationToken ct = default)
        => await TransitionAsync(ctx, shipmentId, "shipping.dispatch", "shipment.marked-ready",
            ShipmentStatus.Draft, ShipmentStatus.Ready,
            static s => { s.Status = ShipmentStatus.Ready; }, ct);

    public async Task<Result<ShipmentDetails>> HandOverAsync(
        MembershipContext ctx, Guid shipmentId, string method, string? trackingRef,
        CancellationToken ct = default)
    {
        if (!Enum.TryParse<ShipmentMethod>(method?.Trim(), ignoreCase: true, out var parsed))
            return Result<ShipmentDetails>.Fail(Errors.Validation(
                "Method must be Pickup, HandDelivery, or CourierManual."));
        if (trackingRef is not null && trackingRef.Trim().Length > 100)
            return Result<ShipmentDetails>.Fail(Errors.Validation("Tracking reference is at most 100 characters."));
        // Operator-entered refs render verbatim in lists and case panels; markup,
        // quotes and control characters have no place in a carrier reference.
        if (!string.IsNullOrWhiteSpace(trackingRef) && !TrackingRefAllowed.IsMatch(trackingRef.Trim()))
            return Result<ShipmentDetails>.Fail(Errors.Validation(
                "Tracking reference may contain only letters, digits, spaces, dots, hyphens, slashes or underscores (max 100 characters)."));
        return await TransitionAsync(ctx, shipmentId, "shipping.dispatch", "shipment.handed-over",
            ShipmentStatus.Ready, ShipmentStatus.HandedOver,
            s =>
            {
                s.Status = ShipmentStatus.HandedOver;
                s.Method = parsed;
                s.TrackingRef = string.IsNullOrWhiteSpace(trackingRef) ? null : trackingRef.Trim();
                s.HandedOverAtUtc = clock.UtcNow;
            }, ct);
    }

    public async Task<Result<ShipmentDetails>> DeliverAsync(
        MembershipContext ctx, Guid shipmentId, string receiverName, string? proofNote,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(receiverName) || receiverName.Trim().Length is < 2 or > 200)
            return Result<ShipmentDetails>.Fail(Errors.Validation(
                "Receiver name is required (2-200 characters) as proof of delivery."));
        if (proofNote is not null && proofNote.Trim().Length > 1000)
            return Result<ShipmentDetails>.Fail(Errors.Validation("Proof note is at most 1000 characters."));
        return await TransitionAsync(ctx, shipmentId, "shipping.confirm", "shipment.delivered",
            ShipmentStatus.HandedOver, ShipmentStatus.Delivered,
            s =>
            {
                s.Status = ShipmentStatus.Delivered;
                s.ReceiverName = receiverName.Trim();
                s.ProofNote = string.IsNullOrWhiteSpace(proofNote) ? null : proofNote.Trim();
                s.DeliveredAtUtc = clock.UtcNow;
            }, ct);
    }

    public async Task<Result<ShipmentDetails>> FailAsync(
        MembershipContext ctx, Guid shipmentId, string reason, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length is < 3 or > 1000)
            return Result<ShipmentDetails>.Fail(Errors.Validation(
                "Failure reason is required (3-1000 characters)."));
        return await TransitionAsync(ctx, shipmentId, "shipping.confirm", "shipment.failed",
            ShipmentStatus.HandedOver, ShipmentStatus.Failed,
            s =>
            {
                s.Status = ShipmentStatus.Failed;
                s.FailureReason = reason.Trim();
            }, ct);
    }

    public async Task<Result<ShipmentDetails>> ReturnAsync(
        MembershipContext ctx, Guid shipmentId, string reason, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length is < 3 or > 1000)
            return Result<ShipmentDetails>.Fail(Errors.Validation(
                "Return reason is required (3-1000 characters)."));
        if (!ctx.Has("shipping.confirm")) return Result<ShipmentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ShipmentDetails>.Fail(writable.Error);
        var shipment = await shipments.GetAsync(shipmentId, ct);
        if (shipment is null || shipment.OrgId != ctx.OrgId)
            return Result<ShipmentDetails>.Fail(Errors.NotFound("shipment", shipmentId.ToString()));
        if (shipment.Status == ShipmentStatus.Returned)
            return Result<ShipmentDetails>.Ok(await ToDetailsAsync(ctx.OrgId, shipment, ct));
        if (shipment.Status != ShipmentStatus.HandedOver && shipment.Status != ShipmentStatus.Failed)
            return Result<ShipmentDetails>.Fail(Errors.Conflict(
                $"Only handed-over or failed shipments can return (current: {shipment.Status})."));
        shipment.Status = ShipmentStatus.Returned;
        shipment.ReturnReason = reason.Trim();
        shipment.UpdatedAtUtc = clock.UtcNow;
        await shipments.UpdateAsync(shipment, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ShipmentDetails>.Fail(Errors.Conflict("Shipment was modified concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "shipment.returned",
            "shipment", shipment.ShipmentId.ToString(), "success", detail: shipment.ShipmentNumber, ct: ct);
        trackingRealtime.Publish(ctx.OrgId, shipment.ClinicId, shipment.CaseId, "shipment");
        return Result<ShipmentDetails>.Ok(await ToDetailsAsync(ctx.OrgId, shipment, ct));
    }

    public async Task<Result<ShipmentDetails>> GetAsync(
        MembershipContext ctx, Guid shipmentId, CancellationToken ct = default)
    {
        if (!ctx.Has("shipping.read")) return Result<ShipmentDetails>.Fail(Errors.Forbidden());
        var shipment = await shipments.GetAsync(shipmentId, ct);
        if (shipment is null || shipment.OrgId != ctx.OrgId)
            return Result<ShipmentDetails>.Fail(Errors.NotFound("shipment", shipmentId.ToString()));
        return Result<ShipmentDetails>.Ok(await ToDetailsAsync(ctx.OrgId, shipment, ct));
    }

    public async Task<Result<ShipmentPage>> SearchAsync(
        MembershipContext ctx, string? status, Guid? clinicId, string? query,
        int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("shipping.read")) return Result<ShipmentPage>.Fail(Errors.Forbidden());
        var items = new List<ShipmentSummary>();
        var found = await shipments.SearchAsync(ctx.OrgId, status, clinicId,
            string.IsNullOrWhiteSpace(query) ? null : query.Trim(), page, pageSize, ct);
        foreach (var s in found.Items)
            items.Add(await ToSummaryAsync(ctx.OrgId, s, ct));
        return Result<ShipmentPage>.Ok(new ShipmentPage(items, found.Total));
    }

    public async Task<Result<IReadOnlyList<ShipmentSummary>>> ListByCaseAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("shipping.read")) return Result<IReadOnlyList<ShipmentSummary>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<ShipmentSummary>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await shipments.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var items = new List<ShipmentSummary>();
        foreach (var s in rows)
            items.Add(await ToSummaryAsync(ctx.OrgId, s, ct));
        return Result<IReadOnlyList<ShipmentSummary>>.Ok(items);
    }

    private async Task<Result<ShipmentDetails>> TransitionAsync(
        MembershipContext ctx, Guid shipmentId, string permission, string auditAction,
        ShipmentStatus from, ShipmentStatus to, Action<Shipment> apply, CancellationToken ct)
    {
        if (!ctx.Has(permission)) return Result<ShipmentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ShipmentDetails>.Fail(writable.Error);
        var shipment = await shipments.GetAsync(shipmentId, ct);
        if (shipment is null || shipment.OrgId != ctx.OrgId)
            return Result<ShipmentDetails>.Fail(Errors.NotFound("shipment", shipmentId.ToString()));
        // Idempotent repeat is safe for dispatch-state steps, but delivery records
        // receiver proof: a repeat must never silently keep the first receiver and
        // discard the second operator's proof. Report the recorded delivery.
        if (shipment.Status == to)
        {
            if (to == ShipmentStatus.Delivered)
                return Result<ShipmentDetails>.Fail(AlreadyDelivered(shipment));
            return Result<ShipmentDetails>.Ok(await ToDetailsAsync(ctx.OrgId, shipment, ct));
        }
        if (shipment.Status != from)
            return Result<ShipmentDetails>.Fail(Errors.Conflict(
                $"Shipment is {shipment.Status}; this action needs {from}."));
        // Revalidate dispatch preconditions on every forward transition:
        // the case may have left Completed or the release may have been
        // revoked after the draft was created.
        if (to is ShipmentStatus.Ready or ShipmentStatus.HandedOver or ShipmentStatus.Delivered)
        {
            var kase = await cases.GetAsync(shipment.CaseId, ct);
            if (kase is null || kase.OrgId != ctx.OrgId)
                return Result<ShipmentDetails>.Fail(Errors.NotFound("case", shipment.CaseId.ToString()));
            if (kase.Status != CaseStatus.Completed)
                return Result<ShipmentDetails>.Fail(Errors.Conflict(
                    $"Case is {kase.Status}; dispatch requires a completed case."));
            var approvedRelease = await qualityReleases.FindApprovedAsync(ctx.OrgId, shipment.CaseId, ct);
            if (approvedRelease is null)
                return Result<ShipmentDetails>.Fail(Errors.Conflict(
                    "This case has no approved quality release; it cannot be dispatched."));
            var planGate = await EnsureQualityPlanGateAsync(ctx.OrgId, shipment.CaseId, ct);
            if (planGate.IsFailure) return Result<ShipmentDetails>.Fail(planGate.Error);
        }
        apply(shipment);
        shipment.UpdatedAtUtc = clock.UtcNow;
        await shipments.UpdateAsync(shipment, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            // Two operators delivered at once: the winner's receiver/proof is
            // authoritative; the loser is told to reload rather than see success.
            return Result<ShipmentDetails>.Fail(to == ShipmentStatus.Delivered
                ? Errors.Conflict("This shipment was delivered concurrently by another operator; reload to see the recorded receiver and proof.")
                : Errors.Conflict("Shipment was modified concurrently; reload and retry."));
        }
        await partnerEvents.FanOutAsync(ctx.OrgId,
            Domain.Integration.PartnerEventTypes.ShipmentStatusChanged, $"shipment:{shipmentId:N}:{to}", shipment.ShipmentNumber,
            System.Text.Json.JsonSerializer.Serialize(new { shipmentNumber = shipment.ShipmentNumber, status = to.ToString() }), ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), auditAction,
            "shipment", shipment.ShipmentId.ToString(), "success", detail: shipment.ShipmentNumber, ct: ct);
        // Shipment transitions change the customer-visible tracking projection:
        // send an opaque SSE hint so an open portal refreshes without reload.
        trackingRealtime.Publish(ctx.OrgId, shipment.ClinicId, shipment.CaseId, "shipment");
        return Result<ShipmentDetails>.Ok(await ToDetailsAsync(ctx.OrgId, shipment, ct));
    }

    private Error AlreadyDelivered(Shipment shipment) =>
        Errors.Conflict(
            $"Shipment {shipment.ShipmentNumber} was already delivered at " +
            $"{shipment.DeliveredAtUtc?.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture) ?? "an unknown time"} " +
            $"by {shipment.ReceiverName ?? "an unknown receiver"}.");

    private async Task<ShipmentDetails> ToDetailsAsync(Guid orgId, Shipment shipment, CancellationToken ct)
    {
        var kase = await cases.GetAsync(shipment.CaseId, ct);
        var clinic = await clinics.GetAsync(shipment.ClinicId, ct);
        return new ShipmentDetails(
            shipment.ShipmentId, shipment.ShipmentNumber, shipment.CaseId, kase?.CaseNumber ?? "?",
            shipment.ClinicId, clinic?.Name ?? "?", shipment.Status.ToString(),
            shipment.Method?.ToString(), shipment.TrackingRef,
            shipment.AddressSnapshot,
            shipment.ReceiverName, shipment.ProofNote, shipment.FailureReason, shipment.ReturnReason,
            shipment.HandedOverAtUtc, shipment.DeliveredAtUtc, shipment.CreatedAtUtc);
    }

    private async Task<ShipmentSummary> ToSummaryAsync(Guid orgId, Shipment shipment, CancellationToken ct)
    {
        var kase = await cases.GetAsync(shipment.CaseId, ct);
        var clinic = await clinics.GetAsync(shipment.ClinicId, ct);
        return new ShipmentSummary(
            shipment.ShipmentId, shipment.ShipmentNumber, shipment.CaseId, kase?.CaseNumber ?? "?",
            shipment.ClinicId, clinic?.Name ?? "?", shipment.Status.ToString(),
            shipment.Method?.ToString(), shipment.TrackingRef, shipment.ReceiverName,
            shipment.AddressSnapshot, shipment.CreatedAtUtc);
    }

    /// <summary>Count-based candidate with an attempt offset and an existence bump
    /// loop. Concurrent readers may compute the same candidate; the caller
    /// retries with a growing attempt offset (each attempt re-reads the
    /// count), and the unique index is the final arbiter — a number is never
    /// issued twice.</summary>
    private async Task<string> NextShipmentNumberAsync(Guid orgId, CancellationToken ct, int attempt = 0)
    {
        var prefix = $"SHP-{clock.UtcNow:yyyy}-";
        var seq = await shipments.CountForNumberPrefixAsync(orgId, prefix, ct) + 1 + attempt;
        var candidate = $"{prefix}{seq:D4}";
        for (var bump = 0; bump < 10 && await shipments.NumberExistsAsync(orgId, candidate, ct); bump++)
        {
            seq++;
            candidate = $"{prefix}{seq:D4}";
        }
        return candidate;
    }

    private async Task<Result> EnsureQualityPlanGateAsync(Guid orgId, Guid caseId, CancellationToken ct)
    {
        var gate = await qualityPlanGates.EvaluateForCaseAsync(orgId, caseId, clock.UtcNow, ct);
        if (gate is null || !gate.IsBlocked) return Result.Ok();
        var reasons = new List<string>();
        if (gate.Decision == ApplicabilityDecisions.Conflict) reasons.Add("applicable plans conflict");
        if (gate.Decision == ApplicabilityDecisions.MissingPlan) reasons.Add("a published quality plan is required");
        if (gate.HasBlockingStages)
            reasons.Add("mandatory inspections incomplete: " + string.Join(", ",
                gate.BlockingStages.Select(s => $"{s.StageCode}={s.Outcome}")));
        if (gate.BlockingHolds.Count > 0) reasons.Add($"{gate.BlockingHolds.Count} blocking quality hold(s)");
        if (gate.OpenNonconformances.Count > 0) reasons.Add($"{gate.OpenNonconformances.Count} open quality nonconformance(s)");
        return Result.Fail(Errors.Conflict("Quality plan gate blocks dispatch: " + string.Join("; ", reasons) + "."));
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }
}
