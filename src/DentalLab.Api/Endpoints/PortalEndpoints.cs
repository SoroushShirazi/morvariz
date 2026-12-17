// G06-S2: dentist-portal read surface. No org id in the path — the caller's
// server-side scope (PortalClinicId) is the only clinic filter, forced in the
// service. Staff without a scope get 403 (use the lab routes); other-clinic
// and unknown ids are blind 404s.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Catalog;
using DentalLab.Application.Identity;
using DentalLab.Application.Portal;
using DomainErrors = DentalLab.Domain.Common.Errors;
using FluentValidation;

namespace DentalLab.Api.Endpoints;

public sealed record PortalNoteRequest(string? Body, Guid? ReplyToNoteId, Guid? AssetId = null);

/// <summary>Phase 45: dentist order draft. No clinic id — the server derives it
/// from the portal scope. No prices — intake fields only.</summary>
public sealed record PortalOrderLineRequest(Guid CatalogItemId, string Tooth, string Shade, string? Material, int Quantity, string? ShadeSystem = null, string? ImplantSystem = null, string? ImplantComponentRef = null, string? Notes = null);

public sealed record PortalOrderRequest(
    string? PatientRef, string? Priority, DateOnly? DueDate, string? Notes,
    Guid? DentistId, List<PortalOrderLineRequest>? Lines);

public sealed class PortalNoteValidator : AbstractValidator<PortalNoteRequest>
{
    public PortalNoteValidator()
    {
        RuleFor(x => x.Body).NotEmpty().MaximumLength(2000);
    }
}

public sealed class PortalOrderValidator : AbstractValidator<PortalOrderRequest>
{
    public PortalOrderValidator()
    {
        RuleFor(x => x.PatientRef).NotEmpty().MinimumLength(1).MaximumLength(100);
        RuleFor(x => x.Priority).Must(p => p is "Normal" or "Rush")
            .WithMessage("Priority must be Normal or Rush.");
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Lines).Cascade(CascadeMode.Stop).NotNull().Must(l => l.Count is >= 1 and <= 64)
            .WithMessage("At least one case line is required (max 64).");
        RuleFor(x => x.Lines).Must(l => l is null || l.All(line => line is not null))
            .WithMessage("Case lines cannot contain null entries.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.CatalogItemId).NotEmpty();
            line.RuleFor(l => l.Tooth).NotEmpty().MaximumLength(8);
            line.RuleFor(l => l.Shade).NotEmpty().MaximumLength(50);
            line.RuleFor(l => l.ShadeSystem).MaximumLength(32);
            line.RuleFor(l => l.Material).MaximumLength(100);
            line.RuleFor(l => l.ImplantSystem).MaximumLength(100);
            line.RuleFor(l => l.ImplantComponentRef).MaximumLength(100);
            line.RuleFor(l => l.Quantity).InclusiveBetween(1, 32);
        });
    }
}

// Feature 37: clinic-requested revision on a portal order.
public sealed record PortalRevisionRequest(string Reason, string? Notes, DateOnly? DueDate, string? Priority);

public sealed class PortalRevisionValidator : AbstractValidator<PortalRevisionRequest>
{
    public PortalRevisionValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Priority).Must(p => p is null or "Normal" or "Rush")
            .WithMessage("Priority must be Normal or Rush.");
    }
}

