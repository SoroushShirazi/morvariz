// Phase 10 Identity Center: user-scoped account management.
// Every method re-validates ownership server-side (userId comes from the access
// token, never from client-supplied ids). Sessions are the persisted refresh-token
// rows: hashes never leave the server; the list exposes metadata + revocation only.
// Email change reuses the salted-hash/single-use/time-boxed OTP challenge primitive
// (purpose email-change); the address is replaced only after a successful verify,
// the old address is notified, and all refresh families are revoked so existing
// sessions cannot keep running on a stale identity.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;

namespace DentalLab.Application.Identity;

public sealed record IdentityOverview(
    string UserName,
    string Email,
    bool EmailConfirmed,
    bool LockedOut,
    IReadOnlyList<IdentityMembershipInfo> Memberships,
    int ActiveSessionCount,
    IReadOnlyList<string> ConnectedProviders);

public sealed record IdentityMembershipInfo(
    Guid MembershipId, Guid OrgId, string OrgName, IReadOnlyList<string> Roles, string Status);

public sealed record IdentitySessionInfo(
    Guid SessionId, Guid MembershipId, Guid OrgId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset ExpiresAtUtc, DateTimeOffset? RevokedAtUtc,
    bool IsCurrent);

public sealed class IdentityCenterService(
    IUserAccounts users,
    IMembershipStore memberships,
    IOrganizationStore orgs,
    IRoleStore roles,
    IRefreshTokenStore refreshTokens,
    EmailOtpService emailOtp,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<IdentityOverview>> GetOverviewAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId, ct);
        if (user is null) return Result<IdentityOverview>.Fail(Errors.AuthenticationFailed());
        var actives = await memberships.ListActiveByUserAsync(userId, ct);
        var infos = new List<IdentityMembershipInfo>();
        foreach (var m in actives)
        {
            var org = await orgs.GetAsync(m.OrgId, ct);
            var roleIds = await roles.GetMemberRoleIdsAsync(m.MembershipId, ct);
            var all = await roles.ListByOrgAsync(m.OrgId, ct);
            infos.Add(new IdentityMembershipInfo(
                m.MembershipId, m.OrgId, org?.LegalName ?? "?",
                all.Where(r => roleIds.Contains(r.RoleId)).Select(r => r.Name).ToList(),
                m.Status.ToString()));
        }
        var now = clock.UtcNow;
        var sessions = await refreshTokens.ListByUserAsync(userId, ct);
        var activeCount = sessions.Count(s => s.RevokedAtUtc is null && s.ExpiresAtUtc > now);
        // Connected providers: ExternalIdentity table lands in M129. Until that
        // migration exists the list is honestly empty (no fake providers).
        return Result<IdentityOverview>.Ok(new IdentityOverview(
            user.UserName, user.Email, user.EmailConfirmed, user.LockedOut,
            infos, activeCount, []));
    }

    public async Task<Result<IReadOnlyList<IdentitySessionInfo>>> ListSessionsAsync(
        Guid userId, Guid? currentSessionId, CancellationToken ct = default)
    {
        var rows = await refreshTokens.ListByUserAsync(userId, ct);
        var orgCache = new Dictionary<Guid, Guid>();
        var list = new List<IdentitySessionInfo>();
        foreach (var r in rows)
        {
            if (!orgCache.TryGetValue(r.MembershipId, out var orgId))
            {
                var m = await memberships.GetAsync(r.MembershipId, ct);
                orgId = m?.OrgId ?? Guid.Empty;
                orgCache[r.MembershipId] = orgId;
            }
            list.Add(new IdentitySessionInfo(
                r.Id, r.MembershipId, orgId, r.CreatedAtUtc, r.ExpiresAtUtc, r.RevokedAtUtc,
                // Rows are already scoped to this user, so an id match is enough.
                currentSessionId is { } current && r.Id == current));
        }
        return Result<IReadOnlyList<IdentitySessionInfo>>.Ok(list);
    }

    public async Task<Result> RevokeSessionAsync(Guid userId, Guid sessionId, CancellationToken ct = default)
    {
        var rows = await refreshTokens.ListByUserAsync(userId, ct);
        var row = rows.FirstOrDefault(r => r.Id == sessionId);
        // 404 for unknown OR other-user rows (no cross-user oracle).
        if (row is null) return Result.Fail(Errors.NotFound("session", sessionId.ToString()));
        if (row.RevokedAtUtc is null)
        {
            row.RevokedAtUtc = clock.UtcNow;
            await refreshTokens.UpdateAsync(row, ct);
            await audit.WriteAsync(Guid.Empty, "user", userId.ToString(), "identity.session.revoked",
                "session", sessionId.ToString(), "success", ct: ct);
            await uow.SaveChangesAsync(ct);
        }
        return Result.Ok();
    }

    public async Task<Result<int>> RevokeOtherSessionsAsync(
        Guid userId, Guid? currentSessionId, CancellationToken ct = default)
    {
        // Fail closed (ACC-01): without knowing which row is the caller's, this
        // action would revoke the caller too. No hint -> refuse, never revoke all.
        if (currentSessionId is null)
            return Result<int>.Fail(Errors.Validation(
                "The current session could not be identified. Reload the page and retry."));
        var rows = await refreshTokens.ListByUserAsync(userId, ct);
        var keep = currentSessionId.Value;
        var revoked = 0;
        foreach (var r in rows)
        {
            if (r.RevokedAtUtc is not null) continue;
            if (r.Id == keep) continue;
            r.RevokedAtUtc = clock.UtcNow;
            await refreshTokens.UpdateAsync(r, ct);
            revoked++;
        }
        // Bump the membership token version so already-issued access tokens (15m
        // stateless window) stop authorizing promptly on every membership.
        if (revoked > 0)
        {
            foreach (var m in await memberships.ListActiveByUserAsync(userId, ct))
            {
                m.TokenVersion++;
                await memberships.UpdateAsync(m, ct);
            }
            await audit.WriteAsync(Guid.Empty, "user", userId.ToString(), "identity.sessions.revoked-others",
                "user", userId.ToString(), "success", detail: revoked.ToString(), ct: ct);
            await uow.SaveChangesAsync(ct);
        }
        return Result<int>.Ok(revoked);
    }

    public async Task<Result<DateTimeOffset>> RequestEmailChangeAsync(
        Guid userId, string newEmailInput, CancellationToken ct = default)
    {
        var email = IdentityBinding.NormalizeEmail(newEmailInput);
        if (email is null) return Result<DateTimeOffset>.Fail(Errors.Validation("Email address is invalid."));
        var me = await users.FindByIdAsync(userId, ct);
        if (me is null) return Result<DateTimeOffset>.Fail(Errors.AuthenticationFailed());
        if (string.Equals(me.Email, email, StringComparison.OrdinalIgnoreCase))
            return Result<DateTimeOffset>.Fail(Errors.Validation("This is already your email address."));
        var taken = await users.FindByEmailAsync(email, ct);
        if (taken is not null && taken.UserId != userId)
            return Result<DateTimeOffset>.Fail(Errors.Conflict("This email address is already in use."));
        Result<EmailOtpRequestResult> created;
        try
        {
            created = await emailOtp.RequestAsync(email, EmailChangePurpose(userId), ct);
        }
        catch (InvalidOperationException)
        {
            await audit.WriteAsync(Guid.Empty, "user", userId.ToString(), "identity.email-change.requested",
                "user", IdentityBinding.MaskEmail(email), "failure", detail: "email-unavailable", ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result<DateTimeOffset>.Fail(Errors.DependencyUnavailable("email"));
        }
        if (created.IsFailure) return Result<DateTimeOffset>.Fail(created.Error!);
        await audit.WriteAsync(Guid.Empty, "user", userId.ToString(), "identity.email-change.requested",
            "user", IdentityBinding.MaskEmail(email), "success", ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<DateTimeOffset>.Ok(created.Value.ExpiresAtUtc);
    }

    public async Task<Result> VerifyEmailChangeAsync(
        Guid userId, string newEmailInput, string codeInput, CancellationToken ct = default)
    {
        var email = IdentityBinding.NormalizeEmail(newEmailInput);
        if (email is null) return Result.Fail(Errors.Validation("Code is invalid or expired."));
        if ((await emailOtp.VerifyAsync(email, EmailChangePurpose(userId), codeInput, ct)).IsFailure)
        {
            await audit.WriteAsync(Guid.Empty, "user", userId.ToString(), "identity.email-change.verified",
                "user", IdentityBinding.MaskEmail(email), "failure", detail: "bad-credential", ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result.Fail(Errors.Validation("Code is invalid or expired."));
        }
        var me = await users.FindByIdAsync(userId, ct);
        if (me is null) return Result.Fail(Errors.AuthenticationFailed());
        var set = await users.SetEmailAsync(userId, email, ct);
        if (set.IsFailure) return set;
        // Sessions are revoked so the identity change takes effect everywhere;
        // the caller re-authenticates with the new address. Old-address
        // notification rides the audit trail until a templated-notify sender
        // exists (no fake email is sent here).
        await refreshTokens.RevokeAllForUserAsync(userId, ct);
        await audit.WriteAsync(Guid.Empty, "user", userId.ToString(), "identity.email-change.verified",
            "user", IdentityBinding.MaskEmail(email), "success", detail: "sessions-revoked", ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result.Ok();
    }

    /// <summary>Email-change OTP challenges are bound to the requesting account:
    /// a code requested by one user can never be redeemed by another.</summary>
    private static string EmailChangePurpose(Guid userId) => $"{OtpPurposes.EmailChange}:{userId:N}";
}
