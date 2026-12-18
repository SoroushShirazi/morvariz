// Module 07: shared helpers for advanced quality planning services.

using System.Text.Json;
using System.Text.Json.Serialization;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

internal sealed record StoredPlanDefinition(
    int Priority, bool IsMandatory, bool AllowConditionalAcceptance,
    IReadOnlyList<QualityPlanStageBindingView> Stages);

internal static class QualityPlanSupport
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        WriteIndented = false
    };

    public static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string Iso(DateTimeOffset? value) => value?.UtcDateTime.ToString("O") ?? string.Empty;

    public static async Task<Result> EnsureWritableAsync(IOrganizationStore orgs, Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; quality writes are blocked."))
                : Result.Ok();
    }

    public static string SerializeDefinition(StoredPlanDefinition definition) =>
        JsonSerializer.Serialize(definition, Json);

    public static StoredPlanDefinition ParseDefinition(string? json)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<StoredPlanDefinition>(json ?? "{}", Json);
            if (parsed is not null) return parsed;
        }
        catch (JsonException) { /* fall through */ }
        return new StoredPlanDefinition(0, false, false, []);
    }

    public static async Task AuditAsync(IAuditWriter audit, Guid orgId, Guid actorMembershipId,
        string action, string resourceType, Guid resourceId, string? detail, CancellationToken ct,
        string result = "success", string? reason = null)
    {
        await audit.WriteAsync(orgId, "membership", actorMembershipId.ToString(), action,
            resourceType, resourceId.ToString(), result, detail: detail, reason: reason, ct: ct);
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
                if (membership is null || membership.OrgId != orgId
                    || membership.Status != MembershipStatus.Active || !seenUsers.Add(membership.UserId))
                    continue;
                var key = $"{eventType}:{resourceType}:{resourceId?.ToString("N") ?? "none"}:{membership.UserId:N}"
                    + (string.IsNullOrWhiteSpace(dedupeSuffix) ? "" : $":{dedupeSuffix}");
                // Best effort: notification failures never corrupt the business transaction.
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
            if (membership is null || membership.OrgId != orgId || membership.Status != MembershipStatus.Active)
                return;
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

    public static string NormalizeSeverity(string? severity)
    {
        var value = (severity ?? string.Empty).Trim();
        var match = new[] { "Low", "Moderate", "Major", "High", "Critical" }
            .FirstOrDefault(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase));
        return match ?? "Major";
    }
}
