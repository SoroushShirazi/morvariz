// Module 06: shared helpers for workforce application services (tenant
// writability, time zones, best-effort notifications, status projections).

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

internal static class WorkforceSupport
{
    public const int MaxDocumentBytes = 10_000_000;

    public static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string Iso(DateTimeOffset? value) => value?.UtcDateTime.ToString("O") ?? string.Empty;

    public static async Task<Result> EnsureWritableAsync(IOrganizationStore orgs, Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; workforce writes are blocked."))
                : Result.Ok();
    }

    public static async Task<string> OrgTimeZoneAsync(IOrganizationStore orgs, Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return ResolveTimeZone(org?.TimeZone);
    }

    public static string ResolveTimeZone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "UTC";
        try { return TimeZoneInfo.FindSystemTimeZoneById(value.Trim()).Id; }
        catch (TimeZoneNotFoundException) { return "UTC"; }
        catch (InvalidTimeZoneException) { return "UTC"; }
    }

    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) LocalDateWindowUtc(
        DateOnly fromDate, DateOnly toDate, string timeZoneId)
    {
        TimeZoneInfo tz;
        try { tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); }
        catch (TimeZoneNotFoundException) { tz = TimeZoneInfo.Utc; }
        catch (InvalidTimeZoneException) { tz = TimeZoneInfo.Utc; }
        DateTimeOffset ToUtc(DateOnly date)
        {
            var local = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
            // DST-safe: invalid local midnight advances by the timezone offset rule via ConvertTimeToUtc;
            // for a gap we shift forward one hour until valid.
            for (var i = 0; i < 4 && tz.IsInvalidTime(local); i++) local = local.AddHours(1);
            return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, tz), TimeSpan.Zero);
        }
        return (ToUtc(fromDate), ToUtc(toDate.AddDays(1)));
    }

    public static IEnumerable<Guid> ValidIds(IEnumerable<Guid> ids) => ids.Where(id => id != Guid.Empty).Distinct();

    public static async Task SafeNotifyAsync(
        IWorkforceManagementStore store, NotificationService notifications, Guid orgId,
        IEnumerable<Guid> recipientUserIds, string eventType, string category,
        string? resourceType, Guid? resourceId, Guid? actorMembershipId,
        string? dedupeSuffix, CancellationToken ct)
    {
        try
        {
            var changed = false;
            foreach (var userId in ValidIds(recipientUserIds))
            {
                var key = $"{eventType}:{resourceType ?? "none"}:{resourceId?.ToString("N") ?? "none"}:{userId:N}"
                    + (string.IsNullOrWhiteSpace(dedupeSuffix) ? "" : $":{dedupeSuffix}");
                var outcome = await notifications.CreateAsync(orgId, userId, eventType, category,
                    resourceType, resourceId, null, actorMembershipId, ct, dedupeKey: key);
                if (outcome.IsSuccess) changed = true;
            }
            if (changed) await store.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Best-effort notification: the business transaction is already committed.
        }
    }

    public static async Task SafeNotifyMembershipAsync(
        IWorkforceManagementStore store, IMembershipStore memberships, NotificationService notifications,
        Guid orgId, Guid membershipId, string eventType, string? resourceType, Guid? resourceId,
        Guid? actorMembershipId, string? dedupeSuffix, CancellationToken ct)
    {
        var m = await memberships.GetAsync(membershipId, ct);
        if (m is null || m.OrgId != orgId || m.Status != MembershipStatus.Active) return;
        await SafeNotifyAsync(store, notifications, orgId, [m.UserId], eventType, "workforce",
            resourceType, resourceId, actorMembershipId, dedupeSuffix, ct);
    }

    public static async Task SafeNotifyPermissionAsync(
        IWorkforceManagementStore store, NotificationService notifications, Guid orgId,
        string permission, string eventType, string? resourceType, Guid? resourceId,
        Guid? actorMembershipId, string? dedupeSuffix, CancellationToken ct)
    {
        try
        {
            var users = await store.ListUserIdsForPermissionAsync(orgId, permission, ct);
            await SafeNotifyAsync(store, notifications, orgId, users, eventType, "workforce",
                resourceType, resourceId, actorMembershipId, dedupeSuffix, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { /* best effort */ }
    }

    public static string EffectiveCertificationStatus(
        TechnicianCertification cert, DateOnly today, IReadOnlyList<int> warningDays)
    {
        if (cert.Status == CertificationStatuses.Verified && cert.ExpiryDate is { } expiry)
        {
            if (expiry < today) return CertificationStatuses.Expired;
            var maxWarn = warningDays.Count == 0 ? 30 : warningDays.Max();
            if (expiry.DayNumber - today.DayNumber <= maxWarn) return CertificationStatuses.ExpiringSoon;
        }
        if (cert.Status == CertificationStatuses.Expired) return CertificationStatuses.Expired;
        return cert.Status;
    }

    public static string EffectiveCompetencyStatus(MemberSkill skill, DateTimeOffset now)
    {
        if (CompetencyStatuses.IsVerifiedState(skill.Status)
            && skill.ExpiresAtUtc is { } exp && exp <= now)
            return CompetencyStatuses.Expired;
        return skill.Status;
    }

    public static string AppendAuditDetail(string? detail, string extra) =>
        string.IsNullOrWhiteSpace(detail) ? extra : $"{detail}; {extra}";

    public static async Task AuditAsync(IAuditWriter audit, Guid orgId, Guid actorMembershipId,
        string action, string resourceKind, Guid resourceId, string outcome, string? detail,
        CancellationToken ct)
    {
        await audit.WriteAsync(orgId, "membership", actorMembershipId.ToString(), action,
            resourceKind, resourceId.ToString(), outcome, detail: detail, ct: ct);
    }
}
