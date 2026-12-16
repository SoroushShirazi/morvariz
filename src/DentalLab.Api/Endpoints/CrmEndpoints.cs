// M05: CRM + catalog endpoints. Every route is authenticated; mutations additionally
// require catalog permissions (perm:* policies) AND service-level actor checks (defense in depth).
// Path orgIds that disagree with the caller's membership org are rejected before touching services.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DomainErrors = DentalLab.Domain.Common.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Domain.Common;

namespace DentalLab.Api.Endpoints;

public static class CrmEndpoints
{
    public static IEndpointRouteBuilder MapCrm(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("CrmCatalog").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/clinics", async (
                Guid orgId, CrmService service, HttpContext http, CancellationToken ct,
                string? q = null, string? includeInactive = null, int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!Query.BoolQuery.TryParse(includeInactive, false, out var includeInactiveValue))
                    return Fail(DomainErrors.Validation("includeInactive must be true, false, 1, or 0."), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var query = new Crm.ClinicQuery(q, includeInactiveValue, page, pageSize);
                var items = await service.SearchClinicsAsync(ctx, query.Q, query.IncludeInactive,
                    query.Page, query.PageSize, ct);
                if (items.IsFailure) return Fail(items.Error, http);
                var total = await service.CountClinicsAsync(ctx, query.Q, query.IncludeInactive, ct);
                return total.IsSuccess
                    ? Results.Ok(Paged.Of(items.Value, total.Value, page, pageSize))
                    : Fail(total.Error, http);
            })
            .WithName("SearchClinics").RequireAuthorization("perm:crm.read")
            .AddEndpointFilter<ValidationFilter<Crm.ClinicQuery>>();

        orgs.MapPost("/{orgId:guid}/clinics", async (
                Guid orgId, Crm.CreateClinicRequest dto, CrmService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateClinicAsync(ctx, dto.Name, dto.ContactName, dto.Email,
                    dto.Phone, dto.Address, dto.Preferences, dto.ContactConsent, dto.PreferredChannel, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/clinics/{outcome.Value}", new { clinicId = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateClinic").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<Crm.CreateClinicRequest>>();

        // G39: clinic onboarding overview for the lab manager (incomplete clinics
        // + missing step keys; follow-up stays human — no suitable push channel exists).
        orgs.MapGet("/{orgId:guid}/onboarding", async (
                Guid orgId, ClinicOnboardingService service, HttpContext http, CancellationToken ct,
                int page = 1, int pageSize = 25) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.OverviewAsync(ctx, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("OnboardingOverview").RequireAuthorization("perm:crm.read");

        orgs.MapGet("/{orgId:guid}/catalog/items", async (
                Guid orgId, CatalogService service, HttpContext http, CancellationToken ct,
                string? q = null, string? category = null, string? includeInactive = null, int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!Query.BoolQuery.TryParse(includeInactive, false, out var includeInactiveValue))
                    return Fail(DomainErrors.Validation("includeInactive must be true, false, 1, or 0."), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var query = new Crm.CatalogQuery(q, category, includeInactiveValue, page, pageSize);
                var outcome = await service.SearchItemsAsync(ctx, query.Q, query.Category,
                    query.IncludeInactive, query.Page, query.PageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchCatalogItems").RequireAuthorization("perm:catalog.read")
            .AddEndpointFilter<ValidationFilter<Crm.CatalogQuery>>();

        orgs.MapPost("/{orgId:guid}/catalog/items", async (
                Guid orgId, Crm.CreateCatalogItemRequest dto, CatalogService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateItemAsync(ctx, dto.Code, dto.Name, dto.Category,
                    dto.Unit, dto.BasePrice, dto.Currency, dto.Description, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/catalog/items/{outcome.Value}", new { itemId = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateCatalogItem").RequireAuthorization("perm:catalog.manage")
            .AddEndpointFilter<ValidationFilter<Crm.CreateCatalogItemRequest>>();

        orgs.MapGet("/{orgId:guid}/price-lists", async (
                Guid orgId, PricingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListListsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPriceLists").RequireAuthorization("perm:pricing.read");

        orgs.MapPost("/{orgId:guid}/price-lists", async (
                Guid orgId, Crm.CreatePriceListRequest dto, PricingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateListAsync(ctx, dto.Name, dto.Currency,
                    dto.ValidFrom, dto.ValidTo, allowOverlap: dto.AllowOverlap, ct: ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/price-lists/{outcome.Value}", new { listId = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreatePriceList").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<Crm.CreatePriceListRequest>>();

        var clinics = app.MapGroup("/api/v1/clinics").WithTags("CrmCatalog").RequireAuthorization();

        clinics.MapGet("/{id:guid}", async (
                Guid id, CrmService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetClinicAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetClinic").RequireAuthorization("perm:crm.read");

        // G38: clinic relationship intelligence (sections gated per permission inside).
        clinics.MapGet("/{id:guid}/intelligence", async (
                Guid id, ClinicRelationshipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.IntelligenceAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ClinicIntelligence").RequireAuthorization("perm:crm.read");

        clinics.MapPut("/{id:guid}", async (
                Guid id, Crm.UpdateClinicRequest dto, CrmService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateClinicAsync(ctx, id, dto.Name, dto.ContactName,
                    dto.Email, dto.Phone, dto.Address, dto.Preferences, dto.ContactConsent,
                    dto.PreferredChannel, ct, dto.ExpectedRowVersion);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("UpdateClinic").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<Crm.UpdateClinicRequest>>();

        clinics.MapPatch("/{id:guid}/deactivate", async (
                Guid id, Crm.DeactivateRequest dto, CrmService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DeactivateClinicAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("DeactivateClinic").RequireAuthorization("perm:crm.deactivate")
            .AddEndpointFilter<ValidationFilter<Crm.DeactivateRequest>>();

        clinics.MapPatch("/{id:guid}/reactivate", async (
                Guid id, CrmService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReactivateClinicAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ReactivateClinic").RequireAuthorization("perm:crm.write");

        // G39: per-clinic onboarding progress (steps derived from persisted
        // records; core needs crm.read + cases.read, files step needs assets.read).
        clinics.MapGet("/{id:guid}/onboarding", async (
                Guid id, ClinicOnboardingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ProgressAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ClinicOnboarding").RequireAuthorization("perm:crm.read");

        clinics.MapGet("/{id:guid}/dentists", async (
                Guid id, CrmService service, HttpContext http, CancellationToken ct, string? includeInactive = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                if (!Query.BoolQuery.TryParse(includeInactive, false, out var includeInactiveValue))
                    return Fail(DomainErrors.Validation("includeInactive must be true, false, 1, or 0."), http);
                var outcome = await service.ListDentistsAsync(ctx, id, includeInactiveValue, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListDentists").RequireAuthorization("perm:crm.read");

        clinics.MapPost("/{id:guid}/dentists", async (
                Guid id, Crm.CreateDentistRequest dto, CrmService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateDentistAsync(ctx, id, dto.FullName, dto.Email,
                    dto.Phone, dto.Specialty, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/dentists/{outcome.Value}", new { dentistId = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateDentist").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<Crm.CreateDentistRequest>>();

        clinics.MapGet("/{id:guid}/price-overrides", async (
                Guid id, PricingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListClinicOverridesAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListClinicOverrides").RequireAuthorization("perm:pricing.read");

        clinics.MapPost("/{id:guid}/price-overrides", async (
                Guid id, Crm.SetClinicOverrideRequest dto, PricingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetClinicOverrideAsync(ctx, id, dto.ItemId, dto.UnitPrice, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SetClinicOverride").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<Crm.SetClinicOverrideRequest>>();

        var dentists = app.MapGroup("/api/v1/dentists").WithTags("CrmCatalog").RequireAuthorization();

        dentists.MapGet("/{id:guid}", async (
                Guid id, CrmService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetDentistAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetDentist").RequireAuthorization("perm:crm.read");

        dentists.MapPut("/{id:guid}", async (
                Guid id, Crm.UpdateDentistRequest dto, CrmService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateDentistAsync(ctx, id, dto.FullName, dto.Email,
                    dto.Phone, dto.Specialty, dto.IsActive, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("UpdateDentist").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<Crm.UpdateDentistRequest>>();

        var catalog = app.MapGroup("/api/v1/catalog").WithTags("CrmCatalog").RequireAuthorization();

        catalog.MapGet("/items/{id:guid}", async (
                Guid id, CatalogService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetItemAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetCatalogItem").RequireAuthorization("perm:catalog.read");

        catalog.MapPut("/items/{id:guid}", async (
                Guid id, Crm.UpdateCatalogItemRequest dto, CatalogService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateItemAsync(ctx, id, dto.Name, dto.Category, dto.Unit,
                    dto.BasePrice, dto.Currency, dto.Description, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("UpdateCatalogItem").RequireAuthorization("perm:catalog.manage")
            .AddEndpointFilter<ValidationFilter<Crm.UpdateCatalogItemRequest>>();

        catalog.MapPatch("/items/{id:guid}/retire", async (
                Guid id, Crm.DeactivateRequest dto, CatalogService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RetireItemAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RetireCatalogItem").RequireAuthorization("perm:catalog.retire")
            .AddEndpointFilter<ValidationFilter<Crm.DeactivateRequest>>();

        catalog.MapPatch("/items/{id:guid}/reactivate", async (
                Guid id, CatalogService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReactivateItemAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ReactivateCatalogItem").RequireAuthorization("perm:catalog.manage");

        catalog.MapGet("/items/{id:guid}/price", async (
                Guid id, Guid? clinicId, DateOnly? on, PricingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetEffectivePriceAsync(ctx, id, clinicId, on, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetEffectivePrice").RequireAuthorization("perm:pricing.read");

        var lists = app.MapGroup("/api/v1/price-lists").WithTags("CrmCatalog").RequireAuthorization();

        lists.MapGet("/{id:guid}/prices", async (
                Guid id, PricingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListPricesAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPriceListItems").RequireAuthorization("perm:pricing.read");

        lists.MapPost("/{id:guid}/prices", async (
                Guid id, Crm.SetListPriceRequest dto, PricingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetListPriceAsync(ctx, id, dto.ItemId, dto.UnitPrice, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SetPriceListItem").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<Crm.SetListPriceRequest>>();

        lists.MapPatch("/{id:guid}/deactivate", async (
                Guid id, Crm.DeactivateRequest dto, PricingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DeactivateListAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("DeactivatePriceList").RequireAuthorization("perm:pricing.manage")
            .AddEndpointFilter<ValidationFilter<Crm.DeactivateRequest>>();

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
