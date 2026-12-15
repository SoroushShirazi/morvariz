// Batch92: governance services part 2 — security controls/incidents, privacy
// inventory/policies/requests, internal reviews, evidence dashboard.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Governance.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Knowledge.Ports;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Governance;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Governance;

public sealed record ControlDetails(Guid ControlId, string Area, string Objective, string Status);
public sealed record IncidentDetails(Guid IncidentId, string Reference, string Category, string Status);

public sealed class SecurityService(
    ISecurityControlStore controls,
    ISecurityIncidentStore incidents,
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

    public async Task<Result<IReadOnlyList<ControlDetails>>> ListControlsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<ControlDetails>>.Fail(Errors.Forbidden());
        var rows = await controls.ListAsync(ctx.OrgId, 100, ct);
        return Result<IReadOnlyList<ControlDetails>>.Ok(rows.Select(c =>
            new ControlDetails(c.ControlId, c.Area, c.Objective, c.Status)).ToList());
    }

    public async Task<Result<ControlDetails>> RecordControlAsync(
        MembershipContext ctx, string area, string objective, string implementation, string? evidence,
        CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<ControlDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ControlDetails>.Fail(writable.Error);
        area = (area ?? string.Empty).Trim();
        objective = (objective ?? string.Empty).Trim();
        implementation = (implementation ?? string.Empty).Trim();
        evidence = BlankToNull(evidence);
        if (area.Length is < 2 or > 100) return Result<ControlDetails>.Fail(Errors.Validation("Area is required (2-100 characters)."));
        if (objective.Length is < 10 or > 500) return Result<ControlDetails>.Fail(Errors.Validation("Objective is required (10-500 characters)."));
        if (implementation.Length is < 10 or > 2000) return Result<ControlDetails>.Fail(Errors.Validation("Implementation is required (10-2000 characters)."));
        if (evidence is not null && evidence.Length > 1000)
            return Result<ControlDetails>.Fail(Errors.Validation("Evidence is limited to 1000 characters."));
        var row = new SecurityControl
        {
            ControlId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Area = area,
            Objective = objective,
            Implementation = implementation,
            Evidence = evidence,
            Status = "Active",
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await controls.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ControlDetails>.Fail(Errors.Conflict("Control changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.control.recorded",
            "control", row.ControlId.ToString(), "success", ct: ct);
        return Result<ControlDetails>.Ok(new ControlDetails(row.ControlId, row.Area, row.Objective, row.Status));
    }

    public async Task<Result<IReadOnlyList<IncidentDetails>>> ListIncidentsAsync(
        MembershipContext ctx, string? status, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<IncidentDetails>>.Fail(Errors.Forbidden());
        if (status is not null && !IncidentStatus.IsSupported(status))
            return Result<IReadOnlyList<IncidentDetails>>.Fail(Errors.Validation("Unknown incident status."));
        var rows = await incidents.ListAsync(ctx.OrgId, status, 100, ct);
        return Result<IReadOnlyList<IncidentDetails>>.Ok(rows.Select(i =>
            new IncidentDetails(i.IncidentId, i.Reference, i.Category, i.Status)).ToList());
    }

    public async Task<Result<IncidentDetails>> ReportIncidentAsync(
        MembershipContext ctx, string reference, string category, string? scope, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<IncidentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<IncidentDetails>.Fail(writable.Error);
        reference = (reference ?? string.Empty).Trim();
        category = (category ?? string.Empty).Trim();
        scope = BlankToNull(scope);
        if (reference.Length is < 2 or > 64) return Result<IncidentDetails>.Fail(Errors.Validation("Reference is required (2-64 characters)."));
        if (category.Length is < 2 or > 100) return Result<IncidentDetails>.Fail(Errors.Validation("Category is required (2-100 characters)."));
        if (scope is not null && scope.Length > 1000)
            return Result<IncidentDetails>.Fail(Errors.Validation("Scope is limited to 1000 characters."));
        var row = new SecurityIncident
        {
            IncidentId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Reference = reference,
            DiscoveredAtUtc = clock.UtcNow,
            ReportedByMembershipId = ctx.MembershipId,
            Category = category,
            Scope = scope,
            Status = IncidentStatus.Observation,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await incidents.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<IncidentDetails>.Fail(Errors.Conflict("Incident changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.incident.reported",
            "incident", row.IncidentId.ToString(), "success", detail: reference, ct: ct);
        return Result<IncidentDetails>.Ok(new IncidentDetails(row.IncidentId, row.Reference, row.Category, row.Status));
    }

    public async Task<Result<IncidentDetails>> SetIncidentStatusAsync(
        MembershipContext ctx, Guid incidentId, string status, string? resolution, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<IncidentDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<IncidentDetails>.Fail(writable.Error);
        var row = await incidents.GetAsync(incidentId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<IncidentDetails>.Fail(Errors.NotFound("incident", incidentId.ToString()));
        status = (status ?? string.Empty).Trim();
        if (!IncidentStatus.IsSupported(status))
            return Result<IncidentDetails>.Fail(Errors.Validation("Unknown incident status."));
        resolution = BlankToNull(resolution);
        if (resolution is not null && resolution.Length > 2000)
            return Result<IncidentDetails>.Fail(Errors.Validation("Resolution is limited to 2000 characters."));
        if (status is IncidentStatus.Confirmed or IncidentStatus.Resolved && resolution is null)
            return Result<IncidentDetails>.Fail(Errors.Validation("Confirmed/Resolved requires a resolution record."));
        row.Status = status;
        row.Resolution = resolution;
        row.UpdatedAtUtc = clock.UtcNow;
        await incidents.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<IncidentDetails>.Fail(Errors.Conflict("Incident changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.incident.status",
            "incident", incidentId.ToString(), "success", detail: status, ct: ct);
        return Result<IncidentDetails>.Ok(new IncidentDetails(row.IncidentId, row.Reference, row.Category, row.Status));
    }
}

public sealed record PrivacyItemDetails(Guid ItemId, string Category, string Purpose, bool Sensitive);
public sealed record RetentionPolicyDetails(Guid PolicyId, string RecordKind, bool LegalHold, bool IsActive);
public sealed record DataRequestDetails(Guid RequestId, string Category, string Status, bool IdentityVerified);

public sealed class PrivacyService(
    IPrivacyDataStore items,
    IRetentionPolicyStore policies,
    IDataRequestStore requests,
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

    public async Task<Result<IReadOnlyList<PrivacyItemDetails>>> ListInventoryAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<PrivacyItemDetails>>.Fail(Errors.Forbidden());
        var rows = await items.ListAsync(ctx.OrgId, 100, ct);
        return Result<IReadOnlyList<PrivacyItemDetails>>.Ok(rows.Select(r =>
            new PrivacyItemDetails(r.ItemId, r.Category, r.Purpose, r.Sensitive)).ToList());
    }

    public async Task<Result<PrivacyItemDetails>> RecordItemAsync(
        MembershipContext ctx, string category, string source, string purpose, string scope,
        string recipients, string location, bool sensitive, CancellationToken ct = default)
    {
        if (!ctx.Has("users.manage")) return Result<PrivacyItemDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PrivacyItemDetails>.Fail(writable.Error);
        category = (category ?? string.Empty).Trim();
        source = (source ?? string.Empty).Trim();
        purpose = (purpose ?? string.Empty).Trim();
        scope = (scope ?? string.Empty).Trim();
        recipients = (recipients ?? string.Empty).Trim();
        location = (location ?? string.Empty).Trim();
        if (category.Length is < 2 or > 100) return Result<PrivacyItemDetails>.Fail(Errors.Validation("Category is required (2-100 characters)."));
        if (source.Length is < 2 or > 200) return Result<PrivacyItemDetails>.Fail(Errors.Validation("Source is required (2-200 characters)."));
        if (purpose.Length is < 3 or > 500) return Result<PrivacyItemDetails>.Fail(Errors.Validation("Purpose is required (3-500 characters)."));
        if (scope.Length is < 2 or > 200) return Result<PrivacyItemDetails>.Fail(Errors.Validation("Scope is required (2-200 characters)."));
        if (recipients.Length is < 2 or > 500) return Result<PrivacyItemDetails>.Fail(Errors.Validation("Recipients are required (2-500 characters)."));
        if (location.Length is < 2 or > 300) return Result<PrivacyItemDetails>.Fail(Errors.Validation("Location is required (2-300 characters)."));
        var row = new PrivacyDataItem
        {
            ItemId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Category = category,
            Source = source,
            Purpose = purpose,
            Scope = scope,
            Recipients = recipients,
            Location = location,
            Sensitive = sensitive,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await items.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PrivacyItemDetails>.Fail(Errors.Conflict("Item changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.privacy.recorded",
            "privacy", row.ItemId.ToString(), "success", ct: ct);
        return Result<PrivacyItemDetails>.Ok(new PrivacyItemDetails(row.ItemId, row.Category, row.Purpose, row.Sensitive));
    }

    public async Task<Result<IReadOnlyList<RetentionPolicyDetails>>> ListPoliciesAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<RetentionPolicyDetails>>.Fail(Errors.Forbidden());
        var rows = await policies.ListAsync(ctx.OrgId, 100, ct);
        return Result<IReadOnlyList<RetentionPolicyDetails>>.Ok(rows.Select(p =>
            new RetentionPolicyDetails(p.PolicyId, p.RecordKind, p.LegalHold, p.IsActive)).ToList());
    }

    public async Task<Result<RetentionPolicyDetails>> SetPolicyAsync(
        MembershipContext ctx, string recordKind, string? businessRetention, bool legalHold,
        CancellationToken ct = default)
    {
        if (!ctx.Has("retention.manage")) return Result<RetentionPolicyDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<RetentionPolicyDetails>.Fail(writable.Error);
        recordKind = (recordKind ?? string.Empty).Trim();
        if (recordKind.Length is < 2 or > 200)
            return Result<RetentionPolicyDetails>.Fail(Errors.Validation("Record kind is required (2-200 characters)."));
        businessRetention = string.IsNullOrWhiteSpace(businessRetention) ? null : businessRetention.Trim();
        if (businessRetention is not null && businessRetention.Length > 500)
            return Result<RetentionPolicyDetails>.Fail(Errors.Validation("Business retention is limited to 500 characters."));
        var existing = (await policies.ListAsync(ctx.OrgId, 100, ct)).FirstOrDefault(p => p.RecordKind == recordKind);
        if (existing is null)
        {
            var row = new RetentionPolicy
            {
                PolicyId = Guid.NewGuid(),
                OrgId = ctx.OrgId,
                RecordKind = recordKind,
                BusinessRetention = businessRetention,
                LegalHold = legalHold,
                IsActive = true,
                CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = clock.UtcNow,
                UpdatedAtUtc = clock.UtcNow
            };
            await policies.AddAsync(row, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return Result<RetentionPolicyDetails>.Fail(Errors.Conflict("Policy changed concurrently; refresh and retry.")); }
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.retention.set",
                "retention", row.PolicyId.ToString(), "success", ct: ct);
            return Result<RetentionPolicyDetails>.Ok(new RetentionPolicyDetails(row.PolicyId, row.RecordKind, row.LegalHold, row.IsActive));
        }
        existing.BusinessRetention = businessRetention;
        existing.LegalHold = legalHold;
        existing.UpdatedAtUtc = clock.UtcNow;
        await policies.UpdateAsync(existing, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<RetentionPolicyDetails>.Fail(Errors.Conflict("Policy changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.retention.set",
            "retention", existing.PolicyId.ToString(), "success", ct: ct);
        return Result<RetentionPolicyDetails>.Ok(new RetentionPolicyDetails(existing.PolicyId, existing.RecordKind, existing.LegalHold, existing.IsActive));
    }

    public async Task<Result<IReadOnlyList<DataRequestDetails>>> ListRequestsAsync(
        MembershipContext ctx, string? status, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<DataRequestDetails>>.Fail(Errors.Forbidden());
        if (status is not null && !DataRequestStatus.IsSupported(status))
            return Result<IReadOnlyList<DataRequestDetails>>.Fail(Errors.Validation("Unknown request status."));
        var rows = await requests.ListAsync(ctx.OrgId, status, 50, ct);
        return Result<IReadOnlyList<DataRequestDetails>>.Ok(rows.Select(r =>
            new DataRequestDetails(r.RequestId, r.Category, r.Status, r.IdentityVerified)).ToList());
    }

    public async Task<Result<DataRequestDetails>> IntakeRequestAsync(
        MembershipContext ctx, string category, string scope, CancellationToken ct = default)
    {
        if (!ctx.Has("retention.manage")) return Result<DataRequestDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DataRequestDetails>.Fail(writable.Error);
        category = (category ?? string.Empty).Trim();
        scope = (scope ?? string.Empty).Trim();
        if (category.Length is < 2 or > 100) return Result<DataRequestDetails>.Fail(Errors.Validation("Category is required (2-100 characters)."));
        if (scope.Length is < 3 or > 1000) return Result<DataRequestDetails>.Fail(Errors.Validation("Scope is required (3-1000 characters)."));
        var row = new DataRequest
        {
            RequestId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Category = category,
            Scope = scope,
            Status = DataRequestStatus.Received,
            IdentityVerified = false,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await requests.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<DataRequestDetails>.Fail(Errors.Conflict("Request changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.datarequest.received",
            "datarequest", row.RequestId.ToString(), "success", ct: ct);
        return Result<DataRequestDetails>.Ok(new DataRequestDetails(row.RequestId, row.Category, row.Status, row.IdentityVerified));
    }
}

public sealed record ReviewDetails(Guid ReviewId, string Scope, string Status);

public sealed class ReviewService(
    IInternalReviewStore reviews,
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

    public async Task<Result<IReadOnlyList<ReviewDetails>>> ListAsync(
        MembershipContext ctx, string? status, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<ReviewDetails>>.Fail(Errors.Forbidden());
        var rows = await reviews.ListAsync(ctx.OrgId, status, 50, ct);
        return Result<IReadOnlyList<ReviewDetails>>.Ok(rows.Select(r =>
            new ReviewDetails(r.ReviewId, r.Scope, r.Status)).ToList());
    }

    public async Task<Result<ReviewDetails>> OpenAsync(
        MembershipContext ctx, string scope, string objective, Guid reviewerMembershipId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("retention.manage")) return Result<ReviewDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ReviewDetails>.Fail(writable.Error);
        scope = (scope ?? string.Empty).Trim();
        objective = (objective ?? string.Empty).Trim();
        if (scope.Length is < 2 or > 200) return Result<ReviewDetails>.Fail(Errors.Validation("Scope is required (2-200 characters)."));
        if (objective.Length is < 10 or > 1000) return Result<ReviewDetails>.Fail(Errors.Validation("Objective is required (10-1000 characters)."));
        var row = new InternalReview
        {
            ReviewId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Scope = scope,
            Objective = objective,
            ReviewerMembershipId = reviewerMembershipId,
            Status = "Open",
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await reviews.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ReviewDetails>.Fail(Errors.Conflict("Review changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "governance.review.opened",
            "review", row.ReviewId.ToString(), "success", ct: ct);
        return Result<ReviewDetails>.Ok(new ReviewDetails(row.ReviewId, row.Scope, row.Status));
    }
}

public sealed record EvidenceSection(string Key, string Label, int OpenCount, int TotalCount, string State);

public sealed class EvidenceService(
    ITechDocStore docs,
    INonconformanceStore ncrs,
    ISupplierStore suppliers,
    IEquipmentStore equipment,
    IRiskStore risks,
    IChangeStore changes,
    ITrainingCourseStore courses,
    ISecurityIncidentStore incidents,
    IDataRequestStore dataRequests,
    IInternalReviewStore reviews)
{
    public async Task<Result<IReadOnlyList<EvidenceSection>>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("users.read")) return Result<IReadOnlyList<EvidenceSection>>.Fail(Errors.Forbidden());
        var out_ = new List<EvidenceSection>();
        if (ctx.Has("knowledge.read"))
        {
            var inReview = (await docs.SearchAsync(ctx.OrgId, null, null, DentalLab.Domain.Knowledge.TechDocStatus.InReview, null, 200, ct)).Count;
            var released = (await docs.SearchAsync(ctx.OrgId, null, null, DentalLab.Domain.Knowledge.TechDocStatus.Released, null, 200, ct)).Count;
            out_.Add(new EvidenceSection("documents", "Controlled documents (Released)",
                inReview, released + inReview, inReview > 0 ? "RequiresReview" : released > 0 ? "EvidenceAvailable" : "EvidenceMissing"));
        }
        if (ctx.Has("quality.read"))
        {
            var openNcr = await ncrs.ListOpenAsync(ctx.OrgId, 1, ct);
            out_.Add(new EvidenceSection("nonconformances", "Open nonconformances",
                openNcr.Count, openNcr.Count, openNcr.Count > 0 ? "RequiresReview" : "EvidenceAvailable"));
        }
        out_.Add(new EvidenceSection("risks", "Open risk records",
            (await risks.ListAsync(ctx.OrgId, "Open", 1, ct)).Count,
            (await risks.ListAsync(ctx.OrgId, null, 1, ct)).Count, "RequiresReview"));
        out_.Add(new EvidenceSection("changes", "Changes under review",
            (await changes.ListAsync(ctx.OrgId, "UnderReview", 1, ct)).Count,
            (await changes.ListAsync(ctx.OrgId, null, 1, ct)).Count, "RequiresReview"));
        out_.Add(new EvidenceSection("incidents", "Open security incidents",
            (await incidents.ListAsync(ctx.OrgId, "Suspected", 1, ct)).Count
            + (await incidents.ListAsync(ctx.OrgId, "Confirmed", 1, ct)).Count,
            (await incidents.ListAsync(ctx.OrgId, null, 1, ct)).Count, "RequiresReview"));
        if (ctx.Has("procurement.request"))
            out_.Add(new EvidenceSection("suppliers", "Approved suppliers",
                (await suppliers.SearchAsync(ctx.OrgId, null, true, 1, 50, ct)).Items.Count(s => s.IsActive),
                (await suppliers.SearchAsync(ctx.OrgId, null, true, 1, 1, ct)).Total, "EvidenceAvailable"));
        if (ctx.Has("equipment.read"))
            out_.Add(new EvidenceSection("equipment", "Registered equipment",
                (await equipment.SearchAsync(ctx.OrgId, null, DentalLab.Domain.Equipment.EquipmentStatus.Active, null, ct)).Count,
                (await equipment.SearchAsync(ctx.OrgId, null, null, null, ct)).Count, "EvidenceAvailable"));
        out_.Add(new EvidenceSection("training", "Published courses",
            (await courses.SearchAsync(ctx.OrgId, null, "Published", 1, ct)).Count,
            (await courses.SearchAsync(ctx.OrgId, null, null, 50, ct)).Count, "EvidenceAvailable"));
        out_.Add(new EvidenceSection("reviews", "Open internal reviews",
            (await reviews.ListAsync(ctx.OrgId, "Open", 1, ct)).Count,
            (await reviews.ListAsync(ctx.OrgId, null, 1, ct)).Count, "RequiresReview"));
        out_.Add(new EvidenceSection("datarequests", "Open data requests",
            (await dataRequests.ListAsync(ctx.OrgId, "Received", 1, ct)).Count
            + (await dataRequests.ListAsync(ctx.OrgId, "UnderReview", 1, ct)).Count,
            (await dataRequests.ListAsync(ctx.OrgId, null, 1, ct)).Count, "RequiresReview"));
        return Result<IReadOnlyList<EvidenceSection>>.Ok(out_);
    }
}
