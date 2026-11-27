// M05: clinic + dentist CRM (REQ-CRM-01/02/04). Reads need crm.read, writes crm.write,
// deactivation crm.deactivate with mandatory reason. Every mutation is audited; deactivation
// never deletes (history intact). REQ-CRM-04's open-order block arrives with M06 cases.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Common;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Crm;

public sealed class CrmService(
    IClinicStore clinics,
    IDentistStore dentists,
    ICustomerAccountStore customerAccounts,
    IOrganizationStore orgs,
    ICaseStore cases,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<Guid>> CreateClinicAsync(
        MembershipContext ctx, string name, string? contactName, string? email, string? phone,
        string? address, string? preferences, bool contactConsent, string? preferredChannel,
        CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        name = (name ?? string.Empty).Trim();
        if (name.Length < 2 || name.Length > 200)
            return Result<Guid>.Fail(Errors.Validation("Clinic name is required (2-200 characters)."));
        var emailError = CheckEmail(email);
        if (emailError is not null) return Result<Guid>.Fail(emailError);
        if (await clinics.NameExistsAsync(ctx.OrgId, name, null, ct))
            return Result<Guid>.Fail(Errors.Conflict("A clinic with this name already exists."));

        var clinic = new Clinic
        {
            ClinicId = Guid.NewGuid(),
            OrgId = ctx.OrgId, Name = name, ContactName = BlankToNull(contactName),
            Email = BlankToNull(email)?.ToLowerInvariant(), Phone = BlankToNull(phone),
            Address = BlankToNull(address), Preferences = BlankToNull(preferences),
            ContactConsent = contactConsent, PreferredChannel = BlankToNull(preferredChannel),
            CreatedAtUtc = clock.UtcNow
        };
        await clinics.AddAsync(clinic, ct);
        // Phase 36: every new clinic gets a customer-account profile in the same
        // unit of work. Status starts at Onboarding; verification/activation are
        // explicit later actions (no lifecycle is inferred from clinic creation).
        var account = new CustomerAccount
        {
            AccountId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            ClinicId = clinic.ClinicId,
            AccountType = CustomerAccountType.Clinic,
            Status = CustomerAccountStatus.Onboarding,
            VerificationState = CustomerAccountVerification.Unverified,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await customerAccounts.AddAsync(account, ct);
        await customerAccounts.AddEventAsync(new CustomerAccountEvent
        {
            EventId = Guid.NewGuid(), OrgId = ctx.OrgId, AccountId = account.AccountId,
            EventType = "Created", ToValue = CustomerAccountStatus.Onboarding.ToString(),
            Note = "Account profile created with the clinic.",
            ActorMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "clinic.created",
            "clinic", clinic.ClinicId.ToString(), "success", detail: clinic.Name, ct: ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "customer-account.created", "customer-account", account.AccountId.ToString(),
            "success", detail: clinic.Name, ct: ct);
        return Result<Guid>.Ok(clinic.ClinicId);
    }

    public async Task<Result> UpdateClinicAsync(
        MembershipContext ctx, Guid clinicId, string name, string? contactName, string? email,
        string? phone, string? address, string? preferences, bool contactConsent,
        string? preferredChannel, CancellationToken ct = default,
        string? expectedRowVersion = null)
    {
        if (!ctx.Has("crm.write")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("clinic", clinicId.ToString()));

        // Optional optimistic concurrency: a caller that read a version must still hold it,
        // otherwise a concurrent edit would be silently overwritten (last write wins).
        // EF's own rowversion check still guards the save below (race after this read).
        if (!RowVersionCodec.Matches(expectedRowVersion, clinic.RowVersion))
            return Result.Fail(Errors.Conflict("This clinic changed in another session; reload before saving."));
        // Pin the UPDATE's concurrency-token predicate to the caller's token. A missing
        // token keeps the documented backward-compatible last-write-wins behaviour, using
        // the version just read (which EF already tracks as the original value).
        var updateVersion = RowVersionCodec.TryDecode(expectedRowVersion, out var suppliedVersion)
            ? suppliedVersion
            : clinic.RowVersion;

        name = (name ?? string.Empty).Trim();
        if (name.Length < 2 || name.Length > 200)
            return Result.Fail(Errors.Validation("Clinic name is required (2-200 characters)."));
        var emailError = CheckEmail(email);
        if (emailError is not null) return Result.Fail(emailError);
        if (await clinics.NameExistsAsync(ctx.OrgId, name, clinicId, ct))
            return Result.Fail(Errors.Conflict("A clinic with this name already exists."));

        clinic.Name = name; clinic.ContactName = BlankToNull(contactName);
        clinic.Email = BlankToNull(email)?.ToLowerInvariant(); clinic.Phone = BlankToNull(phone);
        clinic.Address = BlankToNull(address); clinic.Preferences = BlankToNull(preferences);
        clinic.ContactConsent = contactConsent; clinic.PreferredChannel = BlankToNull(preferredChannel);
        await clinics.UpdateAsync(clinic, updateVersion, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Clinic changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "clinic.updated",
            "clinic", clinicId.ToString(), "success", detail: clinic.Name, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> DeactivateClinicAsync(
        MembershipContext ctx, Guid clinicId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.deactivate")) return Result.Fail(Errors.Forbidden());
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3)
            return Result.Fail(Errors.Validation("A reason is required."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        if (!clinic.IsActive) return Result.Ok();

        // REQ-CRM-04: an open case queue keeps its clinic reachable — close or move cases first.
        var openCases = await cases.CountOpenByClinicAsync(ctx.OrgId, clinicId, ct);
        if (openCases > 0)
            return Result.Fail(Errors.Conflict(
                $"Clinic has {openCases} open case(s); close or reassign them first."));

        clinic.IsActive = false;
        await clinics.UpdateAsync(clinic, clinic.RowVersion, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "clinic.deactivated",
            "clinic", clinicId.ToString(), "success", reason: reason.Trim(), ct: ct);
        return Result.Ok();
    }

    public async Task<Result> ReactivateClinicAsync(
        MembershipContext ctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        if (clinic.IsActive) return Result.Ok();

        clinic.IsActive = true;
        await clinics.UpdateAsync(clinic, clinic.RowVersion, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "clinic.reactivated",
            "clinic", clinicId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result<ClinicDetails>> GetClinicAsync(
        MembershipContext ctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<ClinicDetails>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<ClinicDetails>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var count = (await dentists.ListByClinicAsync(ctx.OrgId, clinicId, includeInactive: true, ct)).Count;
        return Result<ClinicDetails>.Ok(ToDetails(clinic, count));
    }

    public async Task<Result<IReadOnlyList<ClinicDetails>>> SearchClinicsAsync(
        MembershipContext ctx, string? query, bool includeInactive, int page, int pageSize,
        CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<IReadOnlyList<ClinicDetails>>.Fail(Errors.Forbidden());
        var result = await clinics.SearchAsync(ctx.OrgId, query, includeInactive,
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct);
        var counts = await dentists.CountByClinicAsync(ctx.OrgId, ct);
        var details = result.Items
            .Select(c => ToDetails(c, counts.TryGetValue(c.ClinicId, out var n) ? n : 0))
            .ToList();
        return Result<IReadOnlyList<ClinicDetails>>.Ok(details);
    }

    public async Task<Result<int>> CountClinicsAsync(
        MembershipContext ctx, string? query, bool includeInactive, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<int>.Fail(Errors.Forbidden());
        var result = await clinics.SearchAsync(ctx.OrgId, query, includeInactive, 1, 1, ct);
        return Result<int>.Ok(result.Total);
    }

    public async Task<Result<Guid>> CreateDentistAsync(
        MembershipContext ctx, Guid clinicId, string fullName, string? email, string? phone,
        string? specialty, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<Guid>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        if (!clinic.IsActive)
            return Result<Guid>.Fail(Errors.Validation("Dentists cannot be added to a deactivated clinic."));
        fullName = (fullName ?? string.Empty).Trim();
        if (fullName.Length < 2 || fullName.Length > 200)
            return Result<Guid>.Fail(Errors.Validation("Dentist name is required (2-200 characters)."));
        var emailError = CheckEmail(email);
        if (emailError is not null) return Result<Guid>.Fail(emailError);

        var dentist = new Dentist
        {
            OrgId = ctx.OrgId, ClinicId = clinicId, FullName = fullName,
            Email = BlankToNull(email)?.ToLowerInvariant(), Phone = BlankToNull(phone),
            Specialty = BlankToNull(specialty), CreatedAtUtc = clock.UtcNow
        };
        await dentists.AddAsync(dentist, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "dentist.created",
            "dentist", dentist.DentistId.ToString(), "success", detail: dentist.FullName, ct: ct);
        return Result<Guid>.Ok(dentist.DentistId);
    }

    public async Task<Result> UpdateDentistAsync(
        MembershipContext ctx, Guid dentistId, string fullName, string? email, string? phone,
        string? specialty, bool isActive, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var dentist = await dentists.GetAsync(dentistId, ct);
        if (dentist is null || dentist.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("dentist", dentistId.ToString()));
        fullName = (fullName ?? string.Empty).Trim();
        if (fullName.Length < 2 || fullName.Length > 200)
            return Result.Fail(Errors.Validation("Dentist name is required (2-200 characters)."));
        var emailError = CheckEmail(email);
        if (emailError is not null) return Result.Fail(emailError);

        dentist.FullName = fullName; dentist.Email = BlankToNull(email)?.ToLowerInvariant();
        dentist.Phone = BlankToNull(phone); dentist.Specialty = BlankToNull(specialty);
        dentist.IsActive = isActive;
        await dentists.UpdateAsync(dentist, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Dentist changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "dentist.updated",
            "dentist", dentistId.ToString(), "success", detail: dentist.FullName, ct: ct);
        return Result.Ok();
    }

    public async Task<Result<DentistDetails>> GetDentistAsync(
        MembershipContext ctx, Guid dentistId, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<DentistDetails>.Fail(Errors.Forbidden());
        var dentist = await dentists.GetAsync(dentistId, ct);
        if (dentist is null || dentist.OrgId != ctx.OrgId)
            return Result<DentistDetails>.Fail(Errors.NotFound("dentist", dentistId.ToString()));
        return Result<DentistDetails>.Ok(new DentistDetails(dentist.DentistId, dentist.ClinicId,
            dentist.FullName, dentist.Email, dentist.Phone, dentist.Specialty, dentist.IsActive));
    }

    public async Task<Result<IReadOnlyList<DentistDetails>>> ListDentistsAsync(        MembershipContext ctx, Guid clinicId, bool includeInactive, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<IReadOnlyList<DentistDetails>>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<DentistDetails>>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var rows = await dentists.ListByClinicAsync(ctx.OrgId, clinicId, includeInactive, ct);
        return Result<IReadOnlyList<DentistDetails>>.Ok(rows
            .Select(d => new DentistDetails(d.DentistId, d.ClinicId, d.FullName, d.Email, d.Phone,
                d.Specialty, d.IsActive)).ToList());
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

    private static ClinicDetails ToDetails(Clinic c, int dentistCount) => new(
        c.ClinicId, c.Name, c.ContactName, c.Email, c.Phone, c.Address, c.Preferences,
        c.ContactConsent, c.PreferredChannel, c.IsActive, c.CreatedAtUtc, dentistCount,
        RowVersionCodec.ToToken(c.RowVersion));

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Error? CheckEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        email = email.Trim();
        return email.Contains('@') && email.Length is >= 5 and <= 320
            ? null
            : Errors.Validation("A valid email is required.");
    }
}
