// DeliveryDispatcher: the single template→sender dispatch table, shared by the
// production JobRunner path and the test inline path. Rendering stays in the
// existing provider adapters (same bodies, same masking); this class only
// routes, enforces expiry uniformly, and keeps every secret out of logs.

using System.Text.Json;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Notifications.Ports;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Delivery;

public static class DeliveryPayloadKeys
{
    public const string To = "to";
    public const string Code = "code";
    public const string Token = "token";
    public const string OrgName = "orgName";
    public const string InvitationId = "invitationId";
    public const string UserId = "userId";
    public const string InApp = "inapp";
}

public sealed class DeliveryDispatcher(
    IEmailOtpSender emailOtp,
    ISmsSender sms,
    IUserTokenSender links,
    NotificationService notifications,
    INotificationStore notificationStore,
    IMembershipStore memberships,
    IDentistPortalScopeStore portalScopes,
    IPortalNotificationPreferenceStore portalNotificationPreferences,
    IUnitOfWork uow,
    IClock clock) : IDeliveryDispatcher
{
    public async Task<Result> DispatchAsync(string payloadJson, Guid tenantId, CancellationToken ct = default)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson); }
        catch (JsonException) { return Result.Fail(Errors.Validation("Delivery payload is not valid JSON.")); }
        using (doc)
        {
            if (!doc.RootElement.TryGetProperty("template", out var templateProp)
                || templateProp.ValueKind != JsonValueKind.String)
                return Result.Fail(Errors.Validation("Delivery payload has no template."));
            if (doc.RootElement.TryGetProperty("expiresAtUtc", out var expiresProp)
                && expiresProp.ValueKind != JsonValueKind.Null
                && expiresProp.TryGetDateTimeOffset(out var expiresAt)
                && expiresAt <= clock.UtcNow) return Result.Ok();

            var template = templateProp.GetString()!;
            if (!doc.RootElement.TryGetProperty("payload", out var body)
                || body.ValueKind != JsonValueKind.Object)
                return Result.Fail(Errors.Validation("Delivery payload is missing required fields."));
            try
            {
                switch (template)
                {
                    case DeliveryTemplate.OtpEmail:
                        await emailOtp.SendOtpAsync(
                            body.GetProperty(DeliveryPayloadKeys.To).GetString()!,
                            body.GetProperty(DeliveryPayloadKeys.Code).GetString()!, ct);
                        return Result.Ok();
                    case DeliveryTemplate.OtpSms:
                        await sms.SendOtpAsync(
                            body.GetProperty(DeliveryPayloadKeys.To).GetString()!,
                            body.GetProperty(DeliveryPayloadKeys.Code).GetString()!, ct);
                        return Result.Ok();
                    case DeliveryTemplate.Invite:
                        await links.SendInviteAsync(
                            body.GetProperty(DeliveryPayloadKeys.To).GetString()!,
                            body.GetProperty(DeliveryPayloadKeys.OrgName).GetString()!,
                            Guid.Parse(body.GetProperty(DeliveryPayloadKeys.InvitationId).GetString()!),
                            body.GetProperty(DeliveryPayloadKeys.Token).GetString()!, ct);
                        return Result.Ok();
                    case DeliveryTemplate.PasswordReset:
                        await links.SendResetAsync(
                            body.GetProperty(DeliveryPayloadKeys.To).GetString()!,
                            Guid.Empty,
                            body.GetProperty(DeliveryPayloadKeys.Token).GetString()!, ct);
                        return Result.Ok();
                    case DeliveryTemplate.EmailConfirm:
                        await links.SendEmailConfirmAsync(
                            body.GetProperty(DeliveryPayloadKeys.To).GetString()!,
                            Guid.Parse(body.GetProperty(DeliveryPayloadKeys.UserId).GetString()!),
                            body.GetProperty(DeliveryPayloadKeys.Token).GetString()!, ct);
                        return Result.Ok();
                    case DeliveryTemplate.InAppNotice:
                        return await DispatchInAppAsync(tenantId, body.GetProperty(DeliveryPayloadKeys.InApp), ct);
                    default:
                        return Result.Fail(Errors.Validation($"Unknown delivery template '{template}'."));
                }
            }
            catch (JsonException)
            {
                return Result.Fail(Errors.Validation("Delivery payload is missing required fields."));
            }
        }
    }

    private async Task<Result> DispatchInAppAsync(Guid tenantId, JsonElement inapp, CancellationToken ct)
    {
        var payload = new InAppPayload(
            inapp.GetProperty("orgId").GetGuid(),
            inapp.GetProperty("recipientUserId").GetGuid(),
            inapp.GetProperty("eventType").GetString()!,
            inapp.GetProperty("category").GetString()!,
            inapp.TryGetProperty("resourceType", out var rt) ? rt.GetString() : null,
            inapp.TryGetProperty("resourceId", out var rid) && rid.ValueKind != JsonValueKind.Null ? rid.GetGuid() : null,
            inapp.TryGetProperty("caseId", out var cid) && cid.ValueKind != JsonValueKind.Null ? cid.GetGuid() : null,
            inapp.TryGetProperty("actorMembershipId", out var aid) && aid.ValueKind != JsonValueKind.Null ? aid.GetGuid() : null,
            inapp.GetProperty("dedupeKey").GetString()!);
        if (payload.OrgId != tenantId)
            return Result.Fail(Errors.Validation("Delivery tenant does not match notification organization."));
        var active = await memberships.FindActiveAsync(payload.RecipientUserId, payload.OrgId, ct);
        if (active is null) return Result.Ok();
        // Feature 01: portal members can mute notification categories on their own
        // membership. Outbox-delivered in-app notices honor the stored preference.
        if (await portalScopes.GetByMembershipAsync(active.MembershipId, ct) is not null)
        {
            var stored = await portalNotificationPreferences.GetAsync(active.MembershipId, ct);
            var prefs = stored is null
                ? PortalNotificationPreferences.Default
                : new PortalNotificationPreferences(
                    stored.CaseUpdates, stored.Collaboration, stored.Delivery, stored.Billing);
            if (!prefs.Allows(payload.Category, payload.EventType)) return Result.Ok();
        }
        var outcome = await notifications.CreateAsync(
            payload.OrgId, payload.RecipientUserId, payload.EventType, payload.Category,
            payload.ResourceType, payload.ResourceId, payload.CaseId, payload.ActorMembershipId, ct,
            dedupeKey: payload.DedupeKey);
        if (outcome.IsFailure) return Result.Fail(outcome.Error!);
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (UniqueIndexConflictException)
        {
            notificationStore.DetachPendingInsert(payload.OrgId, payload.RecipientUserId, payload.DedupeKey);
            var reread = await notificationStore.FindByKeyAsync(payload.OrgId, payload.RecipientUserId, payload.DedupeKey, ct);
            if (reread is null) return Result.Fail(Errors.Conflict("Notification changed concurrently; refresh and retry."));
        }
        return Result.Ok();
    }
}

public interface IDeliveryDispatcher
{
    Task<Result> DispatchAsync(string payloadJson, Guid tenantId, CancellationToken cancellationToken = default);
}