public static class PortalEndpoints
{
    public static IEndpointRouteBuilder MapPortal(this IEndpointRouteBuilder app)
    {
        var portal = app.MapGroup("/api/v1/portal").WithTags("Portal").RequireAuthorization();

        // Account gate consumed by the portal shell and order page (closed /
        // read-only customer accounts). Clinic scope comes from the caller's
        // server-side PortalClinicId; never from a client parameter.
        portal.MapGet("/account", async (
                PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetMyAccountAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalGetAccount").RequireAuthorization("perm:portal.read");

        portal.MapGet("/cases", async (
                PortalService service, HttpContext http, CancellationToken ct,
                string? status = null, int page = 1, int pageSize = 50, string? q = null, string? sort = null, string? bucket = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.SearchMyCasesAsync(ctx, status, page, pageSize, q, sort, ct, bucket);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalListCases").RequireAuthorization("perm:portal.read");

        portal.MapGet("/cases/{caseId:guid}", async (
                Guid caseId, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetMyCaseAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalGetCase").RequireAuthorization("perm:portal.read");

        portal.MapGet("/cases/{caseId:guid}/shipments", async (
                Guid caseId, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListMyShipmentsAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalListShipments").RequireAuthorization("perm:portal.read");

        portal.MapGet("/cases/{caseId:guid}/notes", async (
                Guid caseId, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListMyNotesAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalListNotes").RequireAuthorization("perm:portal.read");

        portal.MapPost("/cases/{caseId:guid}/notes", async (
                Guid caseId, PortalNoteRequest dto, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PostMyNoteAsync(ctx, caseId, dto.Body ?? string.Empty, dto.ReplyToNoteId, dto.AssetId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/portal/cases/{caseId}/notes", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalPostNote").RequireAuthorization("perm:portal.read")
            .AddEndpointFilter<ValidationFilter<PortalNoteRequest>>();

        // Phase 45: dentist order creation. Clinic comes from the portal scope;
        // the dentist id must belong to that clinic (or is derived). Files
        // attach to the draft via the existing case-bound upload endpoint.
        portal.MapPost("/orders", async (
                PortalOrderRequest dto, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var idempotencyKey = http.Request.Headers.TryGetValue("Idempotency-Key", out var keyValues)
                    ? keyValues.ToString() : null;
                var outcome = await service.CreateMyOrderAsync(ctx, dto.PatientRef ?? string.Empty,
                    dto.Priority ?? "Normal", dto.DueDate, dto.Notes, dto.DentistId,
                    (dto.Lines ?? []).Select(l => new PortalOrderLineInput(
                        l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity,
                        l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef, l.Notes)).ToList(), idempotencyKey, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                var body = new { caseId = outcome.Value.CaseId, duplicateWarnings = outcome.Value.DuplicateWarnings };
                return outcome.Value.Replay
                    ? Results.Ok(body)
                    : Results.Created($"/api/v1/portal/cases/{outcome.Value.CaseId}", body);
            })
            .WithName("PortalCreateOrder").RequireAuthorization("perm:portal.orders.create")
            .AddEndpointFilter<ValidationFilter<PortalOrderRequest>>();

        portal.MapPut("/orders/{caseId:guid}", async (
                Guid caseId, PortalOrderRequest dto, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateMyDraftAsync(ctx, caseId, dto.PatientRef ?? string.Empty,
                    dto.Priority ?? "Normal", dto.DueDate, dto.Notes, dto.DentistId,
                    (dto.Lines ?? []).Select(l => new PortalOrderLineInput(
                        l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity,
                        l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef, l.Notes)).ToList(), ct);
                return outcome.IsSuccess
                    ? Results.Ok(new { caseId })
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalUpdateOrder").RequireAuthorization("perm:portal.orders.create")
            .AddEndpointFilter<ValidationFilter<PortalOrderRequest>>();

        portal.MapPost("/orders/{caseId:guid}/submit", async (
                Guid caseId, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SubmitMyOrderAsync(ctx, caseId, ct);
                return outcome.IsSuccess
                    ? Results.Ok(new { caseId })
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalSubmitOrder").RequireAuthorization("perm:portal.orders.create");

        // Feature 37: clinic-requested revision of a submitted portal order.
        portal.MapPost("/orders/{caseId:guid}/revision", async (
                Guid caseId, PortalRevisionRequest dto, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReviseMyOrderAsync(ctx, caseId, dto.Reason, dto.Notes, dto.DueDate, dto.Priority, ct);
                return outcome.IsSuccess ? Results.Ok(new { caseId }) : Fail(outcome.Error, http);
            })
            .WithName("PortalReviseOrder").RequireAuthorization("perm:portal.orders.create")
            .AddEndpointFilter<ValidationFilter<PortalRevisionRequest>>();

        // Feature 38: immutable prescription history for the portal.
        portal.MapGet("/cases/{caseId:guid}/prescription-history", async (
                Guid caseId, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetMyPrescriptionHistoryAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalPrescriptionHistory").RequireAuthorization("perm:portal.read");

        portal.MapGet("/catalog/items", async (
                CatalogService catalog, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await catalog.ListPortalItemsAsync(ctx, ct);
                return outcome.IsSuccess
                    ? Results.Ok(new { items = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalListCatalog").RequireAuthorization("perm:portal.read");

        // G06-S4: clinic file upload (new files only, always case-attached).
        // Multipart like the lab route; no supersede from the portal.
        portal.MapPost("/cases/{caseId:guid}/files", async (
                Guid caseId, IFormFile file, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                if (file is null || file.Length == 0)
                    return Fail(DomainErrors.Validation("An uploaded file is required."), http);
                await using var stream = file.OpenReadStream();
                var outcome = await service.PostMyFileAsync(ctx, caseId, file.FileName,
                    file.ContentType ?? "application/octet-stream", file.Length, stream, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/portal/cases/{caseId}/files/{outcome.Value.AssetId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalUploadFile").RequireAuthorization("perm:portal.orders.create")
            .DisableAntiforgery()
            .RequireRateLimiting(RateLimitPolicies.Uploads);

        portal.MapGet("/cases/{caseId:guid}/files", async (
                Guid caseId, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListMyFilesAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalListFiles").RequireAuthorization("perm:portal.read");

        portal.MapGet("/cases/{caseId:guid}/files/{assetId:guid}/content", async (
                Guid caseId, Guid assetId, PortalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DownloadMyFileAsync(ctx, caseId, assetId, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                var file = outcome.Value;
                return Results.Stream(file.Content, file.ContentType, file.FileName, enableRangeProcessing: false);
            })
            .WithName("PortalDownloadFile").RequireAuthorization("perm:portal.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(DentalLab.Domain.Common.Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
