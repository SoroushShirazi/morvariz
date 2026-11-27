// Batch92: governance services part 1 — scope, sources, risks, changes.
// Evidence only; applicability stays human-determined.

using DentalLab.Application.Audit;
using DentalLab.Application.Governance.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Governance;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Governance;

public sealed record ScopeDetails(
    Guid OrgId, string OperatingJurisdictions, string? DestinationJurisdictions,
    string? ManufacturingLocation, string LegalManufacturerStatus, string? LegalManufacturerNote,
    Guid? ReviewedByMembershipId, DateTimeOffset? ReviewedAtUtc);

public sealed class ScopeService(
    IGovernanceScopeStore scopes,
    IMembershipStore memberships,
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

    public async Task<Result<ScopeDetails>> GetAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("organization.manage") && !ctx.Has("users.read"))
            return Result<ScopeDetails>.Fail(Errors.Forbidden());
        var row = await scopes.GetAsync(ctx.OrgId, ct);
        if (row is null)
            return Result<ScopeDetails>.Ok(new ScopeDetails(ctx.OrgId, "", null, null,
                ApplicabilityStatus.Unassessed, null, null, null));
        return Result<ScopeDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<ScopeDetails>> DeclareAsync(
        MembershipContext ctx, string operatingJurisdictions, string? destinationJurisdictions,
        string? manufacturingLocation, string legalManufacturerStatus, string? legalManufacturerNote,
        CancellationToken ct = default)
    {
        if (!ctx.Has("organization.manage")) return Result<ScopeDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ScopeDetails>.Fail(writable.Error);
        operatingJurisdictions = (operatingJurisdictions ?? string.Empty).Trim();
        if (operatingJurisdictions.Length is < 2 or > 500)
            return Result<ScopeDetails>.Fail(Errors.Validation("Operating jurisdictions are required (2-500 characters)."));
        destinationJurisdictions = BlankToNull(destinationJurisdictions);
        if (destinationJurisdictions is not null && destinationJurisdictions.Length > 500)
            return Result<ScopeDetails>.Fail(Errors.Validation("Destination jurisdictions are limited to 500 characters."));
        manufacturingLocation = BlankToNull(manufacturingLocation);
        if (manufacturingLocation is not null && manufacturingLocation.Length > 200)
            return Result<ScopeDetails>.Fail(Errors.Validation("Manufacturing location is limited to 200 characters."));
        legalManufacturerStatus = (legalManufacturerStatus ?? string.Empty).Trim();
        if (!ApplicabilityStatus.IsSupported(legalManufacturerStatus))
            return Result<ScopeDetails>.Fail(Errors.Validation("Unknown legal-manufacturer status."));
        legalManufacturerNote = BlankToNull(legalManufacturerNote);
        if (legalManufacturerNote is not null && legalManufacturerNote.Length > 1000)
            return Result<ScopeDetails>.Fail(Errors.Validation("Note is limited to 1000 characters."));
        var row = await scopes.GetAsync(ctx.OrgId, ct);
        if (row is null)
        {
            row = new GovernanceScope
            {
                ScopeId = Guid.NewGuid(),
                OrgId = ctx.OrgId,
                OperatingJurisdictions = operatingJurisdictions,
                DestinationJurisdictions = destinationJurisdictions,
                ManufacturingLocation = manufacturingLocation,
                LegalManufacturerStatus = legalManufacturerStatus,
                LegalManufacturerNote = legalManufacturerNote,
                ReviewedByMembershipId = ctx.MembershipId,
                ReviewedAtUtc = clock.UtcNow,
                CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = clock.UtcNow,
                UpdatedAtUtc = clock.UtcNow
            };
            await scopes.AddAsync(row, ct);
        }
        else
        {
            row.OperatingJurisdictions = operatingJurisdictions;
            row.DestinationJurisdictions = destinationJurisdictions;
            row.ManufacturingLocation = manufacturingLocation;
            row.LegalManufacturerStatus = legalManufacturerStatus;
            row.LegalManufacturerNote = legalManufacturerNote;
            row.ReviewedByMembershipId = ctx.MembershipId;
            row.ReviewedAtUtc = clock.UtcNow;
            row.UpdatedAtUtc = clock.UtcNow;
            await scopes.UpdateAsync(row, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ScopeDetails>.Fail(Errors.Conflict("Scope changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.scope.declared",
            "organization", ctx.OrgId.ToString(), "success", ct: ct);
        return Result<ScopeDetails>.Ok(ToDetails(row));
    }

    private static ScopeDetails ToDetails(GovernanceScope r) => new(
        r.OrgId, r.OperatingJurisdictions, r.DestinationJurisdictions, r.ManufacturingLocation,
        r.LegalManufacturerStatus, r.LegalManufacturerNote, r.ReviewedByMembershipId, r.ReviewedAtUtc);
}

public sealed record RegulatorySourceDetails(
    Guid SourceId, string Title, string Url, string Publisher, DateOnly? RevisionDate,
    DateOnly RetrievedDate, string Jurisdiction, string Subject, string Applicability,
    string VerificationStatus);

public sealed class RegulatorySourceService(
    IRegulatorySourceStore sources,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    public async Task<Result<IReadOnlyList<RegulatorySourceDetails>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<RegulatorySourceDetails>>.Fail(Errors.Forbidden());
        var rows = await sources.ListAsync(ctx.OrgId, 100, ct);
        return Result<IReadOnlyList<RegulatorySourceDetails>>.Ok(rows.Select(r => new RegulatorySourceDetails(
            r.SourceId, r.Title, r.Url, r.Publisher, r.RevisionDate, r.RetrievedDate, r.Jurisdiction,
            r.Subject, r.Applicability, r.VerificationStatus)).ToList());
    }

    public async Task<Result<RegulatorySourceDetails>> RecordAsync(
        MembershipContext ctx, string title, string url, string publisher, DateOnly? revisionDate,
        string jurisdiction, string subject, string scope, string applicability, string? section,
        string? interpretation, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<RegulatorySourceDetails>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<RegulatorySourceDetails>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result<RegulatorySourceDetails>.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        title = (title ?? string.Empty).Trim();
        url = (url ?? string.Empty).Trim();
        publisher = (publisher ?? string.Empty).Trim();
        jurisdiction = (jurisdiction ?? string.Empty).Trim();
        subject = (subject ?? string.Empty).Trim();
        scope = (scope ?? string.Empty).Trim();
        if (title.Length is < 3 or > 300) return Result<RegulatorySourceDetails>.Fail(Errors.Validation("Title is required (3-300 characters)."));
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
            return Result<RegulatorySourceDetails>.Fail(Errors.Validation("URL must be an absolute http(s) address."));
        if (url.Length > 1000) return Result<RegulatorySourceDetails>.Fail(Errors.Validation("URL is limited to 1000 characters."));
        if (publisher.Length is < 2 or > 200) return Result<RegulatorySourceDetails>.Fail(Errors.Validation("Publisher is required (2-200 characters)."));
        if (jurisdiction.Length is < 2 or > 100) return Result<RegulatorySourceDetails>.Fail(Errors.Validation("Jurisdiction is required (2-100 characters)."));
        if (subject.Length is < 2 or > 200) return Result<RegulatorySourceDetails>.Fail(Errors.Validation("Subject is required (2-200 characters)."));
        if (scope.Length is < 3 or > 1000) return Result<RegulatorySourceDetails>.Fail(Errors.Validation("Scope is required (3-1000 characters)."));
        applicability = (applicability ?? string.Empty).Trim();
        if (!ApplicabilityStatus.IsSupported(applicability))
            return Result<RegulatorySourceDetails>.Fail(Errors.Validation("Unknown applicability status."));
        section = string.IsNullOrWhiteSpace(section) ? null : section.Trim();
        if (section is not null && section.Length > 500)
            return Result<RegulatorySourceDetails>.Fail(Errors.Validation("Section is limited to 500 characters."));
        interpretation = string.IsNullOrWhiteSpace(interpretation) ? null : interpretation.Trim();
        if (interpretation is not null && interpretation.Length > 2000)
            return Result<RegulatorySourceDetails>.Fail(Errors.Validation("Interpretation is limited to 2000 characters."));
        var row = new RegulatorySource
        {
            SourceId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Title = title,
            Url = url,
            Publisher = publisher,
            RevisionDate = revisionDate,
            RetrievedDate = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime),
            Jurisdiction = jurisdiction,
            Subject = subject,
            Scope = scope,
            Applicability = applicability,
            Section = section,
            Interpretation = interpretation,
            VerificationStatus = "RequiresReview",
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await sources.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<RegulatorySourceDetails>.Fail(Errors.Conflict("Source changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.source.recorded",
            "source", row.SourceId.ToString(), "success", ct: ct);
        return Result<RegulatorySourceDetails>.Ok(new RegulatorySourceDetails(
            row.SourceId, row.Title, row.Url, row.Publisher, row.RevisionDate, row.RetrievedDate,
            row.Jurisdiction, row.Subject, row.Applicability, row.VerificationStatus));
    }
}

public sealed record RiskDetails(
    Guid RiskId, string Identifier, string Title, string Category, string Status,
    string? Owner, DateTimeOffset UpdatedAtUtc);

public sealed class RiskService(
    IRiskStore risks,
    IMembershipStore memberships,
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

    public async Task<Result<IReadOnlyList<RiskDetails>>> ListAsync(
        MembershipContext ctx, string? status, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<RiskDetails>>.Fail(Errors.Forbidden());
        if (status is not null && !RiskStatus.IsSupported(status))
            return Result<IReadOnlyList<RiskDetails>>.Fail(Errors.Validation("Unknown risk status."));
        var rows = await risks.ListAsync(ctx.OrgId, status, 100, ct);
        return Result<IReadOnlyList<RiskDetails>>.Ok(rows.Select(r => new RiskDetails(
            r.RiskId, r.Identifier, r.Title, r.Category, r.Status, null, r.UpdatedAtUtc)).ToList());
    }

    public async Task<Result<RiskDetails>> CreateAsync(
        MembershipContext ctx, string identifier, string title, string description, string category,
        CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<RiskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<RiskDetails>.Fail(writable.Error);
        identifier = (identifier ?? string.Empty).Trim();
        title = (title ?? string.Empty).Trim();
        description = (description ?? string.Empty).Trim();
        category = (category ?? string.Empty).Trim();
        if (identifier.Length is < 2 or > 64) return Result<RiskDetails>.Fail(Errors.Validation("Identifier is required (2-64 characters)."));
        if (title.Length is < 3 or > 200) return Result<RiskDetails>.Fail(Errors.Validation("Title is required (3-200 characters)."));
        if (description.Length is < 10 or > 2000) return Result<RiskDetails>.Fail(Errors.Validation("Description is required (10-2000 characters)."));
        if (category.Length is < 2 or > 100) return Result<RiskDetails>.Fail(Errors.Validation("Category is required (2-100 characters)."));
        var row = new RiskEntry
        {
            RiskId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Identifier = identifier,
            Title = title,
            Description = description,
            Category = category,
            Status = RiskStatus.Open,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await risks.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<RiskDetails>.Fail(Errors.Conflict("Risk changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.risk.created",
            "risk", row.RiskId.ToString(), "success", detail: identifier, ct: ct);
        return Result<RiskDetails>.Ok(new RiskDetails(row.RiskId, row.Identifier, row.Title, row.Category, row.Status, null, row.UpdatedAtUtc));
    }

    public async Task<Result<RiskDetails>> SetStatusAsync(
        MembershipContext ctx, Guid riskId, string status, string? mitigation, string? residual,
        CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<RiskDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<RiskDetails>.Fail(writable.Error);
        var row = await risks.GetAsync(riskId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<RiskDetails>.Fail(Errors.NotFound("risk", riskId.ToString()));
        status = (status ?? string.Empty).Trim();
        if (!RiskStatus.IsSupported(status))
            return Result<RiskDetails>.Fail(Errors.Validation("Unknown risk status."));
        mitigation = BlankToNull(mitigation);
        residual = BlankToNull(residual);
        if (mitigation is not null && mitigation.Length > 2000)
            return Result<RiskDetails>.Fail(Errors.Validation("Mitigation is limited to 2000 characters."));
        if (residual is not null && residual.Length > 2000)
            return Result<RiskDetails>.Fail(Errors.Validation("Residual is limited to 2000 characters."));
        row.Status = status;
        row.Mitigation = mitigation;
        row.Residual = residual;
        row.DecidedByMembershipId = ctx.MembershipId;
        row.DecidedAtUtc = clock.UtcNow;
        row.UpdatedAtUtc = clock.UtcNow;
        await risks.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<RiskDetails>.Fail(Errors.Conflict("Risk changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.risk.status",
            "risk", riskId.ToString(), "success", detail: status, ct: ct);
        return Result<RiskDetails>.Ok(new RiskDetails(row.RiskId, row.Identifier, row.Title, row.Category, row.Status, null, row.UpdatedAtUtc));
    }
}

public sealed record ChangeDetails(
    Guid ChangeId, string Identifier, string Category, string Status, string? Decision,
    DateTimeOffset UpdatedAtUtc);

public sealed class ChangeService(
    IChangeStore changes,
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

    public async Task<Result<IReadOnlyList<ChangeDetails>>> ListAsync(
        MembershipContext ctx, string? status, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<ChangeDetails>>.Fail(Errors.Forbidden());
        if (status is not null && !ChangeStatus.IsSupported(status))
            return Result<IReadOnlyList<ChangeDetails>>.Fail(Errors.Validation("Unknown change status."));
        var rows = await changes.ListAsync(ctx.OrgId, status, 100, ct);
        return Result<IReadOnlyList<ChangeDetails>>.Ok(rows.Select(c => new ChangeDetails(
            c.ChangeId, c.Identifier, c.Category, c.Status, c.Decision, c.UpdatedAtUtc)).ToList());
    }

    public async Task<Result<ChangeDetails>> CreateAsync(
        MembershipContext ctx, string identifier, string category, string description, string reason,
        CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<ChangeDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ChangeDetails>.Fail(writable.Error);
        identifier = (identifier ?? string.Empty).Trim();
        category = (category ?? string.Empty).Trim();
        description = (description ?? string.Empty).Trim();
        reason = (reason ?? string.Empty).Trim();
        if (identifier.Length is < 2 or > 64) return Result<ChangeDetails>.Fail(Errors.Validation("Identifier is required (2-64 characters)."));
        if (category.Length is < 2 or > 100) return Result<ChangeDetails>.Fail(Errors.Validation("Category is required (2-100 characters)."));
        if (description.Length is < 10 or > 2000) return Result<ChangeDetails>.Fail(Errors.Validation("Description is required (10-2000 characters)."));
        if (reason.Length is < 3 or > 1000) return Result<ChangeDetails>.Fail(Errors.Validation("Reason is required (3-1000 characters)."));
        var row = new ChangeRecord
        {
            ChangeId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Identifier = identifier,
            Category = category,
            Description = description,
            RequestedByMembershipId = ctx.MembershipId,
            Reason = reason,
            Status = ChangeStatus.Draft,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await changes.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ChangeDetails>.Fail(Errors.Conflict("Change changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.change.created",
            "change", row.ChangeId.ToString(), "success", detail: identifier, ct: ct);
        return Result<ChangeDetails>.Ok(new ChangeDetails(row.ChangeId, row.Identifier, row.Category, row.Status, row.Decision, row.UpdatedAtUtc));
    }

    public async Task<Result<ChangeDetails>> TransitionAsync(
        MembershipContext ctx, Guid changeId, string status, string? decision, string? verification,
        CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<ChangeDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ChangeDetails>.Fail(writable.Error);
        var row = await changes.GetAsync(changeId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ChangeDetails>.Fail(Errors.NotFound("change", changeId.ToString()));
        status = (status ?? string.Empty).Trim();
        if (!ChangeStatus.IsSupported(status))
            return Result<ChangeDetails>.Fail(Errors.Validation("Unknown change status."));
        decision = BlankToNull(decision);
        verification = BlankToNull(verification);
        if (verification is not null && verification.Length > 2000)
            return Result<ChangeDetails>.Fail(Errors.Validation("Verification is limited to 2000 characters."));
        // Implementation records never imply verification: Verified requires explicit evidence text.
        if (status == ChangeStatus.Verified && verification is null)
            return Result<ChangeDetails>.Fail(Errors.Validation("Verification evidence is required to mark Verified."));
        row.Status = status;
        row.Decision = decision;
        row.Verification = verification;
        if (status == ChangeStatus.Implemented) row.ImplementedAtUtc = clock.UtcNow;
        if (status is ChangeStatus.Approved or ChangeStatus.Rejected or ChangeStatus.Withdrawn)
        {
            row.ReviewerMembershipId = ctx.MembershipId;
            row.DecidedAtUtc = clock.UtcNow;
        }
        row.UpdatedAtUtc = clock.UtcNow;
        await changes.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ChangeDetails>.Fail(Errors.Conflict("Change changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.change.status",
            "change", changeId.ToString(), "success", detail: status, ct: ct);
        return Result<ChangeDetails>.Ok(new ChangeDetails(row.ChangeId, row.Identifier, row.Category, row.Status, row.Decision, row.UpdatedAtUtc));
    }
}
