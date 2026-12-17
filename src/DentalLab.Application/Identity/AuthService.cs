// M04: authentication lifecycle (ADR-0005). No enumeration on login (generic failure),
// lockout via Identity, rotating refresh with reuse detection, token-bound flows for reset/confirm.
// Persistence rule: this service owns ONE unit of work per call — every mutation exit saves,
// so outbox/audit rows commit atomically with the business change (single DbContext, no DTC).

using DentalLab.Application.Audit;
using DentalLab.Application.Delivery;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;

namespace DentalLab.Application.Identity;

public sealed record AuthTokens(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAtUtc, Guid SessionId = default);
public sealed record ChangePasswordInput(string CurrentPassword, string NewPassword);
public sealed record MembershipSummary(Guid MembershipId, Guid OrgId, string OrgName, Guid? BranchId, IReadOnlyList<string> Roles, Guid? PortalClinicId = null);
public sealed record LoginOutcome(AuthTokens? Tokens, IReadOnlyList<MembershipSummary> Memberships, bool RequiresSelection);
public sealed record RegisterOutcome(Guid UserId, bool ConfirmationRequired);

public sealed class AuthService(
    IUserAccounts users,
    IMembershipStore memberships,
    IOrganizationStore orgs,
    IRoleStore roles,
    IRefreshTokenStore refreshTokens,
    IDentistPortalScopeStore scopes,
    IJwtIssuer jwt,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    OtpService otp,
    EmailOtpService emailOtp,
    OtpOptions otpOptions,
    IDeliveryGate deliveryGate,
    AuthOptions authOptions)
{
    public async Task<Result<RegisterOutcome>> RegisterWithOutcomeAsync(
        string userName, string email, string password, CancellationToken ct = default)
    {
        if (await users.FindByEmailAsync(email, ct) is not null)
            return Result<RegisterOutcome>.Fail(Errors.Conflict("This email is already registered."));
        if (await users.FindByNameAsync(userName, ct) is not null)
            return Result<RegisterOutcome>.Fail(Errors.Conflict("This username is taken."));

        // Auto-confirm only when confirmation is genuinely impossible to satisfy:
        // either the operator disabled it, or the delivery gate reports that this
        // installation cannot deliver email at all (no SMTP provider). Requiring a
        // confirmation that can never arrive strand every new account behind a
        // generic sign-in failure — the reported installed-build dead end.
        var canDeliverEmail = deliveryGate.CanDeliver(DeliveryChannel.Email, out _);
        var autoConfirm = !authOptions.RequireEmailConfirmation || !canDeliverEmail;
        var created = await users.CreateAsync(userName, email, password, emailConfirmed: autoConfirm, ct);
        if (created.IsFailure) return Result<RegisterOutcome>.Fail(created.Error!);

        await audit.WriteAsync(Guid.Empty, "user", created.Value.ToString(), "user.registered",
            "user", created.Value.ToString(), "success",
            detail: autoConfirm ? $"{email} (auto-confirmed: email delivery is not configured)" : email, ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<RegisterOutcome>.Ok(new RegisterOutcome(created.Value, ConfirmationRequired: !autoConfirm));
    }

    /// <summary>GUID-only registration path for callers that do not need the
    /// confirmation flag (tests, fixtures). The API uses <see cref="RegisterWithOutcomeAsync"/>.</summary>
    public async Task<Result<Guid>> RegisterAsync(
        string userName, string email, string password, CancellationToken ct = default)
    {
        var outcome = await RegisterWithOutcomeAsync(userName, email, password, ct);
        return outcome.IsFailure
            ? Result<Guid>.Fail(outcome.Error!)
            : Result<Guid>.Ok(outcome.Value.UserId);
    }

    /// <summary>
    /// Single call, no intermediate tokens: password verified → if organizationId given (or exactly one
    /// active membership) issue tokens; else return the membership list with RequiresSelection.
    /// </summary>
    public async Task<Result<LoginOutcome>> LoginAsync(
        string userNameOrEmail, string password, Guid? organizationId, CancellationToken ct = default)
    {
        var user = await users.FindByNameAsync(userNameOrEmail, ct)
            ?? await users.FindByEmailAsync(userNameOrEmail, ct);
        if (user is null)
        {
            // Uniform work factor: verify against a dummy hash so an unknown
            // identity is not measurably faster than a wrong password.
            await users.CheckPasswordAsync(Guid.Empty, password, ct);
            await audit.WriteAsync(Guid.Empty, "anonymous", "unknown", "auth.login",
                "user", userNameOrEmail, "failure", detail: "unknown-identity", ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());
        }

        // Verify the credential BEFORE revealing lockout state. Otherwise an
        // unauthenticated probe could enumerate accounts (and their lock state)
        // without knowing the password. A locked account with a wrong password
        // still gets the uniform 401; only a valid password learns it is locked.
        if (!await users.CheckPasswordAsync(user.UserId, password, ct))
        {
            if (!await users.IsLockedOutAsync(user.UserId, ct))
                await users.RecordFailedLoginAsync(user.UserId, ct);
            await audit.WriteAsync(Guid.Empty, "user", user.UserId.ToString(), "auth.login",
                "user", user.UserId.ToString(), "failure", detail: "bad-credential", ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());
        }

        if (await users.IsLockedOutAsync(user.UserId, ct))
        {
            await audit.WriteAsync(Guid.Empty, "user", user.UserId.ToString(), "auth.login",
                "user", user.UserId.ToString(), "failure", detail: "locked-out", ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result<LoginOutcome>.Fail(Errors.AuthenticationLocked());
        }

        // Password first, then confirmation. Checking the password before revealing
        // the confirmation state means the actionable error is only ever shown to
        // someone who already knows the password — no account enumeration — while a
        // new user finally gets a way forward instead of a generic 401.
        if (!user.EmailConfirmed)
        {
            await audit.WriteAsync(Guid.Empty, "user", user.UserId.ToString(), "auth.login",
                "user", user.UserId.ToString(), "failure", detail: "unconfirmed", ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result<LoginOutcome>.Fail(Errors.EmailNotConfirmed());
        }

        // A successful login clears the accumulated lockout strikes; otherwise
        // sporadic past failures would lock the account on the next typo.
        await users.ResetFailedLoginAsync(user.UserId, ct);
        return await IssueForUserAsync(user, organizationId, "password", ct);
    }

    /// <summary>Shared token-issuance tail for password and OTP logins: membership
    /// selection is always server-driven from the account's active memberships,
    /// so OTP login can never mint a cross-org session.</summary>
    private async Task<Result<LoginOutcome>> IssueForUserAsync(
        UserRef user, Guid? organizationId, string via, CancellationToken ct)
    {
        var actives = await memberships.ListActiveByUserAsync(user.UserId, ct);
        if (organizationId.HasValue)
        {
            var match = actives.FirstOrDefault(m => m.OrgId == organizationId.Value);
            if (match is null) return Result<LoginOutcome>.Fail(Errors.Forbidden());
            var tokens = await IssueAsync(user.UserId, match.MembershipId, ct);
            await audit.WriteAsync(match.OrgId, "user", user.UserId.ToString(), "auth.login",
                "membership", match.MembershipId.ToString(), "success", detail: via, ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result<LoginOutcome>.Ok(new LoginOutcome(tokens, [await SummarizeAsync(match.MembershipId, ct)], false));
        }

        if (actives.Count == 1)
        {
            var tokens = await IssueAsync(user.UserId, actives[0].MembershipId, ct);
            await audit.WriteAsync(actives[0].OrgId, "user", user.UserId.ToString(), "auth.login",
                "membership", actives[0].MembershipId.ToString(), "success", detail: via, ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result<LoginOutcome>.Ok(new LoginOutcome(tokens, [await SummarizeAsync(actives[0].MembershipId, ct)], false));
        }

        if (actives.Count == 0)
        {
            // Fresh account, no memberships yet: a LIMITED memberless token so the client can
            // create its first organization. Useless everywhere else (middleware enforces).
            var limited = jwt.IssueMemberlessToken(user.UserId);
            var limitedTokens = new AuthTokens(limited.Token, string.Empty, limited.ExpiresAt);
            await audit.WriteAsync(Guid.Empty, "user", user.UserId.ToString(), "auth.login",
                "user", user.UserId.ToString(), "success", detail: via + ":memberless", ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result<LoginOutcome>.Ok(new LoginOutcome(limitedTokens, [], true));
        }

        var summaries = new List<MembershipSummary>();
        foreach (var m in actives)
            summaries.Add(await SummarizeAsync(m.MembershipId, ct));
        return Result<LoginOutcome>.Ok(new LoginOutcome(null, summaries, true));
    }

    /// <summary>M36: OTP request (login or link). Uniform shape: format errors are
    /// reported, but nothing reveals whether the mobile is bound to an account.
    /// Without a configured SMS provider the result is 503, never a fake 200.</summary>
    public async Task<Result<DateTimeOffset>> RequestOtpAsync(
        string mobileInput, string nationalCodeInput, string purpose, CancellationToken ct = default)
    {
        if (!IranianMobile.TryNormalize(mobileInput, out var mobile))
            return Result<DateTimeOffset>.Fail(Errors.Validation("Mobile number is invalid."));
        if (!IranianNationalCode.IsValidStructure(nationalCodeInput))
            return Result<DateTimeOffset>.Fail(Errors.Validation("National code is invalid."));
        Result<OtpRequestResult> created;
        try
        {
            created = await otp.RequestAsync(mobile, purpose ?? string.Empty, ct);
        }
        catch (InvalidOperationException)
        {
            await audit.WriteAsync(Guid.Empty, "anonymous", "unknown", "auth.otp.requested",
                "user", IdentityBinding.MaskMobile(mobile), "failure", detail: "sms-unavailable", ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result<DateTimeOffset>.Fail(Errors.DependencyUnavailable("sms"));
        }
        if (created.IsFailure) return Result<DateTimeOffset>.Fail(created.Error!);
        await audit.WriteAsync(Guid.Empty, "anonymous", "unknown", "auth.otp.requested",
            "user", IdentityBinding.MaskMobile(mobile), "success", detail: purpose, ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<DateTimeOffset>.Ok(created.Value.ExpiresAtUtc);
    }

    /// <summary>M36: anonymous OTP login. Verifies the challenge, resolves the account
    /// by VERIFIED mobile binding, re-checks the national-code HMAC, then issues tokens
    /// through the same server-driven membership path as password login (via="otp").</summary>
    public async Task<Result<LoginOutcome>> VerifyOtpLoginAsync(
        string mobileInput, string nationalCodeInput, string codeInput, Guid? organizationId,
        CancellationToken ct = default)
    {
        if (!IranianMobile.TryNormalize(mobileInput, out var mobile))
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());
        if (!IranianNationalCode.IsValidStructure(nationalCodeInput))
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());

        if ((await otp.VerifyAsync(mobile, Domain.Identity.OtpPurposes.Login, codeInput, ct)).IsFailure)
        {
            await OtpLoginDeniedAsync(mobile, "bad-credential", ct);
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());
        }
        var user = await users.FindByMobileAsync(mobile, ct);
        if (user is null)
        {
            await OtpLoginDeniedAsync(mobile, "unknown-identity", ct);
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());
        }
        if (await users.IsLockedOutAsync(user.UserId, ct))
        {
            await OtpLoginDeniedAsync(mobile, "locked-out", ct);
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());
        }
        if (string.IsNullOrEmpty(otpOptions.NationalCodePepper))
            return Result<LoginOutcome>.Fail(Errors.Unexpected("OTP identity binding is not configured."));
        var stored = await users.GetNationalCodeHashAsync(user.UserId, ct);
        if (!IdentityBinding.MatchesNationalCode(otpOptions.NationalCodePepper, stored, nationalCodeInput))
        {
            await OtpLoginDeniedAsync(mobile, "identity-mismatch", ct);
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());
        }
        return await IssueForUserAsync(user, organizationId, "otp", ct);
    }

    private async Task OtpLoginDeniedAsync(string mobileE164, string detail, CancellationToken ct)
    {
        await audit.WriteAsync(Guid.Empty, "anonymous", "unknown", "auth.otp.login",
            "user", IdentityBinding.MaskMobile(mobileE164), "failure", detail: detail, ct: ct);
        await uow.SaveChangesAsync(ct);
    }

    /// <summary>M37: email OTP login. The verified code IS the email-ownership
    /// proof (single channel, unlike mobile's mobile+national-code binding), so
    /// the account resolves by registered email and must already exist — email
    /// OTP never creates accounts (registration stays explicit). Lockout and
    /// membership selection reuse the shared tail.</summary>
    public async Task<Result<DateTimeOffset>> RequestEmailOtpAsync(
        string emailInput, string purpose, CancellationToken ct = default)
    {
        var email = IdentityBinding.NormalizeEmail(emailInput);
        if (email is null)
            return Result<DateTimeOffset>.Fail(Errors.Validation("Email address is invalid."));
        // Anonymous surface: only the sign-in purpose is requestable here. Other
        // purposes (email-change / link) are issued by their authenticated flows
        // so nobody can trigger security emails for an account they do not control.
        if (!string.Equals(purpose, OtpPurposes.EmailLogin, StringComparison.Ordinal))
            return Result<DateTimeOffset>.Fail(Errors.Validation("Purpose is not allowed."));
        Result<EmailOtpRequestResult> created;
        try
        {
            created = await emailOtp.RequestAsync(email, purpose ?? string.Empty, ct);
        }
        catch (InvalidOperationException)
        {
            await audit.WriteAsync(Guid.Empty, "anonymous", "unknown", "auth.email-otp.requested",
                "user", IdentityBinding.MaskEmail(email), "failure", detail: "email-unavailable", ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result<DateTimeOffset>.Fail(Errors.DependencyUnavailable("email"));
        }
        if (created.IsFailure) return Result<DateTimeOffset>.Fail(created.Error!);
        await audit.WriteAsync(Guid.Empty, "anonymous", "unknown", "auth.email-otp.requested",
            "user", IdentityBinding.MaskEmail(email), "success", detail: purpose, ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<DateTimeOffset>.Ok(created.Value.ExpiresAtUtc);
    }

    public async Task<Result<LoginOutcome>> VerifyEmailOtpLoginAsync(
        string emailInput, string codeInput, Guid? organizationId, CancellationToken ct = default)
    {
        var email = IdentityBinding.NormalizeEmail(emailInput);
        if (email is null)
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());
        if ((await emailOtp.VerifyAsync(email, Domain.Identity.OtpPurposes.EmailLogin, codeInput, ct)).IsFailure)
        {
            await OtpEmailLoginDeniedAsync(email, "bad-credential", ct);
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());
        }
        var user = await users.FindByEmailAsync(email, ct);
        if (user is null)
        {
            await OtpEmailLoginDeniedAsync(email, "unknown-identity", ct);
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());
        }
        if (await users.IsLockedOutAsync(user.UserId, ct))
        {
            await OtpEmailLoginDeniedAsync(email, "locked-out", ct);
            return Result<LoginOutcome>.Fail(Errors.AuthenticationFailed());
        }
        // The OTP just proved ownership of this address: the verified flag may
        // lag behind a legacy import, so converge it now (idempotent).
        if (!user.EmailConfirmed)
            await users.SetEmailConfirmedAsync(user.UserId, ct);
        return await IssueForUserAsync(user, organizationId, "email-otp", ct);
    }

    private async Task OtpEmailLoginDeniedAsync(string email, string detail, CancellationToken ct)
    {
        await audit.WriteAsync(Guid.Empty, "anonymous", "unknown", "auth.email-otp.login",
            "user", IdentityBinding.MaskEmail(email), "failure", detail: detail, ct: ct);
        await uow.SaveChangesAsync(ct);
    }

    /// <summary>M36: authenticated mobile+code linking. Requires a fresh purpose=link
    /// challenge (possession proven by OTP); uniqueness is enforced per account.
    /// Existing sessions are intentionally left intact: linking ADDS a factor and
    /// requires the current full session plus a fresh OTP, so it cannot weaken the
    /// proof that minted those sessions. The link itself is audited server-side.</summary>
    public async Task<Result> LinkMobileAsync(
        Guid userId, string mobileInput, string nationalCodeInput, string codeInput,
        CancellationToken ct = default)
    {
        if (!IranianMobile.TryNormalize(mobileInput, out var mobile))
            return Result.Fail(Errors.Validation("Mobile number is invalid."));
        if (!IranianNationalCode.IsValidStructure(nationalCodeInput))
            return Result.Fail(Errors.Validation("National code is invalid."));
        if ((await otp.VerifyAsync(mobile, Domain.Identity.OtpPurposes.Link, codeInput, ct)).IsFailure)
            return Result.Fail(Errors.Validation("Code is invalid or expired."));
        if (string.IsNullOrEmpty(otpOptions.NationalCodePepper))
            return Result.Fail(Errors.Unexpected("OTP identity binding is not configured."));
        var bound = await users.SetIdentityBindingAsync(userId, mobile,
            IdentityBinding.HashNationalCode(otpOptions.NationalCodePepper, nationalCodeInput),
            clock.UtcNow, ct);
        if (bound.IsFailure) return bound;
        await audit.WriteAsync(Guid.Empty, "user", userId.ToString(), "auth.mobile.linked",
            "user", IdentityBinding.MaskMobile(mobile), "success", ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result.Ok();
    }

    private async Task<MembershipSummary> SummarizeAsync(Guid membershipId, CancellationToken ct)
    {
        var m = (await memberships.GetAsync(membershipId, ct))!;
        var org = await orgs.GetAsync(m.OrgId, ct);
        var roleIds = await roles.GetMemberRoleIdsAsync(m.MembershipId, ct);
        var all = await roles.ListByOrgAsync(m.OrgId, ct);
        var scope = await scopes.GetByMembershipAsync(m.MembershipId, ct);
        return new MembershipSummary(m.MembershipId, m.OrgId, org?.LegalName ?? "?",
            m.BranchId, all.Where(r => roleIds.Contains(r.RoleId)).Select(r => r.Name).ToList(),
            scope?.ClinicId);
    }

    public async Task<Result<AuthTokens>> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        var row = await refreshTokens.GetByHashAsync(Sha256Of(refreshToken), ct);
        if (row is null || row.RevokedAtUtc.HasValue || row.ExpiresAtUtc <= clock.UtcNow)
            return Result<AuthTokens>.Fail(Errors.AuthenticationFailed());

        var membership = await memberships.GetAsync(row.MembershipId, ct);
        if (membership is null || membership.Status != Domain.Identity.MembershipStatus.Active)
        {
            try
            {
                row.RevokedAtUtc = clock.UtcNow;
                await refreshTokens.UpdateAsync(row, ct);
                await uow.SaveChangesAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A competing rotation already consumed this row; the uniform 401 stands.
            }
            return Result<AuthTokens>.Fail(Errors.AuthenticationFailed());
        }

        row.RevokedAtUtc = clock.UtcNow;
        await refreshTokens.UpdateAsync(row, ct);
        Result<AuthTokens> issued;
        try
        {
            var tokens = await IssueAsync(row.UserId, row.MembershipId, ct);
            await uow.SaveChangesAsync(ct);
            issued = Result<AuthTokens>.Ok(tokens);
        }
        catch (Domain.Common.ConcurrencyConflictException)
        {
            // Lost a simultaneous-refresh race: another request already consumed this
            // token and rotated it. Treat the replay as reuse (revoke the family) and
            // fail closed with the uniform auth error — no oracle, no double issue.
            await RevokeFamilyQuietlyAsync(row.UserId, ct);
            return Result<AuthTokens>.Fail(Errors.AuthenticationFailed());
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Fail closed: any infrastructure failure between revocation and issue
            // (deadlock victim, connection drop, membership removed concurrently)
            // must surface as a uniform 401, never a 500. The revoked row was not
            // persisted (SaveChanges never ran), so the client can safely retry
            // with the same refresh token. Cancellation still propagates.
            return Result<AuthTokens>.Fail(Errors.AuthenticationFailed());
        }
        return issued;
    }

    /// <summary>Refresh-token reuse after rotation = suspected theft: revoke the whole family.
    /// Concurrent reuse attempts converge on one revocation (bulk, idempotent) and each
    /// still fails closed with the typed 401 — never a 500 from the audit save.</summary>
    public async Task<Result<AuthTokens>> RefreshWithReuseDetectionAsync(string refreshToken, CancellationToken ct = default)
    {
        var row = await refreshTokens.GetByHashAsync(Sha256Of(refreshToken), ct);
        if (row is not null && row.RevokedAtUtc.HasValue)
        {
            try
            {
                var revoked = await refreshTokens.RevokeAllForUserAsync(row.UserId, ct);
                if (revoked > 0)
                {
                    await audit.WriteAsync(Guid.Empty, "user", row.UserId.ToString(), "auth.refresh-reuse",
                        "user", row.UserId.ToString(), "denied", detail: "token-family-revoked", ct: ct);
                    await uow.SaveChangesAsync(ct);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Fail closed: the family is already revoked (bulk update) or another
                // request is revoking it. The only correct answer is the same 401.
            }
            return Result<AuthTokens>.Fail(Errors.AuthenticationFailed());
        }
        return await RefreshAsync(refreshToken, ct);
    }

    /// <summary>Best-effort family revocation after a lost rotation race: the replay
    /// is treated as reuse, but the caller still answers 401 if this write fails.</summary>
    private async Task RevokeFamilyQuietlyAsync(Guid userId, CancellationToken ct)
    {
        try
        {
            await refreshTokens.RevokeAllForUserAsync(userId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Fail closed: the caller's 401 is already the correct outcome.
        }
    }

    public async Task<Result> LogoutAsync(string refreshToken, CancellationToken ct = default)    {
        var row = await refreshTokens.GetByHashAsync(Sha256Of(refreshToken), ct);
        if (row is not null && !row.RevokedAtUtc.HasValue)
        {
            row.RevokedAtUtc = clock.UtcNow;
            await refreshTokens.UpdateAsync(row, ct);
            await uow.SaveChangesAsync(ct);
        }
        return Result.Ok();
    }

    public async Task<Result> RequestPasswordResetAsync(string email, Func<string, string, Task> sendLink, CancellationToken ct = default)
    {
        // Never reveal whether the email exists (no enumeration).
        // Fail-closed: without an email provider this is a 503, never a fake 200.
        if (!deliveryGate.CanDeliver(DeliveryChannel.Email, out _))
            return Result.Fail(Errors.DependencyUnavailable("email"));
        var user = await users.FindByEmailAsync(email, ct);
        if (user is not null)
        {
            var token = await users.IssueSecurityTokenAsync(
                user.UserId, Domain.Identity.SecurityTokenPurposes.PasswordReset, TimeSpan.FromHours(1), ct);
            await sendLink(email, token);
            await audit.WriteAsync(Guid.Empty, "user", user.UserId.ToString(), "auth.password-reset.requested",
                "user", user.UserId.ToString(), "success", ct: ct);
            await uow.SaveChangesAsync(ct);
        }
        return Result.Ok();
    }

    public async Task<Result> ConfirmPasswordResetAsync(string email, string token, string newPassword, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(email, ct);
        if (user is null) return Result.Fail(Errors.ResetTokenInvalid());
        if (!await users.RedeemSecurityTokenAsync(
                user.UserId, Domain.Identity.SecurityTokenPurposes.PasswordReset, token, ct))
            return Result.Fail(Errors.ResetTokenInvalid());
        var outcome = await users.ResetPasswordAsync(user.UserId, newPassword, ct);
        if (outcome.IsFailure) return outcome;
        await refreshTokens.RevokeAllForUserAsync(user.UserId, ct);
        await audit.WriteAsync(Guid.Empty, "user", user.UserId.ToString(), "auth.password-reset.completed",
            "user", user.UserId.ToString(), "success", ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> RequestEmailConfirmationAsync(string email, Func<Guid, string, Task> sendLink, CancellationToken ct = default)
    {
        if (!deliveryGate.CanDeliver(DeliveryChannel.Email, out _))
            return Result.Fail(Errors.DependencyUnavailable("email"));
        var user = await users.FindByEmailAsync(email, ct);
        if (user is not null && !user.EmailConfirmed)
        {
            var token = await users.IssueSecurityTokenAsync(
                user.UserId, Domain.Identity.SecurityTokenPurposes.EmailConfirm, TimeSpan.FromDays(2), ct);
            await sendLink(user.UserId, token);
            // Commit the staged token + delivery job (transactional outbox).
            await uow.SaveChangesAsync(ct);
        }
        return Result.Ok();
    }

    public async Task<Result> ConfirmEmailAsync(Guid userId, string token, CancellationToken ct = default)
    {
        if (!await users.RedeemSecurityTokenAsync(
                userId, Domain.Identity.SecurityTokenPurposes.EmailConfirm, token, ct))
            return Result.Fail(Errors.ConfirmTokenInvalid());
        await users.SetEmailConfirmedAsync(userId, ct);
        await audit.WriteAsync(Guid.Empty, "user", userId.ToString(), "auth.email-confirmed",
            "user", userId.ToString(), "success", ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> ChangePasswordAsync(
        Guid userId, ChangePasswordInput input, CancellationToken ct = default)
    {
        var outcome = await users.ChangePasswordAsync(userId, input.CurrentPassword, input.NewPassword, ct);
        if (outcome.IsFailure) return outcome;
        // A password change is the compromise-response action: kill every other
        // session like a completed reset does (same contract as ConfirmPasswordResetAsync).
        // Live access tokens (≤15 min TTL) are intentionally left to expire.
        await refreshTokens.RevokeAllForUserAsync(userId, ct);
        await audit.WriteAsync(Guid.Empty, "user", userId.ToString(), "auth.password-changed",
            "user", userId.ToString(), "success", ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result.Ok();
    }


    private async Task<AuthTokens> IssueAsync(Guid userId, Guid membershipId, CancellationToken ct)
    {
        var membership = (await memberships.GetAsync(membershipId, ct))!;
        var permissions = await memberships.GetPermissionsAsync(membershipId, ct);
        // G06-S1: stamp the portal audience marker for clinic-scoped logins.
        var scope = await scopes.GetByMembershipAsync(membershipId, ct);
        var (token, expiresAt) = jwt.IssueAccessToken(userId, membership, permissions, scope?.ClinicId);
        var refresh = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        // Explicit id: the session hint cookie (ACC-01) and the sessions API both
        // address the row by id, so it must not be a store-generated surprise.
        var sessionId = Guid.NewGuid();
        await refreshTokens.AddAsync(new Domain.Organization.RefreshToken
        {
            Id = sessionId,
            UserId = userId,
            MembershipId = membershipId,
            TokenHash = Sha256Of(refresh),
            ExpiresAtUtc = clock.UtcNow.AddDays(14),
            CreatedAtUtc = clock.UtcNow
        }, ct);
        return new AuthTokens(token, refresh, expiresAt, sessionId);
    }

    internal static string Sha256Of(string value)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes);
    }
}
