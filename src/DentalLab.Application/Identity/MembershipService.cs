// M04: membership lifecycle with SoD guards. Every sensitive change is audited with actor + reason.
// Removed memberships never reactivate (re-invite instead); suspend/remove bump TokenVersion (kills tokens).

using DentalLab.Application.Audit;
using DentalLab.Application.Branding.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Delivery;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using Microsoft.Extensions.Options;

namespace DentalLab.Application.Identity;

public sealed class MembershipService(
    IMembershipStore memberships,
    IOrganizationStore orgs,
    IRoleStore roles,
    IInvitationStore invitations,
    IDentistPortalScopeStore scopes,
    IClinicStore clinics,
    IDentistStore dentists,
    IUserAccounts users,
    IDeliveryQueue deliveries,
    IDeliveryGate gate,
    IOrganizationBrandingStore brands,
    DentalLab.Application.Saas.SaasQuotaService quotas,
    IOptions<MembershipOptions> membershipOptions,
    IAuditWriter audit,
    IAuditReader auditReader,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<Guid>> InviteAsync(
        MembershipContext ctx, string email, IReadOnlyList<Guid> roleIds, Guid? clinicId = null,
        CancellationToken ct = default)
    {
        if (!ctx.Has("users.invite")) return Result<Guid>.Fail(Errors.Forbidden());
        return await InviteCoreAsync(ctx, email, roleIds, clinicId, ct);
    }

    /// <summary>Feature 01: a clinic portal manager invites a roster dentist
    /// into their own clinic. The clinic is always forced from the server-side
    /// portal scope and every granted role stays inside the portal ceiling.</summary>
    public async Task<Result<Guid>> PortalInviteAsync(
        MembershipContext ctx, string email, IReadOnlyList<Guid> roleIds, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.users.manage") || !ctx.PortalClinicId.HasValue)
            return Result<Guid>.Fail(Errors.Forbidden("Portal team management requires a clinic-scoped membership."));
        return await InviteCoreAsync(ctx, email, roleIds, ctx.PortalClinicId.Value, ct);
    }

    private async Task<Result<Guid>> InviteCoreAsync(
        MembershipContext ctx, string email, IReadOnlyList<Guid> roleIds, Guid? clinicId,
        CancellationToken ct)
    {
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        if (!IsEmail(email)) return Result<Guid>.Fail(Errors.Validation("A valid email is required."));
        // Fail closed BEFORE any business row (or staged role repair) is written:
        // an invitation that can never be delivered would be a half-write.
        if (!gate.CanDeliver(DeliveryChannel.Email, out _))
            return Result<Guid>.Fail(DeliveryErrors.EmailUnavailable());
        await EnsureMemberNotificationAccessAsync(ctx.OrgId, ct);
        var existing = await memberships.ListByOrgAsync(ctx.OrgId, ct);
        // Existing ACTIVE membership for that email (resolve user first) → conflict.
        var user = await users.FindByEmailAsync(email, ct);
        if (user is not null && existing.Any(m => m.UserId == user.UserId && m.Status == MembershipStatus.Active))
            return Result<Guid>.Fail(Errors.Conflict("This person is already an active member."));
        // B71: no duplicate pending invitations (token pileup + mail spam). Revoke
        // the pending invitation first, then re-invite for a fresh token.
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var pending = await invitations.ListPendingByOrgAsync(ctx.OrgId, ct);
        if (pending.Any(i => string.Equals(i.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase)))
            return Result<Guid>.Fail(Errors.Conflict("An invitation is already pending for this email; revoke it before re-inviting."));

        var orgRoles = await roles.ListByOrgAsync(ctx.OrgId, ct);
        if (roleIds.Any(id => orgRoles.All(r => r.RoleId != id)))
            return Result<Guid>.Fail(Errors.Validation("Unknown role for this organization."));

        // Same anti-escalation invariant as SetRolesAsync: an inviter cannot mint
        // a member (or later accept an invite) carrying permissions they do not
        // hold themselves. Without this, `users.invite` was equivalent to full
        // administrator because the seeded Administrator role could be attached.
        if (!ctx.IsOwner)
        {
            var grantedPerms = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in roleIds)
                foreach (var p in await roles.GetPermissionsAsync(id, ct))
                    grantedPerms.Add(p);
            var missing = grantedPerms.Where(p => !ctx.Has(p)).ToList();
            if (missing.Count > 0)
                return Result<Guid>.Fail(Errors.Forbidden("You cannot grant permissions you do not hold: " + string.Join(",", missing)));
        }

        // G06-S1 clinic binding: the invitation carries a forced clinic scope.
        // The invitee must be an active roster dentist of that clinic (clinic-
        // verified onboarding, OQ-1 conservative default) and every granted role
        // must sit inside the portal ceiling.
        Guid? boundClinicId = null;
        IReadOnlyList<Guid> effectiveRoleIds = roleIds;
        if (clinicId.HasValue)
        {
            var clinic = await clinics.GetAsync(clinicId.Value, ct);
            if (clinic is null || clinic.OrgId != ctx.OrgId)
                return Result<Guid>.Fail(Errors.NotFound("clinic", clinicId.Value.ToString()));
            if (!clinic.IsActive)
                return Result<Guid>.Fail(Errors.Validation("Clinic-bound invitations require an active clinic."));
            var rosterCheck = await CheckRosterMatchAsync(ctx.OrgId, clinic.ClinicId, email, ct);
            if (rosterCheck.IsFailure) return Result<Guid>.Fail(rosterCheck.Error);
            if (roleIds.Count == 0)
            {
                var dentistRole = await EnsureDentistRoleAsync(ctx.OrgId, ct);
                effectiveRoleIds = [dentistRole];
            }
            // Explicitly named roles must be registered in this organization.
            foreach (var id in effectiveRoleIds)
            {
                var perms = await roles.GetPermissionsAsync(id, ct);
                if (perms.Any(p => !PermissionCatalog.PortalCeiling.Contains(p)))
                    return Result<Guid>.Fail(Errors.Validation("Clinic-bound invitations are limited to portal roles."));
                if (!PermissionCatalog.IsValidPortalGrantSet(perms))
                    return Result<Guid>.Fail(Errors.Validation("Clinic-bound invitations carrying portal.approve must also carry portal.read."));
            }
            boundClinicId = clinic.ClinicId;
        }

        var rawToken = ToBase64Url(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        var orgName = org?.LegalName ?? "?";
        try
        {
            // Feature 40: branded invite display name (published only).
            var latest = await brands.GetLatestPublicationAsync(ctx.OrgId, ct);
            if (!string.IsNullOrWhiteSpace(latest?.DisplayName))
                orgName = latest.DisplayName;
        }
        catch (Exception)
        {
            // Branding must never block invitations.
        }
        var guarded = await quotas.GuardAsync(ctx.OrgId,
            DentalLab.Application.Saas.SaasQuotaService.MeterMembers, 1, async () =>
            {
                var invitation = new Invitation
                {
                    OrgId = ctx.OrgId,
                    Email = email.Trim().ToLowerInvariant(),
                    TokenHash = Sha256Of(rawToken),
                    ExpiresAtUtc = clock.UtcNow.AddDays(membershipOptions.Value.InvitationTtlDays),
                    State = InvitationState.Pending,
                    CreatedByMembershipId = ctx.MembershipId,
                    CreatedAtUtc = clock.UtcNow,
                    InvitedRoleIds = System.Text.Json.JsonSerializer.Serialize(effectiveRoleIds),
                    ClinicId = boundClinicId
                };
                await invitations.AddAsync(invitation, ct);
                // Transactional outbox: invitation row + delivery job commit
                // together — "invited but never emailed" is impossible.
                var messageId = Guid.NewGuid();
                var queued = await deliveries.EnqueueAsync(new DeliveryRequest(
                    messageId,
                    DeliveryChannel.Email,
                    DeliveryPriority.Normal,
                    DeliveryTemplate.Invite,
                    "fa",
                    invitation.Email,
                    System.Text.Json.JsonSerializer.Serialize(new
                    {
                        to = invitation.Email,
                        orgName,
                        invitationId = invitation.InvitationId.ToString("N"),
                        token = rawToken
                    }),
                    invitation.ExpiresAtUtc), ctx.OrgId, messageId.ToString("N"), ct);
                if (queued.IsFailure) return Result<Invitation>.Fail(queued.Error!);
                await uow.SaveChangesAsync(ct);
                return Result<Invitation>.Ok(invitation);
            }, ct);
        if (guarded.IsFailure) return Result<Guid>.Fail(guarded.Error);
        var invitation = guarded.Value;

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "invitation.created",
            "invitation", invitation.InvitationId.ToString(), "success",
            detail: email, reason: string.Join(",", roleIds), ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<Guid>.Ok(invitation.InvitationId);
    }

    public async Task<Result<Guid>> AcceptAsync(
        string token, string userName, string password, CancellationToken ct = default)
    {
        var invitation = await invitations.GetByHashAsync(Sha256Of(token), ct);
        if (invitation is null || invitation.State != InvitationState.Pending || invitation.ExpiresAtUtc <= clock.UtcNow)
            return Result<Guid>.Fail(Errors.Validation("This invitation is invalid or expired."));

        var user = await users.FindByEmailAsync(invitation.Email, ct);
        Guid userId;
        if (user is null)
        {
            var created = await users.CreateAsync(userName, invitation.Email, password, emailConfirmed: true, ct);
            if (created.IsFailure) return created;
            userId = created.Value;
        }
        else
        {
            // Existing account accepting an invite: the typed credentials must
            // match the account (otherwise anyone holding the link could ride
            // on someone else's session identity), and the invitation proves
            // email ownership, so a previously unconfirmed account becomes usable.
            if (!await users.CheckPasswordAsync(user.UserId, password, ct))
                return Result<Guid>.Fail(Errors.Validation("Invalid username or password."));
            if (!user.EmailConfirmed)
                await users.SetEmailConfirmedAsync(user.UserId, ct);
            userId = user.UserId;
        }

        if (await memberships.FindActiveAsync(userId, invitation.OrgId, ct) is not null)
        {
            invitation.State = InvitationState.Accepted;
            await invitations.UpdateAsync(invitation, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException) { /* invitation already consumed concurrently */ }
            return Result<Guid>.Fail(Errors.Conflict("Already an active member."));
        }

        var orgRoles = await roles.ListByOrgAsync(invitation.OrgId, ct);
        var membership = new Membership
        {
            UserId = userId, OrgId = invitation.OrgId, Status = MembershipStatus.Active,
            CreatedAtUtc = clock.UtcNow
        };

        // G06-S1: re-validate the clinic binding at accept time (fail-closed:
        // nothing is created when the clinic or roster match is gone).
        if (invitation.ClinicId.HasValue)
        {
            var clinic = await clinics.GetAsync(invitation.ClinicId.Value, ct);
            if (clinic is null || clinic.OrgId != invitation.OrgId)
                return Result<Guid>.Fail(Errors.NotFound("clinic", invitation.ClinicId.Value.ToString()));
            if (!clinic.IsActive)
                return Result<Guid>.Fail(Errors.Validation("Clinic-bound invitations require an active clinic."));
            var rosterCheck = await CheckRosterMatchAsync(invitation.OrgId, clinic.ClinicId, invitation.Email, ct);
            if (rosterCheck.IsFailure) return Result<Guid>.Fail(rosterCheck.Error);
        }

        // Quota re-check at acceptance (no increment: the pending invitation
        // already counted as a seat). Blocks acceptance after a downgrade.
        var seat = await quotas.DecideAsync(invitation.OrgId, DentalLab.Application.Saas.SaasQuotaService.MeterMembers, 0, ct);
        if (seat.IsFailure) return Result<Guid>.Fail(seat.Error);
        if (!seat.Value.Allowed) return Result<Guid>.Fail(Errors.Conflict(seat.Value.Reason));

        await memberships.AddAsync(membership, ct);
        // Attach surviving roles (roles may have been deleted since the invite; the granted set is audited).
        List<Guid> requested;
        try { requested = System.Text.Json.JsonSerializer.Deserialize<List<Guid>>(invitation.InvitedRoleIds) ?? []; }
        catch (System.Text.Json.JsonException) { requested = []; }
        var surviving = requested.Where(id => orgRoles.Any(r => r.RoleId == id)).ToList();
        if (invitation.ClinicId.HasValue)
        {
            // Ceiling re-check: role permissions may have grown since invite time.
            foreach (var id in surviving)
            {
                var perms = await roles.GetPermissionsAsync(id, ct);
                if (perms.Any(p => !PermissionCatalog.PortalCeiling.Contains(p)))
                    return Result<Guid>.Fail(Errors.Validation("Clinic-bound invitations are limited to portal roles."));
                if (!PermissionCatalog.IsValidPortalGrantSet(perms))
                    return Result<Guid>.Fail(Errors.Validation("Clinic-bound invitations carrying portal.approve must also carry portal.read."));
            }
        }
        await roles.SetMemberRolesAsync(membership.MembershipId, surviving, ct);
        if (invitation.ClinicId.HasValue)
        {
            await scopes.AddAsync(new DentistPortalScope
            {
                MembershipId = membership.MembershipId,
                OrgId = invitation.OrgId,
                ClinicId = invitation.ClinicId.Value,
                CreatedByMembershipId = invitation.CreatedByMembershipId,
                CreatedAtUtc = clock.UtcNow
            }, ct);
        }
        invitation.State = InvitationState.Accepted;
        await invitations.UpdateAsync(invitation, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (Domain.Common.ConcurrencyConflictException)
        {
            // Parallel accept race: unique active-membership (or invitation) write lost.
            // Never 500 here — the invitation is simply already used.
            return Result<Guid>.Fail(Errors.Conflict("This invitation was already used."));
        }

        await audit.WriteAsync(invitation.OrgId, "user", userId.ToString(), "invitation.accepted",
            "membership", membership.MembershipId.ToString(), "success",
            detail: string.Join(",", surviving), ct: ct);
        if (invitation.ClinicId.HasValue)
            await audit.WriteAsync(invitation.OrgId, "user", userId.ToString(), "portal-scope.created",
                "membership", membership.MembershipId.ToString(), "success",
                detail: invitation.ClinicId.Value.ToString(), ct: ct);
        // Phase 3 producer: tell the inviter their invitation was accepted.
        // Same SaveChanges commits the audits above plus the job row (which
        // also flushes the previously-uncommitted accept audits). Best-effort
        // identity: an unresolvable inviter skips silently, never fails accept.
        var inviter = await memberships.GetAsync(invitation.CreatedByMembershipId, ct);
        if (inviter is not null && inviter.UserId != userId)
        {
            var noticeId = Guid.NewGuid();
            await deliveries.EnqueueAsync(new DeliveryRequest(
                noticeId,
                DeliveryChannel.InApp,
                DeliveryPriority.Normal,
                DeliveryTemplate.InAppNotice,
                "fa",
                $"{invitation.OrgId:N}:{inviter.UserId:N}",
                System.Text.Json.JsonSerializer.Serialize(new
                {
                    inapp = new
                    {
                        orgId = invitation.OrgId,
                        recipientUserId = inviter.UserId,
                        eventType = DentalLab.Application.Notifications.NotificationEvents.MemberJoined,
                        category = "workforce",
                        resourceType = "membership",
                        resourceId = membership.MembershipId,
                        caseId = (Guid?)null,
                        actorMembershipId = membership.MembershipId,
                        dedupeKey = $"member-joined:membership:{membership.MembershipId:N}:{inviter.UserId:N}"
                    }
                }),
                null), invitation.OrgId, noticeId.ToString("N"), ct);
        }
        await uow.SaveChangesAsync(ct);
        return Result<Guid>.Ok(membership.MembershipId);
    }

    public async Task<Result> RevokeAsync(MembershipContext ctx, Guid invitationId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.invite")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var invitation = await invitations.GetAsync(invitationId, ct);
        if (invitation is null || invitation.OrgId != ctx.OrgId) return Result.Fail(Errors.NotFound("invitation", invitationId.ToString()));
        if (invitation.State != InvitationState.Pending) return Result.Fail(Errors.Conflict("Only pending invitations can be revoked."));
        invitation.State = InvitationState.Revoked;
        await invitations.UpdateAsync(invitation, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "invitation.revoked",
            "invitation", invitationId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    // ---------- Feature 01: clinic portal team management ----------
    // Every method requires portal.users.manage and forces the clinic from the
    // server-side portal scope. Targets must be portal-scoped to that same
    // clinic; staff memberships of the same organization are invisible (404).

    public async Task<Result<PortalTeamOverview>> GetPortalTeamAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.users.manage") || !ctx.PortalClinicId.HasValue)
            return Result<PortalTeamOverview>.Fail(Errors.Forbidden("Portal team management requires a clinic-scoped membership."));
        var clinicId = ctx.PortalClinicId.Value;

        // Backfill built-in presets for organizations created before Feature 01.
        await EnsurePortalRolesAsync(ctx.OrgId, ct);
        await uow.SaveChangesAsync(ct);

        var orgRoles = await roles.ListByOrgAsync(ctx.OrgId, ct);
        var permissionsByRole = new Dictionary<Guid, IReadOnlyList<string>>();
        foreach (var role in orgRoles)
            permissionsByRole[role.RoleId] = (await roles.GetPermissionsAsync(role.RoleId, ct)).OrderBy(p => p, StringComparer.Ordinal).ToList();

        bool Assignable(IReadOnlyList<string> perms) =>
            perms.Count > 0 && perms.All(PermissionCatalog.PortalCeiling.Contains)
            && PermissionCatalog.IsValidPortalGrantSet(perms);

        PortalTeamRole ToTeamRole(OrgRole role) => new(
            role.RoleId, role.Name, PortalRolePresets.KeyForName(role.Name),
            permissionsByRole.TryGetValue(role.RoleId, out var p) ? p : []);

        var assignableRoles = orgRoles
            .Where(r => permissionsByRole.TryGetValue(r.RoleId, out var p) && Assignable(p))
            .OrderBy(r => r.Name, StringComparer.Ordinal)
            .Select(ToTeamRole)
            .ToList();
        var roleById = orgRoles.ToDictionary(r => r.RoleId);

        var scopeRows = await scopes.ListByClinicAsync(ctx.OrgId, clinicId, ct);
        var members = new List<PortalTeamMember>();
        foreach (var scope in scopeRows)
        {
            if (scope.OrgId != ctx.OrgId || scope.ClinicId != clinicId) continue;
            var membership = await memberships.GetAsync(scope.MembershipId, ct);
            if (membership is null || membership.OrgId != ctx.OrgId) continue;
            var user = await users.FindByIdAsync(membership.UserId, ct);
            var roleIds = await roles.GetMemberRoleIdsAsync(membership.MembershipId, ct);
            var memberRoles = roleIds
                .Where(roleById.ContainsKey)
                .Select(id => ToTeamRole(roleById[id]))
                .OrderBy(r => r.Name, StringComparer.Ordinal)
                .ToList();
            members.Add(new PortalTeamMember(
                membership.MembershipId, user?.UserName ?? "?", user?.Email ?? "?",
                membership.Status.ToString(), membership.MembershipId == ctx.MembershipId,
                membership.CreatedAtUtc, memberRoles));
        }
        members = members.OrderBy(m => m.JoinedAtUtc).ThenBy(m => m.UserName, StringComparer.Ordinal).ToList();

        var pending = await invitations.ListPendingByOrgAsync(ctx.OrgId, ct);
        var pendingInvites = new List<PortalTeamInvitation>();
        foreach (var invitation in pending.Where(i => i.ClinicId == clinicId))
        {
            List<Guid> requested;
            try { requested = System.Text.Json.JsonSerializer.Deserialize<List<Guid>>(invitation.InvitedRoleIds) ?? []; }
            catch (System.Text.Json.JsonException) { requested = []; }
            var inviteRoles = requested
                .Where(roleById.ContainsKey)
                .Select(id => ToTeamRole(roleById[id]))
                .OrderBy(r => r.Name, StringComparer.Ordinal)
                .ToList();
            pendingInvites.Add(new PortalTeamInvitation(
                invitation.InvitationId, invitation.Email, invitation.ExpiresAtUtc, invitation.CreatedAtUtc,
                invitation.ExpiresAtUtc <= clock.UtcNow, inviteRoles));
        }
        pendingInvites = pendingInvites.OrderByDescending(i => i.CreatedAtUtc).ToList();

        return Result<PortalTeamOverview>.Ok(new PortalTeamOverview(members, pendingInvites, assignableRoles));
    }

    public async Task<Result<IReadOnlyList<PortalTeamHistoryEntry>>> GetPortalTeamHistoryAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.users.manage") || !ctx.PortalClinicId.HasValue)
            return Result<IReadOnlyList<PortalTeamHistoryEntry>>.Fail(
                Errors.Forbidden("Portal team management requires a clinic-scoped membership."));
        var clinicId = ctx.PortalClinicId.Value;

        var scopeRows = await scopes.ListByClinicAsync(ctx.OrgId, clinicId, ct);
        var scopedIds = scopeRows.Where(s => s.OrgId == ctx.OrgId && s.ClinicId == clinicId)
            .Select(s => s.MembershipId).ToHashSet();
        var memberLabels = new Dictionary<Guid, string>();
        foreach (var membershipId in scopedIds)
        {
            var member = await memberships.GetAsync(membershipId, ct);
            if (member is null || member.OrgId != ctx.OrgId) continue;
            var user = await users.FindByIdAsync(member.UserId, ct);
            memberLabels[membershipId] = user?.Email ?? user?.UserName ?? "?";
        }
        var invitationLabels = (await invitations.ListByOrgAsync(ctx.OrgId, ct))
            .Where(i => i.ClinicId == clinicId)
            .GroupBy(i => i.InvitationId)
            .ToDictionary(g => g.Key, g => g.First().Email);

        var relevant = new HashSet<string>(StringComparer.Ordinal)
        {
            "invitation.created", "invitation.accepted", "invitation.revoked",
            "portal.invitation.revoked", "portal-scope.created",
            "portal.member.roles-changed", "portal.member.suspended",
            "portal.member.removed", "portal.member.reactivated",
            "membership.suspended", "membership.removed", "membership.reactivated", "role.changed"
        };
        var page = await auditReader.QueryAsync(ctx.OrgId, action: null, from: null, to: null,
            page: 1, pageSize: 200, ct: ct);
        var entries = new List<PortalTeamHistoryEntry>();
        foreach (var evt in page.Items)
        {
            if (entries.Count >= 50) break;
            if (!relevant.Contains(evt.Action)) continue;
            string? target = null;
            if (evt.ResourceKind == "membership" && Guid.TryParse(evt.ResourceId, out var memberId)
                && scopedIds.Contains(memberId) && memberLabels.TryGetValue(memberId, out var memberEmail))
                target = memberEmail;
            else if (evt.ResourceKind == "invitation" && Guid.TryParse(evt.ResourceId, out var invitationId)
                && invitationLabels.TryGetValue(invitationId, out var inviteEmail))
                target = inviteEmail;
            if (target is null) continue;

            string actor;
            if (evt.ActorId == ctx.MembershipId.ToString())
                actor = "you";
            else if (evt.Action == "invitation.accepted")
                actor = "clinic";
            else if (Guid.TryParse(evt.ActorId, out var actorMembershipId) && scopedIds.Contains(actorMembershipId))
                actor = "clinic";
            else if (evt.ActorKind == "system")
                actor = "system";
            else
                actor = "laboratory";

            // Laboratory-entered free-text reasons are not relayed to the clinic;
            // portal-entered reasons stay visible for accountability.
            var reason = actor == "laboratory" ? null : (evt.Reason is { Length: > 0 }
                ? (evt.Reason.Length > 300 ? evt.Reason[..300] : evt.Reason) : null);
            entries.Add(new PortalTeamHistoryEntry(
                evt.Id, evt.Action, target, actor, evt.Outcome, reason, evt.OccurredAtUtc));
        }
        return Result<IReadOnlyList<PortalTeamHistoryEntry>>.Ok(entries);
    }

    public async Task<Result> PortalRevokeInvitationAsync(
        MembershipContext ctx, Guid invitationId, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.users.manage") || !ctx.PortalClinicId.HasValue)
            return Result.Fail(Errors.Forbidden("Portal team management requires a clinic-scoped membership."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var invitation = await invitations.GetAsync(invitationId, ct);
        if (invitation is null || invitation.OrgId != ctx.OrgId
            || invitation.ClinicId != ctx.PortalClinicId.Value)
            return Result.Fail(Errors.NotFound("invitation", invitationId.ToString()));
        if (invitation.State != InvitationState.Pending)
            return Result.Fail(Errors.Conflict("Only pending invitations can be revoked."));
        invitation.State = InvitationState.Revoked;
        await invitations.UpdateAsync(invitation, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "portal.invitation.revoked",
            "invitation", invitationId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result> PortalSetMemberRolesAsync(
        MembershipContext ctx, Guid membershipId, IReadOnlyList<Guid> roleIds, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.users.manage") || !ctx.PortalClinicId.HasValue)
            return Result.Fail(Errors.Forbidden("Portal team management requires a clinic-scoped membership."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        if (membershipId == ctx.MembershipId)
            return Result.Fail(Errors.Forbidden("You cannot change your own roles."));
        var target = await memberships.GetAsync(membershipId, ct);
        var scope = await scopes.GetByMembershipAsync(membershipId, ct);
        if (target is null || target.OrgId != ctx.OrgId || scope is null
            || scope.OrgId != ctx.OrgId || scope.ClinicId != ctx.PortalClinicId.Value)
            return Result.Fail(Errors.NotFound("membership", membershipId.ToString()));
        if (await memberships.IsOwnerAsync(target.MembershipId, ct))
            return Result.Fail(Errors.Forbidden("The organization owner is not a portal member."));
        if (roleIds.Count == 0)
            return Result.Fail(Errors.Validation("At least one portal role is required."));

        var orgRoles = await roles.ListByOrgAsync(ctx.OrgId, ct);
        var granted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var roleId in roleIds.Distinct())
        {
            var role = orgRoles.FirstOrDefault(r => r.RoleId == roleId);
            if (role is null)
                return Result.Fail(Errors.Validation("Unknown role for this organization."));
            var perms = await roles.GetPermissionsAsync(roleId, ct);
            if (perms.Count == 0 || perms.Any(p => !PermissionCatalog.PortalCeiling.Contains(p))
                || !PermissionCatalog.IsPortalRole(perms)
                || !PermissionCatalog.IsValidPortalGrantSet(perms))
                return Result.Fail(Errors.Validation("Clinic portal members may only hold portal roles."));
            foreach (var p in perms) granted.Add(p);
        }
        if (!ctx.IsOwner)
        {
            var missing = granted.Where(p => !ctx.Has(p)).OrderBy(p => p, StringComparer.Ordinal).ToList();
            if (missing.Count > 0)
                return Result.Fail(Errors.Forbidden("You cannot grant permissions you do not hold: " + string.Join(",", missing)));
        }

        await roles.SetMemberRolesAsync(target.MembershipId, roleIds.Distinct().ToList(), ct);
        target.TokenVersion++;
        await memberships.UpdateAsync(target, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "portal.member.roles-changed",
            "membership", target.MembershipId.ToString(), "success", detail: string.Join(",", roleIds), ct: ct);
        return Result.Ok();
    }

    public Task<Result> PortalSuspendMemberAsync(
        MembershipContext ctx, Guid membershipId, string reason, CancellationToken ct = default) =>
        SetPortalMemberStatusAsync(ctx, membershipId, MembershipStatus.Suspended, reason, "portal.member.suspended", ct);

    public Task<Result> PortalRemoveMemberAsync(
        MembershipContext ctx, Guid membershipId, string reason, CancellationToken ct = default) =>
        SetPortalMemberStatusAsync(ctx, membershipId, MembershipStatus.Removed, reason, "portal.member.removed", ct);

    public Task<Result> PortalReactivateMemberAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default) =>
        SetPortalMemberStatusAsync(ctx, membershipId, MembershipStatus.Active, "reactivated", "portal.member.reactivated", ct);

    private async Task<Result> SetPortalMemberStatusAsync(
        MembershipContext ctx, Guid membershipId, MembershipStatus next, string reason,
        string action, CancellationToken ct)
    {
        if (!ctx.Has("portal.users.manage") || !ctx.PortalClinicId.HasValue)
            return Result.Fail(Errors.Forbidden("Portal team management requires a clinic-scoped membership."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        if (membershipId == ctx.MembershipId)
            return Result.Fail(Errors.Forbidden("You cannot change your own membership."));
        if (next is MembershipStatus.Suspended or MembershipStatus.Removed
            && string.IsNullOrWhiteSpace(reason))
            return Result.Fail(Errors.Validation("A reason is required."));
        if (reason.Length > 500)
            return Result.Fail(Errors.Validation("Reason must be 500 characters or fewer."));

        var target = await memberships.GetAsync(membershipId, ct);
        var scope = await scopes.GetByMembershipAsync(membershipId, ct);
        if (target is null || target.OrgId != ctx.OrgId || scope is null
            || scope.OrgId != ctx.OrgId || scope.ClinicId != ctx.PortalClinicId.Value)
            return Result.Fail(Errors.NotFound("membership", membershipId.ToString()));
        if (await memberships.IsOwnerAsync(target.MembershipId, ct))
            return Result.Fail(Errors.Conflict("The organization owner is not a portal member."));

        if (next == MembershipStatus.Active)
        {
            if (target.Status == MembershipStatus.Active) return Result.Ok();
            if (target.Status != MembershipStatus.Suspended)
                return Result.Fail(Errors.Conflict("Only suspended portal members can be reactivated; re-invite removed members."));
            var guarded = await quotas.GuardAsync(ctx.OrgId, DentalLab.Application.Saas.SaasQuotaService.MeterMembers, 1, async () =>
            {
                target.Status = MembershipStatus.Active;
                target.TokenVersion++;
                await memberships.UpdateAsync(target, ct);
                return Result.Ok();
            }, ct);
            if (guarded.IsFailure) return guarded;
            await uow.SaveChangesAsync(ct);
        }
        else
        {
            if (next == MembershipStatus.Suspended && target.Status == MembershipStatus.Removed)
                return Result.Fail(Errors.Conflict("Removed portal members must be re-invited."));
            if (target.Status == next) return Result.Ok();
            target.Status = next;
            target.TokenVersion++;
            await memberships.UpdateAsync(target, ct);
            await uow.SaveChangesAsync(ct);
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), action,
            "membership", target.MembershipId.ToString(), "success",
            reason: next == MembershipStatus.Active ? null : reason.Trim(), ct: ct);
        return Result.Ok();
    }

    public async Task<Result> SuspendAsync(MembershipContext ctx, Guid membershipId, string reason, CancellationToken ct = default) =>
        await SetStatusAsync(ctx, membershipId, MembershipStatus.Suspended, reason, "membership.suspended", ct);

    public async Task<Result> RemoveAsync(MembershipContext ctx, Guid membershipId, string reason, CancellationToken ct = default) =>
        await SetStatusAsync(ctx, membershipId, MembershipStatus.Removed, reason, "membership.removed", ct);

    public async Task<Result> ReactivateAsync(MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var target = await memberships.GetAsync(membershipId, ct);
        if (target is null || target.OrgId != ctx.OrgId) return Result.Fail(Errors.NotFound("membership", membershipId.ToString()));
        if (target.Status != MembershipStatus.Suspended)
            return Result.Fail(Errors.Conflict("Only suspended memberships reactivate; removed members must be re-invited."));
        var guarded = await quotas.GuardAsync(ctx.OrgId, DentalLab.Application.Saas.SaasQuotaService.MeterMembers, 1, async () =>
        {
            target.Status = MembershipStatus.Active;
            await memberships.UpdateAsync(target, ct);
            await uow.SaveChangesAsync(ct);
            return Result.Ok();
        }, ct);
        if (guarded.IsFailure) return guarded;
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "membership.reactivated",
            "membership", membershipId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result> SetBranchAsync(
        MembershipContext ctx, Guid membershipId, Guid? branchId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var target = await memberships.GetAsync(membershipId, ct);
        if (target is null || target.OrgId != ctx.OrgId) return Result.Fail(Errors.NotFound("membership", membershipId.ToString()));
        if (branchId.HasValue)
        {
            var branch = await orgs.GetBranchAsync(branchId.Value, ct);
            if (branch is null || branch.OrgId != ctx.OrgId || !branch.IsActive)
                return Result.Fail(Errors.Validation("Branch does not exist or is inactive in this organization."));
        }
        target.BranchId = branchId;
        target.TokenVersion++;
        await memberships.UpdateAsync(target, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "membership.branch-changed",
            "membership", membershipId.ToString(), "success", detail: branchId?.ToString(), ct: ct);
        return Result.Ok();
    }

    public async Task<Result> SetRolesAsync(
        MembershipContext ctx, Guid membershipId, IReadOnlyList<Guid> roleIds, CancellationToken ct = default)    {
        if (!ctx.Has("roles.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var target = await memberships.GetAsync(membershipId, ct);
        if (target is null || target.OrgId != ctx.OrgId) return Result.Fail(Errors.NotFound("membership", membershipId.ToString()));
        if (target.MembershipId == ctx.MembershipId && !ctx.IsOwner)
            return Result.Fail(Errors.Forbidden("You cannot change your own roles; ask another administrator."));
        if (await memberships.IsOwnerAsync(target.MembershipId, ct) && !ctx.IsOwner)
            return Result.Fail(Errors.Forbidden("Only the owner can change the owner's roles."));

        var orgRoles = await roles.ListByOrgAsync(ctx.OrgId, ct);
        if (roleIds.Any(id => orgRoles.All(r => r.RoleId != id)))
            return Result.Fail(Errors.Validation("Unknown role for this organization."));

        if (!ctx.IsOwner)
        {
            var grantedPerms = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in roleIds)
                foreach (var p in await roles.GetPermissionsAsync(id, ct))
                    grantedPerms.Add(p);
            var missing = grantedPerms.Where(p => !ctx.Has(p)).ToList();
            if (missing.Count > 0)
                return Result.Fail(Errors.Forbidden("You cannot grant permissions you do not hold: " + string.Join(",", missing)));
        }

        // G06-S1 ceiling: a clinic-scoped membership may only ever hold
        // portal roles. roles.manage holders cannot lift a portal principal
        // above the ceiling (threat-model privilege creep). Coherence:
        // portal.approve requires portal.read, so an approve-without-read
        // grant is rejected even though both are inside the ceiling.
        if (await scopes.GetByMembershipAsync(target.MembershipId, ct) is not null)
        {
            foreach (var id in roleIds)
            {
                var perms = await roles.GetPermissionsAsync(id, ct);
                if (perms.Any(p => !PermissionCatalog.PortalCeiling.Contains(p)))
                    return Result.Fail(Errors.Forbidden("Clinic-scoped memberships are limited to portal roles."));
                if (!PermissionCatalog.IsValidPortalGrantSet(perms))
                    return Result.Fail(Errors.Forbidden("Clinic grants carrying portal.approve must also carry portal.read."));
            }
        }

        await roles.SetMemberRolesAsync(target.MembershipId, roleIds, ct);
        target.TokenVersion++;
        await memberships.UpdateAsync(target, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "role.changed",
            "membership", membershipId.ToString(), "success", detail: string.Join(",", roleIds), ct: ct);
        return Result.Ok();
    }

    private async Task<Result> SetStatusAsync(
        MembershipContext ctx, Guid membershipId, MembershipStatus status, string reason,
        string action, CancellationToken ct)
    {
        if (!ctx.Has("users.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        if (string.IsNullOrWhiteSpace(reason)) return Result.Fail(Errors.Validation("A reason is required."));
        if (membershipId == ctx.MembershipId) return Result.Fail(Errors.Forbidden("You cannot change your own membership."));
        var target = await memberships.GetAsync(membershipId, ct);
        if (target is null || target.OrgId != ctx.OrgId) return Result.Fail(Errors.NotFound("membership", membershipId.ToString()));
        if (await memberships.IsOwnerAsync(target.MembershipId, ct))
            return Result.Fail(Errors.Conflict("Transfer ownership first; the owner cannot be suspended or removed."));
        if (target.Status == status) return Result.Ok();

        target.Status = status;
        target.TokenVersion++;
        await memberships.UpdateAsync(target, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), action,
            "membership", membershipId.ToString(), "success", reason: reason, ct: ct);
        return Result.Ok();
    }

    private static bool IsEmail(string value) =>
        value.Contains('@') && value.Length is >= 5 and <= 320;

    /// <summary>G06-S1 clinic-verified onboarding (OQ-1 conservative default):
    /// the invitee email must match an active roster dentist of the clinic.</summary>
    private async Task<Result> CheckRosterMatchAsync(Guid orgId, Guid clinicId, string email, CancellationToken ct)
    {
        var roster = await dentists.ListByClinicAsync(orgId, clinicId, includeInactive: false, ct);
        if (roster.All(d => !string.Equals(d.Email?.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase)))
            return Result.Fail(Errors.Validation("No active dentist record for this email at the clinic; add the dentist to the clinic roster first."));
        return Result.Ok();
    }

    /// <summary>B68 backfill for orgs created before the inbox permission existed.
    /// Runs on the privileged invite path (inviter holds users.invite — never a
    /// self-grant). Additive only: grants notifications.read to the staff roles
    /// when missing; never removes, never creates roles, never touches Dentist.</summary>
    private async Task EnsureMemberNotificationAccessAsync(Guid orgId, CancellationToken ct)
    {
        foreach (var name in new[] { OrganizationService.AdministratorRoleName, OrganizationService.MemberRoleName })
        {
            var role = (await roles.ListByOrgAsync(orgId, ct)).FirstOrDefault(r => r.Name == name);
            if (role is null) continue;
            var current = new HashSet<string>(await roles.GetPermissionsAsync(role.RoleId, ct), StringComparer.Ordinal);
            if (current.Add("notifications.read"))
                await roles.SetPermissionsAsync(role.RoleId, current, ct);
        }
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

    /// <summary>Feature 01: lazy backfill of the clinic portal role presets for
    /// organizations created before the presets existed. Existing roles are never
    /// widened except the exact legacy seeded Dentist shape (read + orders +
    /// approve), which migrates to the expanded dentist baseline.</summary>
    private async Task EnsurePortalRolesAsync(Guid orgId, CancellationToken ct)
    {
        var existing = await roles.ListByOrgAsync(orgId, ct);
        foreach (var preset in PortalRolePresets.All)
        {
            var role = existing.FirstOrDefault(r => r.Name == preset.Name);
            if (role is null)
            {
                var created = new OrgRole { OrgId = orgId, Name = preset.Name, CreatedAtUtc = clock.UtcNow };
                await roles.AddAsync(created, ct);
                await roles.SetPermissionsAsync(created.RoleId, preset.Permissions, ct);
                existing.Add(created);
                continue;
            }
            if (preset.Name == OrganizationService.DentistRoleName)
            {
                var current = new HashSet<string>(await roles.GetPermissionsAsync(role.RoleId, ct), StringComparer.Ordinal);
                if (current.SetEquals(PermissionCatalog.LegacyDentistBaseline))
                {
                    current.UnionWith(PermissionCatalog.DentistRolePermissions);
                    await roles.SetPermissionsAsync(role.RoleId, current, ct);
                }
            }
        }
    }

    /// <summary>Backfill for the built-in Dentist portal role. The expanded
    /// dentist baseline adds uploads, revision requests and communication; a
    /// customized role is left untouched and the invite ceiling check decides
    /// whether it may still be assigned to a clinic user.</summary>
    private async Task<Guid> EnsureDentistRoleAsync(Guid orgId, CancellationToken ct)
    {
        var existing = (await roles.ListByOrgAsync(orgId, ct))
            .FirstOrDefault(r => r.Name == OrganizationService.DentistRoleName);
        if (existing is not null)
        {
            var current = new HashSet<string>(await roles.GetPermissionsAsync(existing.RoleId, ct), StringComparer.Ordinal);
            if (current.SetEquals(PermissionCatalog.LegacyDentistBaseline))
            {
                current.UnionWith(PermissionCatalog.DentistRolePermissions);
                await roles.SetPermissionsAsync(existing.RoleId, current, ct);
                // Save immediately: SetPermissionsAsync replaces grant rows and a
                // later invitation failure must not leave the role without grants.
                await uow.SaveChangesAsync(ct);
            }
            return existing.RoleId;
        }
        var dentist = new OrgRole { OrgId = orgId, Name = OrganizationService.DentistRoleName, CreatedAtUtc = clock.UtcNow };
        await roles.AddAsync(dentist, ct);
        await roles.SetPermissionsAsync(dentist.RoleId, PermissionCatalog.DentistRolePermissions, ct);
        return dentist.RoleId;
    }

    // Effective-permissions attribution (read-only): for the target member,
    // every effective permission with the roles that grant it, plus whether
    // ownership alone grants it. Mirrors MembershipContext.Has exactly:
    // non-owners get the union of their role grants; the owner gets the full
    // catalog via the IsOwner bypass. Tenant-blind 404, users.read gated.
    public async Task<Result<EffectivePermissionsDetails>> GetEffectivePermissionsAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read"))
            return Result<EffectivePermissionsDetails>.Fail(Errors.Forbidden());
        var target = await memberships.GetAsync(membershipId, ct);
        if (target is null || target.OrgId != ctx.OrgId)
            return Result<EffectivePermissionsDetails>.Fail(Errors.NotFound("membership", membershipId.ToString()));
        return Result<EffectivePermissionsDetails>.Ok(await BuildEffectivePermissionsAsync(ctx.OrgId, target.MembershipId, ct));
    }

    /// <summary>Own effective permissions for UI gating. Requires only an
    /// authenticated membership context, never users.read; returns the same
    /// owner/role resolution the authorization middleware applies.</summary>
    public async Task<Result<EffectivePermissionsDetails>> GetOwnPermissionsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var target = await memberships.GetAsync(ctx.MembershipId, ct);
        if (target is null || target.OrgId != ctx.OrgId)
            return Result<EffectivePermissionsDetails>.Fail(Errors.NotFound("membership", ctx.MembershipId.ToString()));
        return Result<EffectivePermissionsDetails>.Ok(await BuildEffectivePermissionsAsync(ctx.OrgId, target.MembershipId, ct));
    }

    private async Task<EffectivePermissionsDetails> BuildEffectivePermissionsAsync(
        Guid orgId, Guid membershipId, CancellationToken ct)
    {
        var roleIds = await roles.GetMemberRoleIdsAsync(membershipId, ct);
        var orgRoles = await roles.ListByOrgAsync(orgId, ct);
        var held = orgRoles.Where(r => roleIds.Contains(r.RoleId)).ToList();
        var isOwner = await memberships.IsOwnerAsync(membershipId, ct);
        var grants = new Dictionary<string, List<EffectivePermissionGrant>>(StringComparer.Ordinal);
        foreach (var role in held)
            foreach (var p in await roles.GetPermissionsAsync(role.RoleId, ct))
            {
                if (!grants.TryGetValue(p, out var list)) grants[p] = list = new();
                list.Add(new EffectivePermissionGrant(role.RoleId, role.Name));
            }
        IEnumerable<string> scope = isOwner ? PermissionCatalog.All : grants.Keys;
        var entries = scope.OrderBy(p => p).Select(p =>
            new EffectivePermissionEntry(p,
                grants.TryGetValue(p, out var list)
                    ? list.OrderBy(g => g.RoleName, StringComparer.Ordinal).ToList()
                    : new List<EffectivePermissionGrant>(),
                isOwner)).ToList();
        return new EffectivePermissionsDetails(membershipId, isOwner, entries);
    }

    public async Task<Result<IReadOnlyList<MemberDetails>>> ListMembersAsync(
        MembershipContext ctx, CancellationToken ct = default)
        => await ListMembersAsync(ctx, null, null, ct);

    /// <summary>B72: org-scoped member search (name/email substring + status).
    /// Unfiltered callers keep the legacy full-roster behavior.</summary>
    public async Task<Result<IReadOnlyList<MemberDetails>>> ListMembersAsync(
        MembershipContext ctx, string? query, string? status, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<MemberDetails>>.Fail(Errors.Forbidden());
        MembershipStatus? parsed = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<MembershipStatus>(status, ignoreCase: true, out var s))
                return Result<IReadOnlyList<MemberDetails>>.Fail(Errors.Validation("Unknown membership status."));
            parsed = s;
        }
        var q = (query ?? string.Empty).Trim();
        if (q.Length > 100)
            return Result<IReadOnlyList<MemberDetails>>.Fail(Errors.Validation("Search text must be 100 characters or fewer."));
        var members = string.IsNullOrEmpty(q) && parsed is null
            ? await memberships.ListByOrgAsync(ctx.OrgId, ct)
            : await memberships.SearchAsync(ctx.OrgId, q, parsed, ct);
        var result = new List<MemberDetails>();
        foreach (var m in members)
        {
            var user = await users.FindByIdAsync(m.UserId, ct);
            var roleIds = await roles.GetMemberRoleIdsAsync(m.MembershipId, ct);
            var all = await roles.ListByOrgAsync(ctx.OrgId, ct);
            result.Add(new MemberDetails(m.MembershipId, m.UserId, user?.UserName ?? "?",
                user?.Email ?? "?", m.Status.ToString(), m.BranchId,
                all.Where(r => roleIds.Contains(r.RoleId)).Select(r => r.Name).ToList()));
        }
        return Result<IReadOnlyList<MemberDetails>>.Ok(result);
    }

    public async Task<Result<IReadOnlyList<InvitationDetails>>> ListPendingInvitationsAsync(
        MembershipContext ctx, CancellationToken ct = default)
        => await ListInvitationsAsync(ctx, includeAll: false, ct);

    public async Task<Result<IReadOnlyList<InvitationDetails>>> ListInvitationsAsync(
        MembershipContext ctx, bool includeAll, CancellationToken ct = default)
    {
        if (!ctx.Has("users.invite")) return Result<IReadOnlyList<InvitationDetails>>.Fail(Errors.Forbidden());
        var rows = includeAll
            ? await invitations.ListByOrgAsync(ctx.OrgId, ct)
            : await invitations.ListPendingByOrgAsync(ctx.OrgId, ct);
        return Result<IReadOnlyList<InvitationDetails>>.Ok(rows
            .Select(i => new InvitationDetails(i.InvitationId, i.Email, i.State.ToString(),
                i.ExpiresAtUtc, i.CreatedAtUtc, i.ClinicId)).ToList());
    }

    private static string Sha256Of(string value) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));

    private static string ToBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
}

/// <summary>Membership-adjacent knobs (validated at startup where bound).</summary>
public sealed class MembershipOptions
{
    public const string SectionName = "Membership";
    [System.ComponentModel.DataAnnotations.Range(1, 30)] public int InvitationTtlDays { get; set; } = 7;
}
