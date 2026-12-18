// Licensing: single source of truth for issuing, renewing, revoking and reading
// licenses. Every state change is saved and then audited through IAuditWriter;
// the access mode itself is computed by the pure LicensePolicy (Domain) so the
// guard, the middleware and the banner can never disagree.
//
// Operator actions reuse SaasPlatformAccess (the configured-operator boundary the
// existing platform plane uses) — organization ownership is not a license credential.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Saas;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Licensing;
using Microsoft.Extensions.Options;
using DentalLab.Application.Licensing.Ports;

namespace DentalLab.Application.Licensing;

public sealed record LicenseIssueRequest(
    Guid OrgId, string PlanCode, string? DeviceId, int? Seats, string? Notes, DateTimeOffset? ExpiresAtUtc);

public sealed record LicenseRenewRequest(DateTimeOffset? ExpiresAtUtc, int? Seats, string? Notes);

public sealed record LicenseDetails(
    Guid LicenseId, Guid OrgId, string? DeviceId, string PlanCode, int? Seats,
    IReadOnlyList<string> Features, DateTimeOffset IssuedAtUtc, DateTimeOffset ExpiresAtUtc,
    string Status, string Mode, string Code, long RemainingSeconds, string Source,
    string? Notes, string? IssuedBy, DateTimeOffset? RevokedAtUtc, string? RevokeReason,
    DateTimeOffset? LastSeenAtUtc);

/// <summary>Banner payload: plan, expiry, remaining seconds, mode, seats used/limit, source.</summary>
public sealed record LicenseStatusView(
    bool Licensed, Guid? LicenseId, Guid OrgId, string? PlanCode, DateTimeOffset? ExpiresAtUtc,
    long RemainingSeconds, string Mode, string Code, int? SeatLimit, int SeatsUsed,
    string? Source, string? DeviceId);

