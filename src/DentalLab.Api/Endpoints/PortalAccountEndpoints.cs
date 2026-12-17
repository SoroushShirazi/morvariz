// Feature 01 — Clinic Portal account surface: dashboard, clinic profile and
// contacts, clinic team management, and read-only invoices/payments. Every
// route derives the clinic from the caller's server-side portal scope.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Identity;
using DentalLab.Application.Portal;
using DomainErrors = DentalLab.Domain.Common.Errors;
using FluentValidation;

namespace DentalLab.Api.Endpoints;

public sealed record PortalProfileRequest(
    string? ContactName, string? Email, string? Phone, string? Address,
    string? Preferences, bool ContactConsent, string? PreferredChannel);

public sealed class PortalProfileValidator : AbstractValidator<PortalProfileRequest>
{
    public PortalProfileValidator()
    {
        RuleFor(x => x.ContactName).MaximumLength(200);
        RuleFor(x => x.Email).MaximumLength(320)
            .Must(e => string.IsNullOrWhiteSpace(e) || e.Contains('@')).WithMessage("Email must contain '@'.");
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.Preferences).MaximumLength(2000);
        RuleFor(x => x.PreferredChannel).MaximumLength(50);
    }
}

public sealed record PortalContactRequest(
    string? FullName, string? Category, string? Email, string? Phone, string? Notes);

public sealed class PortalContactValidator : AbstractValidator<PortalContactRequest>
{
    public PortalContactValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().Length(2, 200);
        RuleFor(x => x.Category).MaximumLength(32);
        RuleFor(x => x.Email).MaximumLength(320);
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed record PortalContactStatusRequest(bool Active);

public sealed record PortalNotificationPreferencesRequest(
    bool CaseUpdates, bool Collaboration, bool Delivery, bool Billing);

public sealed record PortalTeamInviteRequest(string? Email, List<Guid>? RoleIds);

public sealed class PortalTeamInviteValidator : AbstractValidator<PortalTeamInviteRequest>
{
    public PortalTeamInviteValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(320)
            .Must(e => e is not null && e.Contains('@')).WithMessage("A valid email is required.");
        RuleFor(x => x.RoleIds).Must(r => r is null || r.Count <= 10)
            .WithMessage("At most 10 roles can be assigned at once.");
    }
}

public sealed record PortalTeamRolesRequest(List<Guid>? RoleIds);

public sealed class PortalTeamRolesValidator : AbstractValidator<PortalTeamRolesRequest>
{
    public PortalTeamRolesValidator()
    {
        RuleFor(x => x.RoleIds).NotNull().Must(r => r is { Count: >= 1 and <= 10 })
            .WithMessage("At least one and at most 10 portal roles are required.");
    }
}

public sealed record PortalMemberReasonRequest(string? Reason);

