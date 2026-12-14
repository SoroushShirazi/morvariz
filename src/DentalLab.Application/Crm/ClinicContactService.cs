// Batch89: clinic contacts + internal notes. Contacts are classifications,
// never permissions. Notes are internal-only (no portal reader exists).

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Crm;

public sealed record ClinicContactDetails(
    Guid ContactId, Guid ClinicId, string FullName, string Category,
    string? Email, string? Phone, string? Notes, bool IsActive,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record ClinicNoteDetails(
    Guid NoteId, Guid ClinicId, Guid? CaseId, string Category, string Body,
    Guid AuthorMembershipId, DateTimeOffset CreatedAtUtc);

public sealed class ClinicContactService(
    IClinicContactStore contacts,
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

    private static Error? CheckContact(string fullName, string category, string? email, string? phone, string? notes)
    {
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

    public async Task<Result<IReadOnlyList<ClinicContactDetails>>> ListAsync(
        MembershipContext ctx, Guid clinicId, bool includeInactive, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<IReadOnlyList<ClinicContactDetails>>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<ClinicContactDetails>>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var rows = await contacts.ListForClinicAsync(ctx.OrgId, clinicId, includeInactive, ct);
        return Result<IReadOnlyList<ClinicContactDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<ClinicContactDetails>> CreateAsync(
        MembershipContext ctx, Guid clinicId, string fullName, string category,
        string? email, string? phone, string? notes, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result<ClinicContactDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ClinicContactDetails>.Fail(writable.Error);
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<ClinicContactDetails>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        if (!clinic.IsActive)
            return Result<ClinicContactDetails>.Fail(Errors.Validation("Contacts cannot be added to a deactivated clinic."));
        fullName = (fullName ?? string.Empty).Trim();
        category = (category ?? string.Empty).Trim();
        email = BlankToNull(email);
        phone = BlankToNull(phone);
        notes = BlankToNull(notes);
        var err = CheckContact(fullName, category, email, phone, notes);
        if (err is not null) return Result<ClinicContactDetails>.Fail(err);
        var row = new ClinicContact
        {
            ContactId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            ClinicId = clinicId,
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
        { return Result<ClinicContactDetails>.Fail(Errors.Conflict("Contact changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "crm.contact.created",
            "clinic", clinicId.ToString(), "success", detail: fullName, ct: ct);
        return Result<ClinicContactDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<ClinicContactDetails>> SetActiveAsync(
        MembershipContext ctx, Guid contactId, bool active, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result<ClinicContactDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ClinicContactDetails>.Fail(writable.Error);
        var row = await contacts.GetAsync(contactId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ClinicContactDetails>.Fail(Errors.NotFound("contact", contactId.ToString()));
        row.IsActive = active;
        row.UpdatedAtUtc = clock.UtcNow;
        await contacts.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ClinicContactDetails>.Fail(Errors.Conflict("Contact changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            active ? "crm.contact.reactivated" : "crm.contact.deactivated",
            "clinic", row.ClinicId.ToString(), "success", ct: ct);
        return Result<ClinicContactDetails>.Ok(ToDetails(row));
    }

    private static ClinicContactDetails ToDetails(ClinicContact c) => new(
        c.ContactId, c.ClinicId, c.FullName, c.Category, c.Email, c.Phone, c.Notes,
        c.IsActive, c.CreatedByMembershipId, c.CreatedAtUtc);
}

public sealed class ClinicNoteService(
    IClinicNoteStore notes,
    IClinicStore clinics,
    ICaseStore cases,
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

    public async Task<Result<IReadOnlyList<ClinicNoteDetails>>> ListAsync(
        MembershipContext ctx, Guid clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read")) return Result<IReadOnlyList<ClinicNoteDetails>>.Fail(Errors.Forbidden());
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<ClinicNoteDetails>>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var rows = await notes.ListForClinicAsync(ctx.OrgId, clinicId, 100, ct);
        return Result<IReadOnlyList<ClinicNoteDetails>>.Ok(rows.Select(n => new ClinicNoteDetails(
            n.NoteId, n.ClinicId, n.CaseId, n.Category, n.Body, n.AuthorMembershipId, n.CreatedAtUtc)).ToList());
    }

    public async Task<Result<ClinicNoteDetails>> CreateAsync(
        MembershipContext ctx, Guid clinicId, Guid? caseId, string category, string body,
        CancellationToken ct = default)
    {
        if (!ctx.Has("crm.write")) return Result<ClinicNoteDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ClinicNoteDetails>.Fail(writable.Error);
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<ClinicNoteDetails>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        category = (category ?? string.Empty).Trim();
        if (!ClinicNoteCategory.IsSupported(category))
            return Result<ClinicNoteDetails>.Fail(Errors.Validation("Unknown note category."));
        body = (body ?? string.Empty).Trim();
        if (body.Length is < 3 or > 2000)
            return Result<ClinicNoteDetails>.Fail(Errors.Validation("Note body is required (3-2000 characters)."));
        if (caseId.HasValue)
        {
            var kase = await cases.GetAsync(caseId.Value, ct);
            if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
                return Result<ClinicNoteDetails>.Fail(Errors.NotFound("case", caseId.Value.ToString()));
        }
        var row = new ClinicNote
        {
            NoteId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            ClinicId = clinicId,
            CaseId = caseId,
            Category = category,
            Body = body,
            AuthorMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await notes.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ClinicNoteDetails>.Fail(Errors.Conflict("Note changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "crm.note.created",
            "clinic", clinicId.ToString(), "success", ct: ct);
        return Result<ClinicNoteDetails>.Ok(new ClinicNoteDetails(
            row.NoteId, row.ClinicId, row.CaseId, row.Category, row.Body, row.AuthorMembershipId, row.CreatedAtUtc));
    }
}
