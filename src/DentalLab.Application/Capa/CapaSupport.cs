// Module 08: shared CAPA application helpers (JSON, tenant/org guards,
// membership validation, audit/notification/event plumbing, status history).

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Capa.Ports;
using DentalLab.Application.Events;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Capa;

public sealed record CapaIntegrationEvent(
    Guid EventId,
    string EventName,
    int EventVersion,
    Guid TenantId,
    Guid CorrelationId,
    DateTimeOffset OccurredAtUtc,
    Guid CapaId,
    string Reference,
    string? Status,
    string? Detail) : IIntegrationEvent;

internal static class CapaStatusRules
{
    private static readonly Dictionary<string, HashSet<string>> Allowed = new(StringComparer.Ordinal)
    {
        [CapaStatuses.Draft] = [CapaStatuses.Submitted, CapaStatuses.Cancelled, CapaStatuses.Rejected],
        [CapaStatuses.Submitted] = [CapaStatuses.UnderInitialReview, CapaStatuses.Rejected, CapaStatuses.Cancelled],
        [CapaStatuses.UnderInitialReview] =
            [CapaStatuses.ContainmentRequired, CapaStatuses.ContainmentInProgress, CapaStatuses.UnderInvestigation,
                CapaStatuses.Rejected, CapaStatuses.Cancelled],
        [CapaStatuses.ContainmentRequired] =
            [CapaStatuses.ContainmentInProgress, CapaStatuses.UnderInvestigation, CapaStatuses.Cancelled],
        [CapaStatuses.ContainmentInProgress] =
            [CapaStatuses.UnderInvestigation, CapaStatuses.ContainmentRequired, CapaStatuses.Cancelled],
        [CapaStatuses.UnderInvestigation] =
            [CapaStatuses.RootCauseReview, CapaStatuses.ContainmentRequired, CapaStatuses.Cancelled],
        [CapaStatuses.RootCauseReview] =
            [CapaStatuses.RootCauseApproved, CapaStatuses.UnderInvestigation, CapaStatuses.Cancelled],
        [CapaStatuses.RootCauseApproved] =
            [CapaStatuses.ActionPlanning, CapaStatuses.UnderInvestigation, CapaStatuses.Cancelled],
        [CapaStatuses.ActionPlanning] =
            [CapaStatuses.ActionPlanReview, CapaStatuses.ActionPlanApproved, CapaStatuses.ActionsInProgress,
                CapaStatuses.RootCauseApproved, CapaStatuses.Cancelled],
        [CapaStatuses.ActionPlanReview] =
            [CapaStatuses.ActionPlanApproved, CapaStatuses.ActionPlanning, CapaStatuses.Cancelled],
        [CapaStatuses.ActionPlanApproved] =
            [CapaStatuses.ActionsInProgress, CapaStatuses.ActionPlanning, CapaStatuses.Cancelled],
        [CapaStatuses.ActionsInProgress] =
            [CapaStatuses.ActionsCompleted, CapaStatuses.ActionPlanning, CapaStatuses.Cancelled],
        [CapaStatuses.ActionsCompleted] =
            [CapaStatuses.EffectivenessPending, CapaStatuses.EffectivenessMonitoring,
                CapaStatuses.EffectivenessReview, CapaStatuses.ActionPlanning, CapaStatuses.Closed, CapaStatuses.Cancelled],
        [CapaStatuses.EffectivenessPending] =
            [CapaStatuses.EffectivenessMonitoring, CapaStatuses.EffectivenessReview, CapaStatuses.ActionPlanning,
                CapaStatuses.Closed, CapaStatuses.Cancelled],
        [CapaStatuses.EffectivenessMonitoring] =
            [CapaStatuses.EffectivenessReview, CapaStatuses.EffectivenessPending, CapaStatuses.ActionPlanning,
                CapaStatuses.Closed, CapaStatuses.Cancelled],
        [CapaStatuses.EffectivenessReview] =
            [CapaStatuses.Closed, CapaStatuses.ActionPlanning, CapaStatuses.UnderInvestigation, CapaStatuses.Cancelled],
        [CapaStatuses.Reopened] =
            [CapaStatuses.UnderInvestigation, CapaStatuses.ActionPlanning, CapaStatuses.ContainmentRequired,
                CapaStatuses.Cancelled],
        [CapaStatuses.Closed] = [CapaStatuses.Reopened],
        [CapaStatuses.Rejected] = [CapaStatuses.Reopened, CapaStatuses.Cancelled],
        [CapaStatuses.Cancelled] = [CapaStatuses.Reopened],
    };

