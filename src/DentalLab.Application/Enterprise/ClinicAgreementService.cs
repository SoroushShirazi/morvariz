// Batch88: clinic agreements — organization↔clinic commercial reference
// with an explicit validity window. Prices live in the existing pricing
// configuration; this record never invents terms or legal obligations.

using DentalLab.Application.Audit;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Enterprise.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Enterprise;

public sealed record ClinicAgreementDetails(
    Guid AgreementId, Guid ClinicId, string ClinicName, string Reference,
    DateOnly? ValidFrom, DateOnly? ValidTo, string? Notes, bool IsActive,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public sealed class ClinicAgreementService(
    IClinicAgreementStore agreements,
    IClinicStore clinics,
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

    public async Task<Result<IReadOnlyList<ClinicAgreementDetails>>> ListForClinicAsync(
        MembershipContext ctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<IReadOnlyList<ClinicAgreementDetails>>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<ClinicAgreementDetails>>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var rows = await agreements.ListForClinicAsync(ctx.OrgId, clinicId, ct);
        return Result<IReadOnlyList<ClinicAgreementDetails>>.Ok(rows.Select(a => ToDetails(a, clinic.Name)).ToList());
    }

    /// <summary>Feature 01: clinic-portal read path. Only the caller's own
    /// server-forced clinic is accepted; staff <c>crm.read</c> is not required
    /// and never implied.</summary>
    public async Task<Result<IReadOnlyList<ClinicAgreementDetails>>> ListForPortalAsync(
        MembershipContext ctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId != clinicId)
            return Result<IReadOnlyList<ClinicAgreementDetails>>.Fail(
                Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<ClinicAgreementDetails>>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var rows = await agreements.ListForClinicAsync(ctx.OrgId, clinicId, ct);
        return Result<IReadOnlyList<ClinicAgreementDetails>>.Ok(rows.Select(a => ToDetails(a, clinic.Name)).ToList());
    }

    public async Task<Result<ClinicAgreementDetails>> CreateAsync(
        MembershipContext ctx, Guid clinicId, string reference,
        DateOnly? validFrom, DateOnly? validTo, string? notes, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result<ClinicAgreementDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ClinicAgreementDetails>.Fail(writable.Error);
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<ClinicAgreementDetails>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        reference = (reference ?? string.Empty).Trim();
        if (reference.Length is < 2 or > 200)
            return Result<ClinicAgreementDetails>.Fail(Errors.Validation("Reference is required (2-200 characters)."));
        notes = BlankToNull(notes);
        if (notes is not null && notes.Length > 2000)
            return Result<ClinicAgreementDetails>.Fail(Errors.Validation("Notes are limited to 2000 characters."));
        if (validFrom.HasValue && validTo.HasValue && validTo.Value < validFrom.Value)
            return Result<ClinicAgreementDetails>.Fail(Errors.Validation("Valid-to cannot precede valid-from."));
        var row = new ClinicAgreement
        {
            AgreementId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            ClinicId = clinicId,
            Reference = reference,
            ValidFrom = validFrom,
            ValidTo = validTo,
            Notes = notes,
            IsActive = true,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await agreements.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ClinicAgreementDetails>.Fail(Errors.Conflict("Agreement changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "enterprise.agreement.created",
            "clinic", clinicId.ToString(), "success", detail: reference, ct: ct);
        return Result<ClinicAgreementDetails>.Ok(ToDetails(row, clinic.Name));
    }

    public async Task<Result<ClinicAgreementDetails>> SetActiveAsync(
        MembershipContext ctx, Guid agreementId, bool active, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result<ClinicAgreementDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ClinicAgreementDetails>.Fail(writable.Error);
        var row = await agreements.GetAsync(agreementId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ClinicAgreementDetails>.Fail(Errors.NotFound("agreement", agreementId.ToString()));
        row.IsActive = active;
        row.UpdatedAtUtc = clock.UtcNow;
        await agreements.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ClinicAgreementDetails>.Fail(Errors.Conflict("Agreement changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            active ? "enterprise.agreement.reactivated" : "enterprise.agreement.deactivated",
            "clinic", row.ClinicId.ToString(), "success", ct: ct);
        var clinic = await clinics.GetAsync(row.ClinicId, ct);
        return Result<ClinicAgreementDetails>.Ok(ToDetails(row, clinic?.Name ?? "?"));
    }

    private static ClinicAgreementDetails ToDetails(ClinicAgreement a, string clinicName) => new(
        a.AgreementId, a.ClinicId, clinicName, a.Reference, a.ValidFrom, a.ValidTo,
        a.Notes, a.IsActive, a.CreatedByMembershipId, a.CreatedAtUtc, a.UpdatedAtUtc);
}
