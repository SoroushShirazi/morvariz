// Feature 01 — Clinic Portal profile, contacts and permitted clinic settings.
// Server-forced clinic scope from the membership context; permitted edits are
// limited to contact/preference fields (the legal clinic name and activation
// state remain laboratory-controlled). Contacts are classifications, never
// permissions.

using DentalLab.Application.Audit;
using DentalLab.Application.Crm;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Portal;

public sealed record PortalClinicProfile(
    Guid ClinicId, string Name, string? ContactName, string? Email, string? Phone,
    string? Address, string? Preferences, bool ContactConsent, string? PreferredChannel, bool IsActive);

public sealed record PortalClinicProfileInput(
    string? ContactName, string? Email, string? Phone, string? Address,
    string? Preferences, bool ContactConsent, string? PreferredChannel);

public sealed record PortalContactDetails(
    Guid ContactId, string FullName, string Category, string? Email, string? Phone,
    string? Notes, bool IsActive, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public sealed record PortalContactInput(
    string? FullName, string? Category, string? Email, string? Phone, string? Notes);

public sealed class PortalProfileService(
    IClinicStore clinics,
    IClinicContactStore contacts,
    IOrganizationStore orgs,
    ICustomerAccountStore customerAccounts,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private async Task<Result<Clinic>> ResolveClinicAsync(MembershipContext ctx, bool write, CancellationToken ct)
    {
        if (!ctx.Has("portal.read") || !ctx.PortalClinicId.HasValue)
            return Result<Clinic>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var clinic = await clinics.GetAsync(ctx.PortalClinicId.Value, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<Clinic>.Fail(Errors.NotFound("clinic", ctx.PortalClinicId.Value.ToString()));
        var account = await customerAccounts.GetByClinicAsync(ctx.OrgId, clinic.ClinicId, ct);
        var status = account?.Status;
        if (!CustomerAccountPolicy.AllowsPortalRead(status))
            return Result<Clinic>.Fail(Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
        if (write)
        {
            if (!CustomerAccountPolicy.AllowsPortalWrite(status))
                return Result<Clinic>.Fail(Errors.Forbidden("This customer account is read-only."));
            var org = await orgs.GetAsync(ctx.OrgId, ct);
            if (org is null)
                return Result<Clinic>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
            if (org.Status != OrgStatus.Active)
                return Result<Clinic>.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        }
        return Result<Clinic>.Ok(clinic);
    }

    private static Error? CheckProfile(PortalClinicProfileInput input)
    {
        if (input.ContactName is { Length: > 200 }) return Errors.Validation("Contact name must be 200 characters or fewer.");
        if (input.Email is { Length: > 320 }) return Errors.Validation("Email must be 320 characters or fewer.");
        if (!string.IsNullOrWhiteSpace(input.Email) && !input.Email.Contains('@'))
            return Errors.Validation("Email must contain '@'.");
        if (input.Phone is { Length: > 50 }) return Errors.Validation("Phone must be 50 characters or fewer.");
        if (input.Address is { Length: > 500 }) return Errors.Validation("Address must be 500 characters or fewer.");
        if (input.Preferences is { Length: > 2000 }) return Errors.Validation("Preferences must be 2000 characters or fewer.");
        if (input.PreferredChannel is { Length: > 50 }) return Errors.Validation("Preferred channel must be 50 characters or fewer.");
        return null;
    }

    private static PortalClinicProfile ToProfile(Clinic c) => new(
        c.ClinicId, c.Name, c.ContactName, c.Email, c.Phone, c.Address,
        c.Preferences, c.ContactConsent, c.PreferredChannel, c.IsActive);

    private static PortalContactDetails ToContact(ClinicContact c) => new(
        c.ContactId, c.FullName, c.Category, c.Email, c.Phone, c.Notes,
        c.IsActive, c.CreatedAtUtc, c.UpdatedAtUtc);

    private static Error? CheckContact(PortalContactInput input, out string fullName, out string category,
        out string? email, out string? phone, out string? notes)
    {
        fullName = (input.FullName ?? string.Empty).Trim();
        category = (input.Category ?? ContactCategory.General).Trim();
        email = BlankToNull(input.Email);
        phone = BlankToNull(input.Phone);
        notes = BlankToNull(input.Notes);
        if (fullName.Length is < 2 or > 200) return Errors.Validation("Contact name is required (2-200 characters).");
        if (!ContactCategory.IsSupported(category)) return Errors.Validation("Unknown contact category.");
        if (email is not null)
        {
            if (email.Length > 320) return Errors.Validation("Email is limited to 320 characters.");
            if (!email.Contains('@')) return Errors.Validation("Email must contain '@'.");
        }
        if (phone is not null && phone.Length > 50) return Errors.Validation("Phone is limited to 50 characters.");
        if (notes is not null && notes.Length > 1000) return Errors.Validation("Notes are limited to 1000 characters.");
        return null;
    }

    public async Task<Result<PortalClinicProfile>> GetProfileAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        var resolved = await ResolveClinicAsync(ctx, write: false, ct);
        return resolved.IsSuccess
            ? Result<PortalClinicProfile>.Ok(ToProfile(resolved.Value))
            : Result<PortalClinicProfile>.Fail(resolved.Error!);
    }

    public async Task<Result<PortalClinicProfile>> UpdateProfileAsync(
        MembershipContext ctx, PortalClinicProfileInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.profile.manage"))
            return Result<PortalClinicProfile>.Fail(Errors.Forbidden("You do not have permission to edit the clinic profile."));
        var resolved = await ResolveClinicAsync(ctx, write: true, ct);
        if (resolved.IsFailure) return Result<PortalClinicProfile>.Fail(resolved.Error!);
        var validation = CheckProfile(input);
        if (validation is not null) return Result<PortalClinicProfile>.Fail(validation);

        var clinic = resolved.Value;
        var expected = clinic.RowVersion;
        clinic.ContactName = BlankToNull(input.ContactName);
        clinic.Email = BlankToNull(input.Email)?.ToLowerInvariant();
        clinic.Phone = BlankToNull(input.Phone);
        clinic.Address = BlankToNull(input.Address);
        clinic.Preferences = BlankToNull(input.Preferences);
        clinic.ContactConsent = input.ContactConsent;
        clinic.PreferredChannel = BlankToNull(input.PreferredChannel);
        await clinics.UpdateAsync(clinic, expected, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<PortalClinicProfile>.Fail(Errors.Conflict("Clinic changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "portal.profile.updated",
            "clinic", clinic.ClinicId.ToString(), "success", ct: ct);
        return Result<PortalClinicProfile>.Ok(ToProfile(clinic));
    }

    public async Task<Result<IReadOnlyList<PortalContactDetails>>> ListContactsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var resolved = await ResolveClinicAsync(ctx, write: false, ct);
        if (resolved.IsFailure) return Result<IReadOnlyList<PortalContactDetails>>.Fail(resolved.Error!);
        var rows = await contacts.ListForClinicAsync(ctx.OrgId, resolved.Value.ClinicId, includeInactive: true, ct);
        return Result<IReadOnlyList<PortalContactDetails>>.Ok(rows.Select(ToContact).ToList());
    }

    public async Task<Result<PortalContactDetails>> CreateContactAsync(
        MembershipContext ctx, PortalContactInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.profile.manage"))
            return Result<PortalContactDetails>.Fail(Errors.Forbidden("You do not have permission to manage clinic contacts."));
        var resolved = await ResolveClinicAsync(ctx, write: true, ct);
        if (resolved.IsFailure) return Result<PortalContactDetails>.Fail(resolved.Error!);
        var clinic = resolved.Value;
        if (!clinic.IsActive)
            return Result<PortalContactDetails>.Fail(Errors.Validation("Contacts cannot be added to a deactivated clinic."));
        var err = CheckContact(input, out var fullName, out var category, out var email, out var phone, out var notes);
        if (err is not null) return Result<PortalContactDetails>.Fail(err);
        var row = new ClinicContact
        {
            ContactId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            ClinicId = clinic.ClinicId,
            FullName = fullName,
            Category = category,
            Email = email,
            Phone = phone,
            Notes = notes,
            IsActive = true,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await contacts.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<PortalContactDetails>.Fail(Errors.Conflict("Contact changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "portal.contact.created",
            "clinic", clinic.ClinicId.ToString(), "success", detail: fullName, ct: ct);
        return Result<PortalContactDetails>.Ok(ToContact(row));
    }

    public async Task<Result<PortalContactDetails>> UpdateContactAsync(
        MembershipContext ctx, Guid contactId, PortalContactInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.profile.manage"))
            return Result<PortalContactDetails>.Fail(Errors.Forbidden("You do not have permission to manage clinic contacts."));
        var resolved = await ResolveClinicAsync(ctx, write: true, ct);
        if (resolved.IsFailure) return Result<PortalContactDetails>.Fail(resolved.Error!);
        var row = await contacts.GetAsync(contactId, ct);
        if (row is null || row.OrgId != ctx.OrgId || row.ClinicId != resolved.Value.ClinicId)
            return Result<PortalContactDetails>.Fail(Errors.NotFound("contact", contactId.ToString()));
        var err = CheckContact(input, out var fullName, out var category, out var email, out var phone, out var notes);
        if (err is not null) return Result<PortalContactDetails>.Fail(err);
        row.FullName = fullName;
        row.Category = category;
        row.Email = email;
        row.Phone = phone;
        row.Notes = notes;
        row.UpdatedAtUtc = clock.UtcNow;
        await contacts.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<PortalContactDetails>.Fail(Errors.Conflict("Contact changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "portal.contact.updated",
            "clinic", row.ClinicId.ToString(), "success", detail: fullName, ct: ct);
        return Result<PortalContactDetails>.Ok(ToContact(row));
    }

    public async Task<Result<PortalContactDetails>> SetContactActiveAsync(
        MembershipContext ctx, Guid contactId, bool active, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.profile.manage"))
            return Result<PortalContactDetails>.Fail(Errors.Forbidden("You do not have permission to manage clinic contacts."));
        var resolved = await ResolveClinicAsync(ctx, write: true, ct);
        if (resolved.IsFailure) return Result<PortalContactDetails>.Fail(resolved.Error!);
        var row = await contacts.GetAsync(contactId, ct);
        if (row is null || row.OrgId != ctx.OrgId || row.ClinicId != resolved.Value.ClinicId)
            return Result<PortalContactDetails>.Fail(Errors.NotFound("contact", contactId.ToString()));
        if (row.IsActive != active)
        {
            row.IsActive = active;
            row.UpdatedAtUtc = clock.UtcNow;
            await contacts.UpdateAsync(row, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            {
                return Result<PortalContactDetails>.Fail(Errors.Conflict("Contact changed concurrently; refresh and retry."));
            }
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                active ? "portal.contact.reactivated" : "portal.contact.deactivated",
                "clinic", row.ClinicId.ToString(), "success", ct: ct);
        }
        return Result<PortalContactDetails>.Ok(ToContact(row));
    }
}