    public static bool CanTransition(string from, string to) =>
        from == to || (Allowed.TryGetValue(from, out var targets) && targets.Contains(to));
}

internal static class CapaSupport
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string Trim(string? value) => (value ?? string.Empty).Trim();

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Json);

    public static T? Deserialize<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return default;
        try { return JsonSerializer.Deserialize<T>(json, Json); }
        catch (JsonException) { return default; }
    }

    public static string JsonText(JsonElement? element) =>
        element.HasValue && element.Value.ValueKind != JsonValueKind.Undefined
            ? element.Value.GetRawText()
            : "{}";

    public static JsonElement ParseElement(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return default;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(new { });
        }
    }

    public static IReadOnlyList<Guid> ParseGuidList(string? json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<Guid>>(json ?? "[]", Json) ?? [];
        }
        catch (JsonException) { return []; }
    }

    public static string SerializeGuidList(IEnumerable<Guid> ids) =>
        Serialize(ids.Where(id => id != Guid.Empty).Distinct().ToList());

    public static IReadOnlyList<string> ParseStringList(string? json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json ?? "[]", Json) ?? [];
        }
        catch (JsonException) { return []; }
    }

    public static string SerializeStringList(IEnumerable<string?> items) =>
        Serialize(items.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList());

    public static string NormalizePriority(string? value, string fallback = CapaPriorities.Medium)
    {
        var match = CapaPriorities.All.FirstOrDefault(p => string.Equals(p, value?.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? fallback;
    }

    public static string? NormalizePriorityOrNull(string? value) =>
        CapaPriorities.All.FirstOrDefault(p => string.Equals(p, value?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string NormalizeClassification(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "Other" : value.Trim();

    public static Error? BranchDenial(MembershipContext ctx, CapaRecord capa) =>
        ctx.BranchId.HasValue && capa.BranchId.HasValue && ctx.BranchId != capa.BranchId
            ? Errors.Forbidden() : null;

    public static async Task<Result> EnsureWritableAsync(IOrganizationStore orgs, Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; CAPA writes are blocked."))
                : Result.Ok();
    }

    public static async Task<Result<Guid>> EnsureActiveMemberAsync(
        ICapaStore store, Guid orgId, Guid? membershipId, string resource, CancellationToken ct)
    {
        if (membershipId is null || membershipId == Guid.Empty)
            return Result<Guid>.Fail(Errors.Validation($"{resource} is required."));
        return await store.IsActiveMemberAsync(orgId, membershipId.Value, ct)
            ? Result<Guid>.Ok(membershipId.Value)
            : Result<Guid>.Fail(Errors.Validation($"{resource} must be an active member of this organization."));
    }

    public static async Task AuditAsync(
        IAuditWriter audit, Guid orgId, Guid actorMembershipId, string action,
        string resourceType, Guid resourceId, string? detail, CancellationToken ct,
        string result = "success", string? reason = null) =>
        await audit.WriteAsync(orgId, "membership", actorMembershipId.ToString(), action,
            resourceType, resourceId.ToString(), result, detail: detail, reason: reason, ct: ct);

    public static async Task PublishEventAsync(
        IOutboxWriter outbox, Guid orgId, Guid actorMembershipId, string eventName,
        Guid capaId, string reference, string? status, string? detail, CancellationToken ct)
    {
        try
        {
            await outbox.EnqueueAsync(new CapaIntegrationEvent(
                Guid.NewGuid(), eventName, 1, orgId, Guid.NewGuid(),
                DateTimeOffset.UtcNow, capaId, reference, status, detail), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Outbox availability failures are surfaced by reliability tests; CAPA
            // audit rows independently preserve the authoritative transition.
        }
    }

    public static async Task NotifyMembershipAsync(
        NotificationService notifications, IMembershipStore memberships, Guid orgId,
        Guid membershipId, string eventType, string resourceType, Guid? resourceId,
        Guid? caseId, Guid? actorMembershipId, string? dedupeSuffix, CancellationToken ct,
        IUnitOfWork? uow = null)
    {
        if (membershipId == Guid.Empty) return;
        try
        {
            var membership = await memberships.GetAsync(membershipId, ct);
            if (membership is null || membership.OrgId != orgId || membership.Status != MembershipStatus.Active) return;
            var key = $"{eventType}:{resourceType}:{resourceId?.ToString("N") ?? "none"}:{membership.UserId:N}"
                + (string.IsNullOrWhiteSpace(dedupeSuffix) ? "" : $":{dedupeSuffix}");
            await notifications.CreateAsync(orgId, membership.UserId, eventType, "quality",
                resourceType, resourceId, caseId, actorMembershipId, ct, dedupeKey: key);
            if (uow is not null) await uow.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            /* best-effort notification */
        }
    }

    public static async Task NotifyMembershipsAsync(
        NotificationService notifications, IMembershipStore memberships, Guid orgId,
        IEnumerable<Guid> membershipIds, string eventType, string resourceType, Guid? resourceId,
        Guid? caseId, Guid? actorMembershipId, string? dedupeSuffix, CancellationToken ct,
        IUnitOfWork? uow = null)
    {
        try
        {
            var seenUsers = new HashSet<Guid>();
            foreach (var membershipId in membershipIds.Where(id => id != Guid.Empty).Distinct())
            {
                var membership = await memberships.GetAsync(membershipId, ct);
                if (membership is null || membership.OrgId != orgId || membership.Status != MembershipStatus.Active
                    || !seenUsers.Add(membership.UserId)) continue;
                var key = $"{eventType}:{resourceType}:{resourceId?.ToString("N") ?? "none"}:{membership.UserId:N}"
                    + (string.IsNullOrWhiteSpace(dedupeSuffix) ? "" : $":{dedupeSuffix}");
                await notifications.CreateAsync(orgId, membership.UserId, eventType, "quality",
                    resourceType, resourceId, caseId, actorMembershipId, ct, dedupeKey: key);
            }
            if (uow is not null) await uow.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            /* best-effort notification */
        }
    }

    public static async Task NotifyPermissionAsync(
        NotificationService notifications, IMembershipStore memberships, Guid orgId,
        string permission, string eventType, string resourceType, Guid? resourceId,
        Guid? caseId, Guid? actorMembershipId, string? dedupeSuffix, CancellationToken ct,
        IUnitOfWork? uow = null)
    {
        try
        {
            var recipients = new List<Guid>();
            var all = await memberships.ListByOrgAsync(orgId, ct);
            foreach (var m in all.Where(m => m.Status == MembershipStatus.Active))
            {
                if (await memberships.IsOwnerAsync(m.MembershipId, ct)
                    || (await memberships.GetPermissionsAsync(m.MembershipId, ct)).Contains(permission, StringComparer.Ordinal))
                    recipients.Add(m.MembershipId);
            }
            await NotifyMembershipsAsync(notifications, memberships, orgId, recipients, eventType,
                resourceType, resourceId, caseId, actorMembershipId, dedupeSuffix, ct, uow);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            /* best-effort notification */
        }
    }

    public static async Task TransitionAsync(
        ICapaStore store, CapaRecord row, string toStatus, Guid actorMembershipId,
        DateTimeOffset now, string reason, CancellationToken ct,
        string? linkedType = null, Guid? linkedId = null, string? metadataJson = null)
    {
        if (row.Status == toStatus) return;
        if (!CapaStatusRules.CanTransition(row.Status, toStatus))
            throw new InvalidOperationException($"Invalid CAPA transition {row.Status} -> {toStatus}.");
        var from = row.Status;
        row.Status = toStatus;
        row.UpdatedAtUtc = now;
        await store.UpdateCapaAsync(row, ct);
        await store.AddStatusHistoryAsync(new CapaStatusHistory
        {
            HistoryId = Guid.NewGuid(),
            OrgId = row.OrgId,
            CapaId = row.CapaId,
            FromStatus = from,
            ToStatus = toStatus,
            ActorMembershipId = actorMembershipId,
            OccurredAtUtc = now,
            Reason = reason,
            LinkedRecordType = linkedType,
            LinkedRecordId = linkedId,
            MetadataJson = metadataJson
        }, ct);
    }

    public static string Clone(string? value) => value ?? string.Empty;
}
