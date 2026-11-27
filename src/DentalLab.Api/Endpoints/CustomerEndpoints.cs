// Batch89: customer relationship endpoints. Org-scoped; writes need crm.write.
// Contact categories never grant permissions; notes are internal-only.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Crm;
using DentalLab.Application.Portal;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record CreateContactRequest(string FullName, string Category, string? Email, string? Phone, string? Notes);
public sealed record SetContactActiveRequest(bool IsActive);
public sealed record CreateClinicNoteRequest(Guid? CaseId, string Category, string Body);
public sealed record UpdateCustomerAccountRequest(string? CustomerCode, string? AccountType);
public sealed record AssignCustomerAccountOwnerRequest(Guid OwnerMembershipId, string Reason);
public sealed record SetCustomerAccountVerificationRequest(string State, string Note);
public sealed record TransitionCustomerAccountRequest(string ToStatus, string? Reason);

public static class CustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomer(this IEndpointRouteBuilder app)
    {
        var clinics = app.MapGroup("/api/v1/clinics").WithTags("Customer").RequireAuthorization();
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Customer").RequireAuthorization();
        var portal = app.MapGroup("/api/v1/portal").WithTags("Customer").RequireAuthorization();
        var accounts = app.MapGroup("/api/v1/customer-accounts").WithTags("Customer").RequireAuthorization();

        clinics.MapGet("/{id:guid}/contacts", async (
                Guid id, ClinicContactService service, HttpContext http,
                bool includeInactive = false, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, id, includeInactive, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListClinicContacts").RequireAuthorization("perm:crm.read");

        clinics.MapPost("/{id:guid}/contacts", async (
                Guid id, CreateContactRequest dto, ClinicContactService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, id, dto.FullName, dto.Category, dto.Email, dto.Phone, dto.Notes, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/clinics/{id}/contacts/{outcome.Value.ContactId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateClinicContact").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<CreateContactRequest>>();

        clinics.MapPost("/contacts/{contactId:guid}/status", async (
                Guid contactId, SetContactActiveRequest dto, ClinicContactService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetActiveAsync(ctx, contactId, dto.IsActive, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetContactActive").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<SetContactActiveRequest>>();

        clinics.MapGet("/{id:guid}/notes", async (
                Guid id, ClinicNoteService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListClinicNotes").RequireAuthorization("perm:crm.read");

        clinics.MapPost("/{id:guid}/notes", async (
                Guid id, CreateClinicNoteRequest dto, ClinicNoteService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, id, dto.CaseId, dto.Category, dto.Body, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/clinics/{id}/notes/{outcome.Value.NoteId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateClinicNote").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<CreateClinicNoteRequest>>();

        clinics.MapGet("/{id:guid}/timeline", async (
                Guid id, CustomerTimelineService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ClinicTimeline").RequireAuthorization("perm:crm.read");

        orgs.MapGet("/{orgId:guid}/customer-accounts", async (
                Guid orgId, CustomerAccountService service, HttpContext http, CancellationToken ct,
                string? q = null, string? status = null, int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, q, status, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCustomerAccounts").RequireAuthorization("perm:crm.read");

        clinics.MapGet("/{id:guid}/customer-account", async (
                Guid id, CustomerAccountService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetByClinicAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetClinicCustomerAccount").RequireAuthorization("perm:crm.read");

        accounts.MapGet("/{id:guid}", async (
                Guid id, CustomerAccountService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetCustomerAccount").RequireAuthorization("perm:crm.read");

        accounts.MapPut("/{id:guid}", async (
                Guid id, UpdateCustomerAccountRequest dto, CustomerAccountService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateAsync(ctx, id, dto.CustomerCode,
                    dto.AccountType, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateCustomerAccount").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<UpdateCustomerAccountRequest>>();

        accounts.MapPost("/{id:guid}/owner", async (
                Guid id, AssignCustomerAccountOwnerRequest dto, CustomerAccountService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AssignOwnerAsync(ctx, id, dto.OwnerMembershipId,
                    dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AssignCustomerAccountOwner").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<AssignCustomerAccountOwnerRequest>>();

        accounts.MapPost("/{id:guid}/verification", async (
                Guid id, SetCustomerAccountVerificationRequest dto, CustomerAccountService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetVerificationAsync(ctx, id, dto.State, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetCustomerAccountVerification").RequireAuthorization("perm:crm.write")
            .AddEndpointFilter<ValidationFilter<SetCustomerAccountVerificationRequest>>();

        accounts.MapPost("/{id:guid}/lifecycle", async (
                Guid id, TransitionCustomerAccountRequest dto, CustomerAccountService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                // The service selects crm.write or crm.deactivate from the transition.
                var outcome = await service.TransitionAsync(ctx, id, dto.ToStatus, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("TransitionCustomerAccount")
            .AddEndpointFilter<ValidationFilter<TransitionCustomerAccountRequest>>();

        clinics.MapGet("/{id:guid}/commercial", async (                Guid id, ClinicCommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ClinicCommercial").RequireAuthorization("perm:crm.read");

        clinics.MapGet("/{id:guid}/reorder/{caseId:guid}", async (
                Guid id, Guid caseId, ReorderService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SuggestAsync(ctx, id, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReorderSuggestion").RequireAuthorization("perm:cases.read");

        orgs.MapGet("/{orgId:guid}/customer-metrics", async (
                Guid orgId, CustomerMetricsService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CustomerMetrics").RequireAuthorization("perm:crm.read");

        portal.MapGet("/commercial/agreements", async (
                PortalCommercialService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetMyAgreementsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalAgreements").RequireAuthorization("perm:portal.read");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
