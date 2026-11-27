// Batch93: partner lifecycle, scope enforcement, credential show-once model.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Integration;

public sealed record PartnerDetails(
    Guid PartnerId, string Name, string ApplicationName, string? Contact,
    string Status, bool IsTest, string[] ApprovedScopes, DateTimeOffset CreatedAtUtc);

public sealed class PartnerService(
    IPartnerStore partners,
    IPartnerCredentialStore credentials,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    public async Task<Result<IReadOnlyList<PartnerDetails>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("partners.read")) return Result<IReadOnlyList<PartnerDetails>>.Fail(Errors.Forbidden());
        var rows = await partners.ListForOrgAsync(ctx.OrgId, 50, ct);
        return Result<IReadOnlyList<PartnerDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<PartnerDetails>> GetAsync(
        MembershipContext ctx, Guid partnerId, CancellationToken ct = default)
    {
        if (!ctx.Has("partners.read")) return Result<PartnerDetails>.Fail(Errors.Forbidden());
        var row = await partners.GetAsync(partnerId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<PartnerDetails>.Fail(Errors.NotFound("partner", partnerId.ToString()));
        return Result<PartnerDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<PartnerDetails>> RegisterAsync(
        MembershipContext ctx, string name, string applicationName, string? contact,
        string? documentation, string[] requestedScopes, bool isTest, CancellationToken ct = default)
    {
        if (!ctx.Has("partners.manage")) return Result<PartnerDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PartnerDetails>.Fail(writable.Error);
        name = (name ?? string.Empty).Trim();
        applicationName = (applicationName ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200) return Result<PartnerDetails>.Fail(Errors.Validation("Partner name is required (2-200 characters)."));
        if (applicationName.Length is < 2 or > 200) return Result<PartnerDetails>.Fail(Errors.Validation("Application name is required (2-200 characters)."));
        contact = BlankToNull(contact);
        documentation = BlankToNull(documentation);
        if (contact is not null && contact.Length > 200) return Result<PartnerDetails>.Fail(Errors.Validation("Contact is limited to 200 characters."));
        if (documentation is not null && documentation.Length > 2000) return Result<PartnerDetails>.Fail(Errors.Validation("Documentation is limited to 2000 characters."));
        requestedScopes ??= [];
        foreach (var s in requestedScopes)
            if (!PartnerScopes.IsSupported(s))
                return Result<PartnerDetails>.Fail(Errors.Validation($"Unknown scope '{s}'."));
        if (requestedScopes.Length > PartnerScopes.All.Length)
            return Result<PartnerDetails>.Fail(Errors.Validation("Too many scopes requested."));
        var row = new PartnerApplication
        {
            PartnerId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Name = name,
            ApplicationName = applicationName,
            Contact = contact,
            Documentation = documentation,
            // Registration records the request; approval grants it. Nothing is usable before approval.
            ApprovedScopes = string.Empty,
            Status = PartnerStatus.PendingReview,
            IsTest = isTest,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await partners.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PartnerDetails>.Fail(Errors.Conflict("Partner changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "partner.registered",
            "partner", row.PartnerId.ToString(), "success", detail: string.Join(',', requestedScopes), ct: ct);
        return Result<PartnerDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<PartnerDetails>> DecideAsync(
        MembershipContext ctx, Guid partnerId, string status, string[] approvedScopes, string? note,
        CancellationToken ct = default)
    {
        if (!ctx.Has("partners.manage")) return Result<PartnerDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PartnerDetails>.Fail(writable.Error);
        var row = await partners.GetAsync(partnerId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<PartnerDetails>.Fail(Errors.NotFound("partner", partnerId.ToString()));
        status = (status ?? string.Empty).Trim();
        if (status is not PartnerStatus.Approved and not PartnerStatus.Suspended
            and not PartnerStatus.Revoked and not PartnerStatus.PendingReview)
            return Result<PartnerDetails>.Fail(Errors.Validation("Decision must be Approved, Suspended, Revoked, or PendingReview."));
        approvedScopes ??= [];
        foreach (var s in approvedScopes)
            if (!PartnerScopes.IsSupported(s))
                return Result<PartnerDetails>.Fail(Errors.Validation($"Unknown scope '{s}'."));
        note = BlankToNull(note);
        if (note is not null && note.Length > 1000)
            return Result<PartnerDetails>.Fail(Errors.Validation("Note is limited to 1000 characters."));
        if (status == PartnerStatus.Approved && approvedScopes.Length == 0)
            return Result<PartnerDetails>.Fail(Errors.Validation("Approval requires at least one scope."));
        row.Status = status;
        row.ApprovedScopes = status == PartnerStatus.Approved ? string.Join(',', approvedScopes) : row.ApprovedScopes;
        row.DecidedByMembershipId = ctx.MembershipId;
        row.DecidedAtUtc = clock.UtcNow;
        row.DecisionNote = note;
        row.UpdatedAtUtc = clock.UtcNow;
        await partners.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PartnerDetails>.Fail(Errors.Conflict("Partner changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "partner.decided",
            "partner", row.PartnerId.ToString(), "success", detail: status, ct: ct);
        return Result<PartnerDetails>.Ok(ToDetails(row));
    }

    private static PartnerDetails ToDetails(PartnerApplication r) => new(
        r.PartnerId, r.Name, r.ApplicationName, r.Contact, r.Status, r.IsTest,
        r.ApprovedScopes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
        r.CreatedAtUtc);
}

public sealed record CredentialDetails(
    Guid CredentialId, Guid PartnerId, string KeyPrefix, string Label,
    DateTimeOffset? ExpiresAtUtc, DateTimeOffset? RevokedAtUtc, DateTimeOffset? LastUsedAtUtc,
    DateTimeOffset CreatedAtUtc);

public sealed class PartnerCredentialService(
    IPartnerStore partners,
    IPartnerCredentialStore credentials,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<IReadOnlyList<CredentialDetails>>> ListAsync(
        MembershipContext ctx, Guid partnerId, CancellationToken ct = default)
    {
        if (!ctx.Has("partners.read")) return Result<IReadOnlyList<CredentialDetails>>.Fail(Errors.Forbidden());
        var app = await partners.GetAsync(partnerId, ct);
        if (app is null || app.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<CredentialDetails>>.Fail(Errors.NotFound("partner", partnerId.ToString()));
        var rows = await credentials.ListForPartnerAsync(ctx.OrgId, partnerId, ct);
        return Result<IReadOnlyList<CredentialDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    /// <summary>Issues a credential. The raw key is returned exactly once;
    /// only its hash persists. Callers must display it now or lose it.</summary>
    public async Task<Result<(CredentialDetails Details, string RawKey)>> IssueAsync(
        MembershipContext ctx, Guid partnerId, string label, DateTimeOffset? expiresAtUtc,
        CancellationToken ct = default)
    {
        if (!ctx.Has("partners.manage")) return Result<(CredentialDetails, string)>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<(CredentialDetails, string)>.Fail(writable.Error);
        var app = await partners.GetAsync(partnerId, ct);
        if (app is null || app.OrgId != ctx.OrgId)
            return Result<(CredentialDetails, string)>.Fail(Errors.NotFound("partner", partnerId.ToString()));
        if (app.Status != PartnerStatus.Approved)
            return Result<(CredentialDetails, string)>.Fail(Errors.Conflict("Credentials issue only to approved partners."));
        label = (label ?? string.Empty).Trim();
        if (label.Length is < 2 or > 100)
            return Result<(CredentialDetails, string)>.Fail(Errors.Validation("Label is required (2-100 characters)."));
        if (expiresAtUtc.HasValue && expiresAtUtc.Value <= clock.UtcNow)
            return Result<(CredentialDetails, string)>.Fail(Errors.Validation("Expiry must be in the future."));
        var rawKey = PartnerAuth.NewKey(out var hash, out var prefix);
        var row = new PartnerCredential
        {
            CredentialId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            PartnerId = partnerId,
            KeyHash = hash,
            KeyPrefix = prefix,
            Label = label,
            ExpiresAtUtc = expiresAtUtc,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await credentials.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<(CredentialDetails, string)>.Fail(Errors.Conflict("Credential changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "partner.credential.issued",
            "partner", partnerId.ToString(), "success", detail: prefix, ct: ct);
        return Result<(CredentialDetails, string)>.Ok((ToDetails(row), rawKey));
    }

    public async Task<Result> RevokeAsync(
        MembershipContext ctx, Guid credentialId, CancellationToken ct = default)
    {
        if (!ctx.Has("partners.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var row = await credentials.GetAsync(credentialId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("credential", credentialId.ToString()));
        if (row.RevokedAtUtc.HasValue) return Result.Ok();
        row.RevokedAtUtc = clock.UtcNow;
        await credentials.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Credential changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "partner.credential.revoked",
            "partner", row.PartnerId.ToString(), "success", detail: row.KeyPrefix, ct: ct);
        return Result.Ok();
    }

    /// <summary>Atomic rotation: issues the replacement and revokes the old
    /// credential in the same unit of work. The old key stops working the
    /// moment this commits; the new raw key is returned exactly once. A
    /// concurrent second rotation fails on the already-revoked row.</summary>
    public async Task<Result<(CredentialDetails Details, string RawKey)>> RotateAsync(
        MembershipContext ctx, Guid credentialId, string label, CancellationToken ct = default)
    {
        if (!ctx.Has("partners.manage")) return Result<(CredentialDetails, string)>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<(CredentialDetails, string)>.Fail(writable.Error);
        var old = await credentials.GetAsync(credentialId, ct);
        if (old is null || old.OrgId != ctx.OrgId)
            return Result<(CredentialDetails, string)>.Fail(Errors.NotFound("credential", credentialId.ToString()));
        if (old.RevokedAtUtc.HasValue)
            return Result<(CredentialDetails, string)>.Fail(Errors.Conflict("A revoked credential cannot be rotated; issue a new one."));
        var app = await partners.GetAsync(old.PartnerId, ct);
        if (app is null || app.OrgId != ctx.OrgId)
            return Result<(CredentialDetails, string)>.Fail(Errors.NotFound("partner", old.PartnerId.ToString()));
        if (app.Status != PartnerStatus.Approved)
            return Result<(CredentialDetails, string)>.Fail(Errors.Conflict("Rotation requires an approved partner."));
        label = (label ?? string.Empty).Trim();
        if (label.Length is < 2 or > 100)
            return Result<(CredentialDetails, string)>.Fail(Errors.Validation("Label is required (2-100 characters)."));
        var rawKey = PartnerAuth.NewKey(out var hash, out var prefix);
        var now = clock.UtcNow;
        var next = new PartnerCredential
        {
            CredentialId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            PartnerId = old.PartnerId,
            KeyHash = hash,
            KeyPrefix = prefix,
            Label = label,
            ExpiresAtUtc = old.ExpiresAtUtc,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now
        };
        old.RevokedAtUtc = now;
        await credentials.UpdateAsync(old, ct);
        await credentials.AddAsync(next, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<(CredentialDetails, string)>.Fail(Errors.Conflict("Credential changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "partner.credential.rotated",
            "partner", old.PartnerId.ToString(), "success", detail: $"{old.KeyPrefix} -> {prefix}", ct: ct);
        return Result<(CredentialDetails, string)>.Ok((ToDetails(next), rawKey));
    }

    /// <summary>Best-effort last-used tracking for credential hygiene views.
    /// Never fails the calling request.</summary>
    public async Task TouchAsync(Guid credentialId, CancellationToken ct = default)
    {
        try
        {
            var row = await credentials.GetAsync(credentialId, ct);
            if (row is null) return;
            row.LastUsedAtUtc = clock.UtcNow;
            await credentials.UpdateAsync(row, ct);
            await uow.SaveChangesAsync(ct);
        }
        catch (Exception) { /* hygiene only */ }
    }

    private static CredentialDetails ToDetails(PartnerCredential r) => new(
        r.CredentialId, r.PartnerId, r.KeyPrefix, r.Label,
        r.ExpiresAtUtc, r.RevokedAtUtc, r.LastUsedAtUtc, r.CreatedAtUtc);
}