public sealed class PortalMemberReasonValidator : AbstractValidator<PortalMemberReasonRequest>
{
    public PortalMemberReasonValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

public static class PortalAccountEndpoints
{
    public static IEndpointRouteBuilder MapPortalAccount(this IEndpointRouteBuilder app)
    {
        var portal = app.MapGroup("/api/v1/portal").WithTags("Portal").RequireAuthorization();

        portal.MapGet("/dashboard", async (
                PortalDashboardService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalDashboard").RequireAuthorization("perm:portal.read");

        // ---------- clinic profile & contacts ----------
        portal.MapGet("/profile", async (
                PortalProfileService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetProfileAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalGetProfile").RequireAuthorization("perm:portal.read");

        portal.MapPut("/profile", async (
                PortalProfileRequest dto, PortalProfileService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateProfileAsync(ctx, new PortalClinicProfileInput(
                    dto.ContactName, dto.Email, dto.Phone, dto.Address, dto.Preferences,
                    dto.ContactConsent, dto.PreferredChannel), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalUpdateProfile").RequireAuthorization("perm:portal.profile.manage")
            .AddEndpointFilter<ValidationFilter<PortalProfileRequest>>();

        portal.MapGet("/contacts", async (
                PortalProfileService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListContactsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(new { items = outcome.Value }) : Fail(outcome.Error, http);
            })
            .WithName("PortalListContacts").RequireAuthorization("perm:portal.read");

        portal.MapPost("/contacts", async (
                PortalContactRequest dto, PortalProfileService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateContactAsync(ctx, new PortalContactInput(
                    dto.FullName, dto.Category, dto.Email, dto.Phone, dto.Notes), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/portal/contacts/{outcome.Value.ContactId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalCreateContact").RequireAuthorization("perm:portal.profile.manage")
            .AddEndpointFilter<ValidationFilter<PortalContactRequest>>();

        portal.MapPut("/contacts/{contactId:guid}", async (
                Guid contactId, PortalContactRequest dto, PortalProfileService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateContactAsync(ctx, contactId, new PortalContactInput(
                    dto.FullName, dto.Category, dto.Email, dto.Phone, dto.Notes), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalUpdateContact").RequireAuthorization("perm:portal.profile.manage")
            .AddEndpointFilter<ValidationFilter<PortalContactRequest>>();

        portal.MapPost("/contacts/{contactId:guid}/status", async (
                Guid contactId, PortalContactStatusRequest dto, PortalProfileService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetContactActiveAsync(ctx, contactId, dto.Active, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalSetContactStatus").RequireAuthorization("perm:portal.profile.manage");

        // ---------- clinic team ----------
        portal.MapGet("/approvals/pending", async (
                PortalApprovalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListPendingAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalPendingApprovals").RequireAuthorization("perm:portal.read");

        portal.MapGet("/shipments", async (
                PortalDeliveryService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListShipmentsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalShipments").RequireAuthorization("perm:portal.read");

        portal.MapGet("/notification-preferences", async (
                PortalNotificationPreferenceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalGetNotificationPreferences").RequireAuthorization("perm:portal.read");

        portal.MapPut("/notification-preferences", async (
                PortalNotificationPreferencesRequest dto, PortalNotificationPreferenceService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateAsync(ctx, new PortalNotificationPreferenceInput(
                    dto.CaseUpdates, dto.Collaboration, dto.Delivery, dto.Billing), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalUpdateNotificationPreferences").RequireAuthorization("perm:portal.read");

        portal.MapGet("/team", async (
                MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetPortalTeamAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalTeam").RequireAuthorization("perm:portal.users.manage");

        portal.MapGet("/team/history", async (
                MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetPortalTeamHistoryAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalTeamHistory").RequireAuthorization("perm:portal.users.manage");

        portal.MapPost("/team/invitations", async (
                PortalTeamInviteRequest dto, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PortalInviteAsync(ctx, dto.Email ?? string.Empty, dto.RoleIds ?? [], ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/portal/team/invitations/{outcome.Value}", new { invitationId = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalTeamInvite").RequireAuthorization("perm:portal.users.manage")
            .AddEndpointFilter<ValidationFilter<PortalTeamInviteRequest>>();

        portal.MapPost("/team/invitations/{invitationId:guid}/revoke", async (
                Guid invitationId, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PortalRevokeInvitationAsync(ctx, invitationId, ct);
                return outcome.IsSuccess ? Results.Ok(new { revoked = true }) : Fail(outcome.Error, http);
            })
            .WithName("PortalTeamRevokeInvitation").RequireAuthorization("perm:portal.users.manage");

        portal.MapPut("/team/members/{membershipId:guid}/roles", async (
                Guid membershipId, PortalTeamRolesRequest dto, MembershipService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PortalSetMemberRolesAsync(ctx, membershipId, dto.RoleIds ?? [], ct);
                return outcome.IsSuccess ? Results.Ok(new { updated = true }) : Fail(outcome.Error, http);
            })
            .WithName("PortalTeamSetRoles").RequireAuthorization("perm:portal.users.manage")
            .AddEndpointFilter<ValidationFilter<PortalTeamRolesRequest>>();

        portal.MapPost("/team/members/{membershipId:guid}/suspend", async (
                Guid membershipId, PortalMemberReasonRequest dto, MembershipService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PortalSuspendMemberAsync(ctx, membershipId, dto.Reason ?? string.Empty, ct);
                return outcome.IsSuccess ? Results.Ok(new { suspended = true }) : Fail(outcome.Error, http);
            })
            .WithName("PortalTeamSuspend").RequireAuthorization("perm:portal.users.manage")
            .AddEndpointFilter<ValidationFilter<PortalMemberReasonRequest>>();

        portal.MapPost("/team/members/{membershipId:guid}/remove", async (
                Guid membershipId, PortalMemberReasonRequest dto, MembershipService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PortalRemoveMemberAsync(ctx, membershipId, dto.Reason ?? string.Empty, ct);
                return outcome.IsSuccess ? Results.Ok(new { removed = true }) : Fail(outcome.Error, http);
            })
            .WithName("PortalTeamRemove").RequireAuthorization("perm:portal.users.manage")
            .AddEndpointFilter<ValidationFilter<PortalMemberReasonRequest>>();

        portal.MapPost("/team/members/{membershipId:guid}/reactivate", async (
                Guid membershipId, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PortalReactivateMemberAsync(ctx, membershipId, ct);
                return outcome.IsSuccess ? Results.Ok(new { reactivated = true }) : Fail(outcome.Error, http);
            })
            .WithName("PortalTeamReactivate").RequireAuthorization("perm:portal.users.manage");

        // ---------- billing visibility (read-only) ----------
        portal.MapGet("/invoices", async (
                PortalBillingService service, HttpContext http, CancellationToken ct,
                Guid? caseId = null, string? status = null, int page = 1, int pageSize = 20) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                if (pageSize > 100) pageSize = 100;
                var outcome = await service.ListInvoicesAsync(ctx, caseId, status, page, pageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("PortalListInvoices").RequireAuthorization("perm:portal.invoices.read");

        portal.MapGet("/invoices/{invoiceId:guid}", async (
                Guid invoiceId, PortalBillingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetInvoiceAsync(ctx, invoiceId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalGetInvoice").RequireAuthorization("perm:portal.invoices.read");

        portal.MapGet("/invoices/{invoiceId:guid}/payments", async (
                Guid invoiceId, PortalBillingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListPaymentsAsync(ctx, invoiceId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalInvoicePayments").RequireAuthorization("perm:portal.payments.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(DentalLab.Domain.Common.Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