public sealed class LicenseService(
    ILicenseStore store,
    ILicenseFileSource fileSource,
    IMembershipStore memberships,
    SaasPlatformAccess platform,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOptions<LicensingOptions> options)
{
    // ------------------------------------------------------------------ writes

    public async Task<Result<LicenseDetails>> IssueAsync(
        MembershipContext ctx, LicenseIssueRequest request, CancellationToken ct = default)
    {
        var denied = await RequireOperatorAsync(ctx, ct);
        if (denied is not null) return Result<LicenseDetails>.Fail(denied);
        if (request.OrgId == Guid.Empty)
            return Result<LicenseDetails>.Fail(Errors.Validation("An organization is required."));

        var plan = LicensePlans.Find(request.PlanCode);
        if (plan is null)
            return Result<LicenseDetails>.Fail(Errors.Validation(
                $"Unknown plan preset '{request.PlanCode}'. Known presets: {string.Join(", ", LicensePlans.All.Select(p => p.Code))}."));

        var now = clock.UtcNow;
        var seats = request.Seats ?? plan.Seats;
        if (seats is <= 0)
            return Result<LicenseDetails>.Fail(Errors.Validation("Seats must be positive (omit for unlimited)."));

        var expiresAt = request.ExpiresAtUtc ?? now.Add(plan.Duration);
        if (expiresAt <= now)
            return Result<LicenseDetails>.Fail(Errors.Validation("The expiry must be in the future."));

        var row = new License
        {
            LicenseId = Guid.NewGuid(),
            OrgId = request.OrgId,
            DeviceId = Normalize(request.DeviceId),
            PlanCode = plan.Code,
            Seats = seats,
            IssuedAtUtc = now,
            ExpiresAtUtc = expiresAt,
            Status = LicenseStatus.Active,
            Source = LicenseSource.Online,
            Notes = request.Notes?.Trim(),
            IssuedBy = ctx.UserId.ToString()
        }.SetFeatures(plan.Features);

        await store.AddAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(row.OrgId, "user", ctx.UserId.ToString(), "license.issued",
            "license", row.LicenseId.ToString(), "success",
            detail: $"{row.PlanCode} seats={row.Seats?.ToString() ?? "unlimited"} expires={LicenseFile.FormatUtc(row.ExpiresAtUtc)} device={row.DeviceId ?? "any"}",
            ct: ct);
        return Result<LicenseDetails>.Ok(ToDetails(row, now, row.DeviceId));
    }

    public async Task<Result<LicenseDetails>> RenewAsync(
        MembershipContext ctx, Guid licenseId, LicenseRenewRequest request, CancellationToken ct = default)
    {
        var denied = await RequireOperatorAsync(ctx, ct);
        if (denied is not null) return Result<LicenseDetails>.Fail(denied);
        var row = await store.GetAsync(licenseId, ct);
        if (row is null) return Result<LicenseDetails>.Fail(Errors.NotFound("license", licenseId.ToString()));

        if (string.Equals(row.Status, LicenseStatus.Revoked, StringComparison.Ordinal))
            return Result<LicenseDetails>.Fail(Errors.Conflict(
                "A revoked license cannot be renewed; issue a new license instead."));

        var now = clock.UtcNow;
        var plan = LicensePlans.Find(row.PlanCode);
        var baseFrom = row.ExpiresAtUtc > now ? row.ExpiresAtUtc : now;
        var expiresAt = request.ExpiresAtUtc ?? baseFrom.Add(plan?.Duration ?? TimeSpan.FromDays(365));
        if (expiresAt <= row.ExpiresAtUtc)
            return Result<LicenseDetails>.Fail(Errors.Validation(
                "A renewal must extend the current expiry."));
        if (request.Seats is <= 0)
            return Result<LicenseDetails>.Fail(Errors.Validation("Seats must be positive (omit for unlimited)."));

        row.ExpiresAtUtc = expiresAt;
        if (request.Seats is not null) row.Seats = request.Seats;
        if (!string.IsNullOrWhiteSpace(request.Notes)) row.Notes = request.Notes.Trim();
        row.IssuedBy = ctx.UserId.ToString();
        await store.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<LicenseDetails>.Fail(Errors.Conflict("License changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(row.OrgId, "user", ctx.UserId.ToString(), "license.renewed",
            "license", row.LicenseId.ToString(), "success",
            detail: $"expires={LicenseFile.FormatUtc(row.ExpiresAtUtc)} seats={row.Seats?.ToString() ?? "unlimited"}",
            ct: ct);
        return Result<LicenseDetails>.Ok(ToDetails(row, now, row.DeviceId));
    }

    public async Task<Result<LicenseDetails>> RevokeAsync(
        MembershipContext ctx, Guid licenseId, string? reason, CancellationToken ct = default)
    {
        var denied = await RequireOperatorAsync(ctx, ct);
        if (denied is not null) return Result<LicenseDetails>.Fail(denied);
        if (string.IsNullOrWhiteSpace(reason))
            return Result<LicenseDetails>.Fail(Errors.Validation("A revocation reason is required."));
        var row = await store.GetAsync(licenseId, ct);
        if (row is null) return Result<LicenseDetails>.Fail(Errors.NotFound("license", licenseId.ToString()));
        if (string.Equals(row.Status, LicenseStatus.Revoked, StringComparison.Ordinal))
            return Result<LicenseDetails>.Fail(Errors.Conflict("The license is already revoked."));

        var now = clock.UtcNow;
        row.Status = LicenseStatus.Revoked;
        row.RevokedAtUtc = now;
        row.RevokeReason = reason.Trim();
        await store.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<LicenseDetails>.Fail(Errors.Conflict("License changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(row.OrgId, "user", ctx.UserId.ToString(), "license.revoked",
            "license", row.LicenseId.ToString(), "success", reason: row.RevokeReason, ct: ct);
        return Result<LicenseDetails>.Ok(ToDetails(row, now, row.DeviceId));
    }

    /// <summary>Best-effort heartbeat. Never moves the stored clock backwards (that would
    /// erase tamper evidence); only the first observation is audited as an activation.</summary>
    public async Task<Result> TouchAsync(Guid licenseId, DateTimeOffset now, CancellationToken ct = default)
    {
        var row = await store.GetAsync(licenseId, ct);
        if (row is null) return Result.Fail(Errors.NotFound("license", licenseId.ToString()));
        if (row.LastSeenAtUtc is { } seen && now <= seen) return Result.Ok();
        var first = row.LastSeenAtUtc is null;
        row.LastSeenAtUtc = now;
        await store.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result.Ok(); }
        if (first)
            await audit.WriteAsync(row.OrgId, "system", "license", "license.activated",
                "license", row.LicenseId.ToString(), "success",
                detail: $"device={row.DeviceId ?? "any"} source={row.Source}", ct: ct);
        return Result.Ok();
    }

    // ------------------------------------------------------------------- reads

    public async Task<Result<IReadOnlyList<LicenseDetails>>> ListAsync(
        MembershipContext ctx, Guid? orgId, int cap = 200, CancellationToken ct = default)
    {
        var denied = await RequireOperatorAsync(ctx, ct);
        if (denied is not null) return Result<IReadOnlyList<LicenseDetails>>.Fail(denied);
        var now = clock.UtcNow;
        var rows = await store.ListAsync(orgId, cap, ct);
        // Operator-facing rows describe the license itself, not this operator machine,
        // so the device is evaluated against its own binding (never shows a false mismatch).
        var details = rows.Select(r => ToDetails(r, now, r.DeviceId)).ToList();
        return Result<IReadOnlyList<LicenseDetails>>.Ok(details);
    }

    public async Task<Result<LicenseStatusView>> StatusAsync(
        Guid orgId, string? deviceId, CancellationToken ct = default)
    {
        if (orgId == Guid.Empty)
            return Result<LicenseStatusView>.Fail(Errors.Validation("An organization is required."));
        // A valid morvariz.lic is enough to license an installation: refresh it first.
        await ImportFileAsync(ct);

        var now = clock.UtcNow;
        var row = await LoadEffectiveAsync(orgId, ct);
        var seatsUsed = await CountActiveSeatsAsync(orgId, ct);
        if (row is null)
            return Result<LicenseStatusView>.Ok(new LicenseStatusView(
                false, null, orgId, null, null, 0, LicensePolicy.Unlicensed.Mode,
                LicensePolicy.Unlicensed.Code, null, seatsUsed, null, deviceId));

        var evaluation = LicensePolicy.Evaluate(row, now, deviceId, row.LastSeenAtUtc);
        await TouchAsync(row.LicenseId, now, ct);
        return Result<LicenseStatusView>.Ok(new LicenseStatusView(
            true, row.LicenseId, orgId, row.PlanCode, row.ExpiresAtUtc,
            LicensePolicy.RemainingSeconds(row, now), evaluation.Mode, evaluation.Code,
            row.Seats, seatsUsed, row.Source, row.DeviceId));
    }

    /// <summary>Effective mode/code for the request's organization. No license row means
    /// the installation is not licensed yet: reads and writes stay open (unmanaged).</summary>
    public async Task<Result<LicenseEvaluation>> EffectiveForOrgAsync(
        Guid orgId, string? deviceId, CancellationToken ct = default)
    {
        if (orgId == Guid.Empty)
            return Result<LicenseEvaluation>.Fail(Errors.Validation("An organization is required."));
        await ImportFileAsync(ct);
        var row = await LoadEffectiveAsync(orgId, ct);
        return Result<LicenseEvaluation>.Ok(
            LicensePolicy.Evaluate(row, clock.UtcNow, deviceId, row?.LastSeenAtUtc));
    }

    // ------------------------------------------------------------- offline file

    /// <summary>
    /// Verifies morvariz.lic and creates/updates the matching source:"file" row.
    /// Idempotent: an unchanged file writes nothing. An online row always wins, and a
    /// revoked row is never resurrected by a file. An invalid file is ignored (the
    /// reason is logged by the file source) and the current online state is kept.
    /// </summary>
    public async Task<Result<License?>> ImportFileAsync(CancellationToken ct = default)
    {
        var read = fileSource.Read();
        if (!read.Found || read.Payload is null) return Result<License?>.OkOrNull(null);
        var payload = read.Payload;

        var existing = await store.GetAsync(payload.LicenseId, ct);
        if (existing is not null)
        {
            if (string.Equals(existing.Status, LicenseStatus.Revoked, StringComparison.Ordinal))
                return Result<License?>.OkOrNull(existing);
            if (!string.Equals(existing.Source, LicenseSource.File, StringComparison.Ordinal))
                return Result<License?>.OkOrNull(existing);
            var featuresJson = LicenseFeatures.Serialize(payload.Features);
            var unchanged = existing.OrgId == payload.OrgId
                && existing.ExpiresAtUtc == payload.ExpiresAtUtc
                && existing.Seats == payload.Seats
                && existing.PlanCode == payload.PlanCode
                && existing.DeviceId == Normalize(payload.DeviceId)
                && existing.FeaturesJson == featuresJson;
            if (unchanged) return Result<License?>.OkOrNull(existing);

            existing.OrgId = payload.OrgId;
            existing.DeviceId = Normalize(payload.DeviceId);
            existing.PlanCode = payload.PlanCode;
            existing.Seats = payload.Seats;
            existing.ExpiresAtUtc = payload.ExpiresAtUtc;
            existing.IssuedAtUtc = payload.IssuedAtUtc;
            existing.FeaturesJson = featuresJson;
            await store.UpdateAsync(existing, ct);
            await uow.SaveChangesAsync(ct);
            await audit.WriteAsync(existing.OrgId, "system", "license-file", "license.file-imported",
                "license", existing.LicenseId.ToString(), "success",
                detail: $"updated {existing.PlanCode} expires={LicenseFile.FormatUtc(existing.ExpiresAtUtc)}",
                ct: ct);
            return Result<License?>.OkOrNull(existing);
        }

        var row = new License
        {
            LicenseId = payload.LicenseId,
            OrgId = payload.OrgId,
            DeviceId = Normalize(payload.DeviceId),
            PlanCode = payload.PlanCode,
            Seats = payload.Seats,
            FeaturesJson = LicenseFeatures.Serialize(payload.Features),
            IssuedAtUtc = payload.IssuedAtUtc,
            ExpiresAtUtc = payload.ExpiresAtUtc,
            Status = LicenseStatus.Active,
            Source = LicenseSource.File,
            Notes = $"Imported from {LicenseFile.FileName}",
            IssuedBy = "operator-file"
        };
        await store.AddAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(row.OrgId, "system", "license-file", "license.file-imported",
            "license", row.LicenseId.ToString(), "success",
            detail: $"created {row.PlanCode} expires={LicenseFile.FormatUtc(row.ExpiresAtUtc)} device={row.DeviceId ?? "any"}",
            ct: ct);
        return Result<License?>.OkOrNull(row);
    }

    public async Task<Result<LicenseDetails>> GetAsync(
        MembershipContext ctx, Guid licenseId, CancellationToken ct = default)
    {
        var denied = await RequireOperatorAsync(ctx, ct);
        if (denied is not null) return Result<LicenseDetails>.Fail(denied);
        var row = await store.GetAsync(licenseId, ct);
        return row is null
            ? Result<LicenseDetails>.Fail(Errors.NotFound("license", licenseId.ToString()))
            : Result<LicenseDetails>.Ok(ToDetails(row, clock.UtcNow, row.DeviceId));
    }

    /// <summary>Signs the row for the operator console download. Returns a conflict when
    /// no private key is configured on this host (the API never requires one to run).</summary>
    public Result<string> ExportFile(LicenseDetails license)
    {
        var privateKey = options.Value.PrivateKey;
        if (string.IsNullOrWhiteSpace(privateKey))
            return Result<string>.Fail(Errors.Conflict(
                "This host has no license signing key (Licensing:PrivateKey). " +
                "Export the .lic file from the operator console instead."));
        try
        {
            var payload = new LicenseFilePayload(
                LicenseFile.Version, license.LicenseId, license.OrgId, license.DeviceId, license.PlanCode,
                license.Seats, license.Features, license.IssuedAtUtc, license.ExpiresAtUtc);
            return Result<string>.Ok(LicenseFile.CreateEnvelopeJson(payload, privateKey));
        }
        catch (Exception ex) when (ex is FormatException or System.Security.Cryptography.CryptographicException)
        {
            return Result<string>.Fail(Errors.Conflict(
                "The configured license signing key could not be used; check Licensing:PrivateKey."));
        }
    }

    // ----------------------------------------------------------------- helpers

    /// <summary>The governing row is the most recently issued one, so a revocation (or a
    /// newer reissue) always takes effect even while an older row is still in date.</summary>
    private async Task<License?> LoadEffectiveAsync(Guid orgId, CancellationToken ct)
    {
        var rows = await store.ListByOrgAsync(orgId, ct);
        return rows
            .OrderByDescending(r => r.IssuedAtUtc)
            .ThenByDescending(r => r.ExpiresAtUtc)
            .FirstOrDefault();
    }

    private async Task<int> CountActiveSeatsAsync(Guid orgId, CancellationToken ct)
    {
        var members = await memberships.ListByOrgAsync(orgId, ct);
        return members.Count(m => m.Status == MembershipStatus.Active);
    }

    private async Task<Error?> RequireOperatorAsync(MembershipContext ctx, CancellationToken ct)
    {
        var identity = await platform.ResolveAsync(ctx.UserId, ct);
        return identity.IsPlatformAdmin
            ? null
            : Errors.Forbidden("The license operator plane is restricted to configured operators.");
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static LicenseDetails ToDetails(License row, DateTimeOffset now, string? deviceId)
    {
        var evaluation = LicensePolicy.Evaluate(row, now, deviceId, row.LastSeenAtUtc);
        return new LicenseDetails(
            row.LicenseId, row.OrgId, row.DeviceId, row.PlanCode, row.Seats, row.Features,
            row.IssuedAtUtc, row.ExpiresAtUtc,
            LicensePolicy.DisplayStatus(row, now, deviceId, row.LastSeenAtUtc),
            evaluation.Mode, evaluation.Code,
            LicensePolicy.RemainingSeconds(row, now), row.Source, row.Notes, row.IssuedBy,
            row.RevokedAtUtc, row.RevokeReason, row.LastSeenAtUtc);
    }
}
