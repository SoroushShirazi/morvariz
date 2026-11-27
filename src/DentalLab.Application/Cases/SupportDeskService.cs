// G37 (fazes 361-370): customer service desk (REQ-SUP, P2287).
// Lifecycle (enforced here, never in the UI):
//   Open -> InProgress (start; requires an owner; stamps first response)
//   InProgress <-> WaitingOnClinic (wait; requires a reason)
//   InProgress|WaitingOnClinic -> Resolved (resolve; requires a resolution note)
//   Resolved -> Closed (close; terminal acknowledgement)
//   Open|InProgress|WaitingOnClinic -> Cancelled (cancel; requires a reason)
//   Assign/reassign any non-terminal state (support.assign; target must be an
//   active org member; null unassigns).
// Tickets attach to cases of ANY status (complaints chase delivered/closed
// cases — unlike production tasks, which are Accepted-only). Response and
// resolution times are measured facts (FirstResponseAtUtc/ResolvedAtUtc);
// overdue is a rule flag against the manual DueDate target — never an SLA
// promise (no SLA policy exists; E-510-08). Shipment links are allowed only on
// DeliveryFollowUp tickets and must reference a shipment of the same case+org,
// so a follow-up can never decorate an unrelated delivery.
// Tenant isolation: every id is re-checked against ctx.OrgId; foreign ids are
// blind 404s. Writes need support.manage, (re)assignment needs support.assign.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Dispatch;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Cases;

public sealed record TicketDetails(
    Guid TicketId, Guid CaseId, Guid ClinicId, string Category, string Priority,
    string Title, string? Description, string Status, Guid? OwnerMembershipId,
    Guid? ShipmentId, DateOnly? DueDate, string? StatusNote, bool Overdue,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? FirstResponseAtUtc, DateTimeOffset? ResolvedAtUtc,
    DateTimeOffset? ClosedAtUtc);

public sealed record TicketInput(
    string Category, string Priority, string Title, string? Description,
    Guid? OwnerMembershipId, Guid? ShipmentId, DateOnly? DueDate);

public sealed class SupportDeskService(
    ISupportTicketStore tickets,
    ICaseStore cases,
    IShipmentStore shipments,
    ICaseHistoryStore history,
    IMembershipStore memberships,
    IAuditWriter audit,
    NotificationService notifications,
    IDentistPortalScopeStore portalScopes,
    ICustomerAccountStore accounts,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    public sealed record PortalTicketView(
        Guid TicketId, Guid CaseId, string CaseNumber, string Category, string Priority,
        string Title, string? Description, string Status, string? StatusNote, Guid? ShipmentId,
        DateOnly? DueDate, bool Overdue, bool IsMine, string OwnerSide, DateTimeOffset CreatedAtUtc,
        DateTimeOffset? FirstResponseAtUtc, DateTimeOffset? ResolvedAtUtc, DateTimeOffset? ClosedAtUtc,
        bool CanRespond);

    public sealed record PortalTicketPage(IReadOnlyList<PortalTicketView> Items, int Total);

    private static bool IsTerminal(SupportTicketStatus s) =>
        s is SupportTicketStatus.Resolved or SupportTicketStatus.Closed or SupportTicketStatus.Cancelled;

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<TicketPage>> SearchAsync(
        MembershipContext ctx, Guid? caseId, Guid? clinicId, string? owner,
        string? status, string? category, string? priority, bool overdueOnly,
        int page, int pageSize, CancellationToken ct = default, string? query = null)
    {
        if (!ctx.Has("support.manage")) return Result<TicketPage>.Fail(Errors.Forbidden());
        var needle = (query ?? string.Empty).Trim();
        if (needle.Length > 100)
            return Result<TicketPage>.Fail(Errors.Validation("Search text must be 100 characters or fewer."));
        if (caseId.HasValue)
        {
            var kase = await cases.GetAsync(caseId.Value, ct);
            if (kase is null || kase.OrgId != ctx.OrgId)
                return Result<TicketPage>.Fail(Errors.NotFound("case", caseId.Value.ToString()));
        }
        if (status is not null && !Enum.TryParse<SupportTicketStatus>(status, ignoreCase: true, out _))
            return Result<TicketPage>.Fail(Errors.Validation("Unknown ticket status filter."));
        if (category is not null && !Enum.TryParse<SupportTicketCategory>(category, ignoreCase: true, out _))
            return Result<TicketPage>.Fail(Errors.Validation("Unknown ticket category filter."));
        if (priority is not null && !Enum.TryParse<CasePriority>(priority, ignoreCase: true, out _))
            return Result<TicketPage>.Fail(Errors.Validation("Unknown ticket priority filter."));

        Guid? ownerId = null;
        var onlyUnassigned = false;
        if (!string.IsNullOrWhiteSpace(owner))
        {
            if (string.Equals(owner, "me", StringComparison.OrdinalIgnoreCase))
                ownerId = ctx.MembershipId;
            else if (string.Equals(owner, "unassigned", StringComparison.OrdinalIgnoreCase))
                onlyUnassigned = true;
            else if (Guid.TryParse(owner, out var parsed))
            {
                var member = await memberships.GetAsync(parsed, ct);
                if (member is null || member.OrgId != ctx.OrgId
                    || member.Status != Domain.Identity.MembershipStatus.Active)
                    return Result<TicketPage>.Ok(new TicketPage([], 0));
                ownerId = parsed;
            }
            else return Result<TicketPage>.Fail(Errors.Validation("Unknown owner filter."));
        }

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var result = await tickets.SearchAsync(ctx.OrgId, caseId, clinicId, ownerId, onlyUnassigned,
            status, category, priority, overdueOnly, today,
            page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct,
            string.IsNullOrEmpty(needle) ? null : needle);
        return Result<TicketPage>.Ok(result);
    }

    public async Task<Result<TicketDetails>> GetAsync(
        MembershipContext ctx, Guid ticketId, CancellationToken ct = default)
    {
        if (!ctx.Has("support.manage")) return Result<TicketDetails>.Fail(Errors.Forbidden());
        var ticket = await tickets.GetAsync(ticketId, ct);
        if (ticket is null || ticket.OrgId != ctx.OrgId)
            return Result<TicketDetails>.Fail(Errors.NotFound("ticket", ticketId.ToString()));
        return Result<TicketDetails>.Ok(ToDetails(ticket));
    }

    public async Task<Result<TicketDetails>> CreateAsync(
        MembershipContext ctx, Guid caseId, TicketInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("support.manage")) return Result<TicketDetails>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TicketDetails>.Fail(writable.Error);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<TicketDetails>.Fail(Errors.NotFound("case", caseId.ToString()));

        if (!Enum.TryParse<SupportTicketCategory>(input.Category, ignoreCase: true, out var category))
            return Result<TicketDetails>.Fail(Errors.Validation("Unknown ticket category (Request, Complaint, Correction, DeliveryFollowUp)."));
        if (!Enum.TryParse<CasePriority>(input.Priority, ignoreCase: true, out var priority))
            return Result<TicketDetails>.Fail(Errors.Validation("Unknown ticket priority (Normal, Rush)."));
        var title = (input.Title ?? string.Empty).Trim();
        if (title.Length < 1 || title.Length > 200)
            return Result<TicketDetails>.Fail(Errors.Validation("Ticket title is required (1-200 characters)."));
        var description = BlankToNull(input.Description);
        if (description is not null && description.Length > 2000)
            return Result<TicketDetails>.Fail(Errors.Validation("Ticket description is limited to 2000 characters."));

        Guid? owner = null;
        if (input.OwnerMembershipId.HasValue)
        {
            if (!ctx.Has("support.assign")) return Result<TicketDetails>.Fail(Errors.Forbidden());
            var member = await ActiveMemberAsync(ctx, input.OwnerMembershipId.Value, ct);
            if (member is null)
                return Result<TicketDetails>.Fail(Errors.Validation("Assignment requires an active member of this organization."));
            owner = member.MembershipId;
        }

        Guid? shipmentId = null;
        if (input.ShipmentId.HasValue)
        {
            var shipment = await shipments.GetAsync(input.ShipmentId.Value, ct);
            if (shipment is null || shipment.OrgId != ctx.OrgId || shipment.CaseId != caseId)
                return Result<TicketDetails>.Fail(Errors.NotFound("shipment", input.ShipmentId.Value.ToString()));
            if (category != SupportTicketCategory.DeliveryFollowUp)
                return Result<TicketDetails>.Fail(Errors.Validation("Only delivery follow-ups can reference a shipment."));
            shipmentId = shipment.ShipmentId;
        }

        var ticket = new SupportTicket
        {
            TicketId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            ClinicId = kase.ClinicId,
            Category = category,
            Priority = priority,
            Title = title,
            Description = description,
            OwnerMembershipId = owner,
            ShipmentId = shipmentId,
            DueDate = input.DueDate,
            Status = SupportTicketStatus.Open,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await tickets.AddAsync(ticket, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = caseId, Action = "case.ticket-created",
            ActorMembershipId = ctx.MembershipId, Detail = $"{category}: {title}", CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "ticket.created",
            "case", caseId.ToString(), "success", detail: $"{category}: {title}", ct: ct);
        return Result<TicketDetails>.Ok(ToDetails(ticket));
    }

    public async Task<Result<TicketDetails>> AssignAsync(
        MembershipContext ctx, Guid ticketId, Guid? ownerMembershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("support.assign")) return Result<TicketDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TicketDetails>.Fail(writable.Error);
        var ticket = await OwnedAsync(ctx, ticketId, ct);
        if (ticket is null) return Result<TicketDetails>.Fail(Errors.NotFound("ticket", ticketId.ToString()));
        if (IsTerminal(ticket.Status))
            return Result<TicketDetails>.Fail(Errors.Conflict(
                $"Terminal tickets cannot be reassigned (current: {ticket.Status})."));

        Guid? owner = null;
        if (ownerMembershipId.HasValue)
        {
            var member = await ActiveMemberAsync(ctx, ownerMembershipId.Value, ct);
            if (member is null)
                return Result<TicketDetails>.Fail(Errors.Validation("Assignment requires an active member of this organization."));
            owner = member.MembershipId;
        }
        ticket.OwnerMembershipId = owner;
        if (owner.HasValue)
            await NotifyPartiesAsync(ctx, ticket, NotificationEvents.TicketAssigned, [owner.Value], ct);
        return await SaveAsync(ctx, ticket, "case.ticket-assigned", owner?.ToString() ?? "unassigned", ct);
    }

    public async Task<Result<TicketDetails>> StartAsync(
        MembershipContext ctx, Guid ticketId, CancellationToken ct = default)
    {
        if (!ctx.Has("support.manage")) return Result<TicketDetails>.Fail(Errors.Forbidden());
        var ticket = await OwnedAsync(ctx, ticketId, ct);
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TicketDetails>.Fail(writable.Error);
        if (ticket is null) return Result<TicketDetails>.Fail(Errors.NotFound("ticket", ticketId.ToString()));
        if (ticket.Status != SupportTicketStatus.Open)
            return Result<TicketDetails>.Fail(Errors.Conflict(
                $"Only open tickets can start (current: {ticket.Status})."));
        if (!ticket.OwnerMembershipId.HasValue)
            return Result<TicketDetails>.Fail(Errors.Conflict("A ticket needs an owner before it can start."));
        ticket.Status = SupportTicketStatus.InProgress;
        ticket.FirstResponseAtUtc ??= clock.UtcNow;
        return await SaveAsync(ctx, ticket, "case.ticket-started", ticket.Title, ct);
    }

    public async Task<Result<TicketDetails>> WaitAsync(
        MembershipContext ctx, Guid ticketId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("support.manage")) return Result<TicketDetails>.Fail(Errors.Forbidden());
        var ticket = await OwnedAsync(ctx, ticketId, ct);
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TicketDetails>.Fail(writable.Error);
        if (ticket is null) return Result<TicketDetails>.Fail(Errors.NotFound("ticket", ticketId.ToString()));
        if (ticket.Status != SupportTicketStatus.InProgress)
            return Result<TicketDetails>.Fail(Errors.Conflict(
                $"Only tickets in progress can wait on the clinic (current: {ticket.Status})."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3 || reason.Length > 1000)
            return Result<TicketDetails>.Fail(Errors.Validation("A wait reason is required (3-1000 characters)."));
        ticket.Status = SupportTicketStatus.WaitingOnClinic;
        ticket.StatusNote = reason;
        await NotifyClinicAsync(ctx, ticket, "ticket-waiting", ct);
        return await SaveAsync(ctx, ticket, "case.ticket-waiting", reason, ct);
    }

    public async Task<Result<TicketDetails>> ResumeAsync(
        MembershipContext ctx, Guid ticketId, CancellationToken ct = default)
    {
        if (!ctx.Has("support.manage")) return Result<TicketDetails>.Fail(Errors.Forbidden());
        var ticket = await OwnedAsync(ctx, ticketId, ct);
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TicketDetails>.Fail(writable.Error);
        if (ticket is null) return Result<TicketDetails>.Fail(Errors.NotFound("ticket", ticketId.ToString()));
        if (ticket.Status != SupportTicketStatus.WaitingOnClinic)
            return Result<TicketDetails>.Fail(Errors.Conflict(
                $"Only waiting tickets can resume (current: {ticket.Status})."));
        ticket.Status = SupportTicketStatus.InProgress;
        return await SaveAsync(ctx, ticket, "case.ticket-resumed", ticket.Title, ct);
    }

    public async Task<Result<TicketDetails>> ResolveAsync(
        MembershipContext ctx, Guid ticketId, string resolution, CancellationToken ct = default)
    {
        if (!ctx.Has("support.manage")) return Result<TicketDetails>.Fail(Errors.Forbidden());
        var ticket = await OwnedAsync(ctx, ticketId, ct);
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TicketDetails>.Fail(writable.Error);
        if (ticket is null) return Result<TicketDetails>.Fail(Errors.NotFound("ticket", ticketId.ToString()));
        if (ticket.Status is not (SupportTicketStatus.InProgress or SupportTicketStatus.WaitingOnClinic))
            return Result<TicketDetails>.Fail(Errors.Conflict(
                $"Only tickets in progress or waiting can resolve (current: {ticket.Status})."));
        resolution = (resolution ?? string.Empty).Trim();
        if (resolution.Length < 3 || resolution.Length > 2000)
            return Result<TicketDetails>.Fail(Errors.Validation("A resolution note is required (3-2000 characters)."));
        ticket.Status = SupportTicketStatus.Resolved;
        ticket.StatusNote = resolution;
        ticket.ResolvedAtUtc = clock.UtcNow;
        await NotifyPartiesAsync(ctx, ticket, NotificationEvents.TicketResolved,
            ticket.OwnerMembershipId.HasValue
                ? [ticket.CreatedByMembershipId, ticket.OwnerMembershipId.Value]
                : [ticket.CreatedByMembershipId], ct);
        return await SaveAsync(ctx, ticket, "case.ticket-resolved", resolution, ct);
    }

    public async Task<Result<TicketDetails>> CloseAsync(
        MembershipContext ctx, Guid ticketId, CancellationToken ct = default)
    {
        if (!ctx.Has("support.manage")) return Result<TicketDetails>.Fail(Errors.Forbidden());
        var ticket = await OwnedAsync(ctx, ticketId, ct);
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TicketDetails>.Fail(writable.Error);
        if (ticket is null) return Result<TicketDetails>.Fail(Errors.NotFound("ticket", ticketId.ToString()));
        if (ticket.Status != SupportTicketStatus.Resolved)
            return Result<TicketDetails>.Fail(Errors.Conflict(
                $"Only resolved tickets can close (current: {ticket.Status})."));
        ticket.Status = SupportTicketStatus.Closed;
        ticket.ClosedAtUtc = clock.UtcNow;
        await NotifyPartiesAsync(ctx, ticket, NotificationEvents.TicketClosed,
            ticket.OwnerMembershipId.HasValue
                ? [ticket.CreatedByMembershipId, ticket.OwnerMembershipId.Value]
                : [ticket.CreatedByMembershipId], ct);
        return await SaveAsync(ctx, ticket, "case.ticket-closed", ticket.Title, ct);
    }

    public async Task<Result<TicketDetails>> CancelAsync(
        MembershipContext ctx, Guid ticketId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("support.manage")) return Result<TicketDetails>.Fail(Errors.Forbidden());
        var ticket = await OwnedAsync(ctx, ticketId, ct);
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TicketDetails>.Fail(writable.Error);
        if (ticket is null) return Result<TicketDetails>.Fail(Errors.NotFound("ticket", ticketId.ToString()));
        if (IsTerminal(ticket.Status))
            return Result<TicketDetails>.Fail(Errors.Conflict(
                $"Terminal tickets cannot be cancelled (current: {ticket.Status})."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3 || reason.Length > 1000)
            return Result<TicketDetails>.Fail(Errors.Validation("A cancel reason is required (3-1000 characters)."));
        ticket.Status = SupportTicketStatus.Cancelled;
        ticket.StatusNote = reason;
        return await SaveAsync(ctx, ticket, "case.ticket-cancelled", reason, ct);
    }

    private async Task<SupportTicket?> OwnedAsync(MembershipContext ctx, Guid ticketId, CancellationToken ct)
    {
        var ticket = await tickets.GetAsync(ticketId, ct);
        return ticket is null || ticket.OrgId != ctx.OrgId ? null : ticket;
    }

    private async Task<Domain.Identity.Membership?> ActiveMemberAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct)
    {
        var member = await memberships.GetAsync(membershipId, ct);
        return member is null || member.OrgId != ctx.OrgId
            || member.Status != Domain.Identity.MembershipStatus.Active
            ? null : member;
    }

    /// <summary>B68 notification fan-out for ticket events. Recipients resolve to
    /// stable user ids; inactive/foreign members, empty ids, and the acting user are
    /// skipped. Creation is idempotent per dedupe key (same-UoW, committed with the
    /// ticket change), so retries never duplicate rows.</summary>
    private async Task NotifyPartiesAsync(
        MembershipContext ctx, SupportTicket ticket, string eventType,
        IEnumerable<Guid> recipientMembershipIds, CancellationToken ct)
    {
        foreach (var membershipId in recipientMembershipIds.Distinct())
        {
            var member = await ActiveMemberAsync(ctx, membershipId, ct);
            if (member is null || member.UserId == Guid.Empty || member.UserId == ctx.UserId) continue;
            _ = await notifications.CreateAsync(ctx.OrgId, member.UserId, eventType, "support",
                "ticket", ticket.TicketId, ticket.CaseId, ctx.MembershipId, ct,
                dedupeKey: $"{eventType}:ticket:{ticket.TicketId:N}:{member.UserId:N}");
        }
    }

    private async Task<Result<TicketDetails>> SaveAsync(
        MembershipContext ctx, SupportTicket ticket, string eventAction, string detail,
        CancellationToken ct)
    {
        await tickets.UpdateAsync(ticket, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = ticket.CaseId, Action = eventAction,
            ActorMembershipId = ctx.MembershipId, Detail = detail, CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TicketDetails>.Fail(Errors.Conflict("Ticket changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "ticket." + eventAction["case.ticket-".Length..],
            "ticket", ticket.TicketId.ToString(), "success", detail: detail, ct: ct);
        return Result<TicketDetails>.Ok(ToDetails(ticket));
    }

    private TicketDetails ToDetails(SupportTicket t)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var overdue = t.DueDate.HasValue && t.DueDate.Value < today && !IsTerminal(t.Status);
        return new TicketDetails(t.TicketId, t.CaseId, t.ClinicId, t.Category.ToString(),
            t.Priority.ToString(), t.Title, t.Description, t.Status.ToString(),
            t.OwnerMembershipId, t.ShipmentId, t.DueDate, t.StatusNote, overdue,
            t.CreatedByMembershipId, t.CreatedAtUtc,
            t.FirstResponseAtUtc, t.ResolvedAtUtc, t.ClosedAtUtc);
    }

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // Feature 38: portal access gate — portal scope pinned to the ticket's clinic.
    // Mirrors EnsurePortalTicketAsync (perm + membership + scope + org-active
    // + ticket binding + account); read-only so it returns false instead of
    // failing with typed errors.
    public async Task<bool> CanAccessTicketAsync(
        MembershipContext ctx, Guid ticketId, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || !ctx.PortalClinicId.HasValue) return false;
        var clinicId = ctx.PortalClinicId.Value;
        var membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership is null || membership.Status != MembershipStatus.Active
            || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
            return false;
        var scope = await portalScopes.GetByMembershipAsync(ctx.MembershipId, ct);
        if (scope is null || scope.OrgId != ctx.OrgId || scope.ClinicId != clinicId)
            return false;
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return false;
        var ticket = await tickets.GetAsync(ticketId, ct);
        if (ticket is null || ticket.OrgId != ctx.OrgId || ticket.ClinicId != clinicId)
            return false;
        var account = await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct);
        if (!CustomerAccountPolicy.AllowsPortalRead(account?.Status))
            return false;
        return true;
    }

    private async Task<Result<(SupportTicket Ticket, bool CanWrite)>> EnsurePortalTicketAsync(MembershipContext ctx, Guid ticketId, CancellationToken ct)
    {
        Guid clinicId = default;
        int num2;
        if (ctx.Has("portal.read"))
        {
            Guid? portalClinicId = ctx.PortalClinicId;
            int num;
            if (portalClinicId.HasValue)
            {
                clinicId = portalClinicId.GetValueOrDefault();
                num = 1;
            }
            else
            {
                num = 0;
            }
            num2 = ((num == 0) ? 1 : 0);
        }
        else
        {
            num2 = 1;
        }
        if (num2 != 0)
        {
            return Result<(SupportTicket, bool)>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Membership membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership == null || membership.Status != MembershipStatus.Active || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
        {
            return Result<(SupportTicket, bool)>.Fail(Errors.AuthenticationFailed());
        }
        DentistPortalScope scope = await portalScopes.GetByMembershipAsync(ctx.MembershipId, ct);
        if (scope == null || scope.OrgId != ctx.OrgId || scope.ClinicId != clinicId)
        {
            return Result<(SupportTicket, bool)>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        Organization org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org == null || org.Status != OrgStatus.Active)
        {
            return Result<(SupportTicket, bool)>.Fail(Errors.Forbidden("This organization is not available; contact the laboratory."));
        }
        SupportTicket ticket = await tickets.GetAsync(ticketId, ct);
        if (ticket == null || ticket.OrgId != ctx.OrgId || ticket.ClinicId != clinicId)
        {
            return Result<(SupportTicket, bool)>.Fail(Errors.NotFound("ticket", ticketId.ToString()));
        }
        CustomerAccount account = await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct);
        if (!CustomerAccountPolicy.AllowsPortalRead(account?.Status))
        {
            return Result<(SupportTicket, bool)>.Fail(Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
        }
        return Result<(SupportTicket, bool)>.Ok((ticket, CustomerAccountPolicy.AllowsPortalWrite(account?.Status)));
    }

    private async Task<PortalTicketView> ToPortalTicketViewAsync(MembershipContext ctx, SupportTicket ticket, CancellationToken ct)
    {
        Case kase = await cases.GetAsync(ticket.CaseId, ct);
        string ownerSide = "Laboratory";
        Guid? ownerMembershipId = ticket.OwnerMembershipId;
        Guid owner = default;
        int num;
        if (ownerMembershipId.HasValue)
        {
            owner = ownerMembershipId.GetValueOrDefault();
            num = 1;
        }
        else
        {
            num = 0;
        }
        if (num != 0)
        {
            ownerSide = ((await portalScopes.GetByMembershipAsync(owner, ct) != null) ? "Clinic" : "Laboratory");
        }
        DateOnly today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        Guid ticketId = ticket.TicketId;
        Guid caseId = ticket.CaseId;
        string caseNumber = kase?.CaseNumber ?? string.Empty;
        string category = ticket.Category.ToString();
        string priority = ticket.Priority.ToString();
        string title = ticket.Title;
        string description = ticket.Description;
        string status = ticket.Status.ToString();
        string statusNote = ticket.StatusNote;
        Guid? shipmentId = ticket.ShipmentId;
        DateOnly? dueDate = ticket.DueDate;
        bool flag = ticket.DueDate.HasValue && ticket.DueDate.Value < today;
        bool flag2 = flag;
        if (flag2)
        {
            SupportTicketStatus status2 = ticket.Status;
            bool flag3 = (uint)(status2 - 3) <= 2u;
            flag2 = !flag3;
        }
        bool isMine = ticket.CreatedByMembershipId == ctx.MembershipId;
        string ownerSide2 = ownerSide;
        DateTimeOffset createdAtUtc = ticket.CreatedAtUtc;
        DateTimeOffset? firstResponseAtUtc = ticket.FirstResponseAtUtc;
        DateTimeOffset? resolvedAtUtc = ticket.ResolvedAtUtc;
        DateTimeOffset? closedAtUtc = ticket.ClosedAtUtc;
        bool flag4 = ticket.Status == SupportTicketStatus.WaitingOnClinic;
        bool flag5 = flag4;
        if (flag5)
        {
            flag5 = CustomerAccountPolicy.AllowsPortalWrite((await accounts.GetByClinicAsync(ctx.OrgId, ticket.ClinicId, ct))?.Status);
        }
        return new PortalTicketView(ticketId, caseId, caseNumber, category, priority, title, description, status, statusNote, shipmentId, dueDate, flag2, isMine, ownerSide2, createdAtUtc, firstResponseAtUtc, resolvedAtUtc, closedAtUtc, flag5);
    }

    public async Task<Result<PortalTicketPage>> ListMyTicketsAsync(MembershipContext ctx, Guid? caseId, string? status, int page, int pageSize, CancellationToken ct = default(CancellationToken))
    {
        Guid clinicId = default;
        int num2;
        if (ctx.Has("portal.read"))
        {
            Guid? portalClinicId = ctx.PortalClinicId;
            int num;
            if (portalClinicId.HasValue)
            {
                clinicId = portalClinicId.GetValueOrDefault();
                num = 1;
            }
            else
            {
                num = 0;
            }
            num2 = ((num == 0) ? 1 : 0);
        }
        else
        {
            num2 = 1;
        }
        if (num2 != 0)
        {
            return Result<PortalTicketPage>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        }
        if (!CustomerAccountPolicy.AllowsPortalRead((await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct))?.Status))
        {
            return Result<PortalTicketPage>.Fail(Errors.Forbidden("This customer account is closed. Contact the laboratory for assistance."));
        }
        if (caseId.HasValue)
        {
            Case kase = await cases.GetAsync(caseId.Value, ct);
            if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
            {
                return Result<PortalTicketPage>.Fail(Errors.NotFound("case", caseId.Value.ToString()));
            }
        }
        if (status != null && !Enum.TryParse<SupportTicketStatus>(status, ignoreCase: true, out var _))
        {
            return Result<PortalTicketPage>.Fail(Errors.Validation("Unknown ticket status filter."));
        }
        DateOnly today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        ISupportTicketStore supportTicketStore = tickets;
        Guid orgId = ctx.OrgId;
        Guid? caseId2 = caseId;
        Guid? clinicId2 = clinicId;
        Guid? ownerId = null;
        DateOnly today2 = today;
        int page2 = ((page <= 0) ? 1 : page);
        bool flag = ((pageSize < 1 || pageSize > 200) ? true : false);
        TicketPage result2 = await supportTicketStore.SearchAsync(orgId, caseId2, clinicId2, ownerId, onlyUnassigned: false, status, null, null, overdueOnly: false, today2, page2, flag ? 50 : pageSize, ct);
        List<PortalTicketView> items = new List<PortalTicketView>();
        foreach (SupportTicket t in result2.Items)
        {
            List<PortalTicketView> list = items;
            list.Add(await ToPortalTicketViewAsync(ctx, t, ct));
        }
        return Result<PortalTicketPage>.Ok(new PortalTicketPage(items, result2.Total));
    }

    public async Task<Result<PortalTicketView>> GetMyTicketAsync(MembershipContext ctx, Guid ticketId, CancellationToken ct = default(CancellationToken))
    {
        Result<(SupportTicket Ticket, bool CanWrite)> found = await EnsurePortalTicketAsync(ctx, ticketId, ct);
        if (found.IsFailure)
        {
            return Result<PortalTicketView>.Fail(found.Error);
        }
        return Result<PortalTicketView>.Ok(await ToPortalTicketViewAsync(ctx, found.Value.Ticket, ct));
    }

    public async Task<Result<PortalTicketView>> CreateMyTicketAsync(MembershipContext ctx, Guid caseId, TicketInput input, CancellationToken ct = default(CancellationToken))
    {
        Guid clinicId = default;
        int num2;
        if (ctx.Has("portal.orders.create"))
        {
            Guid? portalClinicId = ctx.PortalClinicId;
            int num;
            if (portalClinicId.HasValue)
            {
                clinicId = portalClinicId.GetValueOrDefault();
                num = 1;
            }
            else
            {
                num = 0;
            }
            num2 = ((num == 0) ? 1 : 0);
        }
        else
        {
            num2 = 1;
        }
        if (num2 != 0)
        {
            return Result<PortalTicketView>.Fail(Errors.Forbidden("Portal orders require a clinic-scoped membership with order permission."));
        }
        if (!CustomerAccountPolicy.AllowsPortalWrite((await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct))?.Status))
        {
            return Result<PortalTicketView>.Fail(Errors.Forbidden("This customer account is read-only. New orders, messages and uploads are disabled."));
        }
        Result writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure)
        {
            return Result<PortalTicketView>.Fail(writable.Error);
        }
        Case kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
        {
            return Result<PortalTicketView>.Fail(Errors.NotFound("case", caseId.ToString()));
        }
        if (!Enum.TryParse<SupportTicketCategory>(input.Category, ignoreCase: true, out var category))
        {
            return Result<PortalTicketView>.Fail(Errors.Validation("Unknown ticket category (Request, Complaint, Correction, DeliveryFollowUp)."));
        }
        if (!Enum.TryParse<CasePriority>(input.Priority, ignoreCase: true, out var priority))
        {
            return Result<PortalTicketView>.Fail(Errors.Validation("Unknown ticket priority (Normal, Rush)."));
        }
        string title = (input.Title ?? string.Empty).Trim();
        if (title.Length < 1 || title.Length > 200)
        {
            return Result<PortalTicketView>.Fail(Errors.Validation("Ticket title is required (1-200 characters)."));
        }
        string description = (string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim());
        if (description != null && description.Length > 2000)
        {
            return Result<PortalTicketView>.Fail(Errors.Validation("Ticket description is limited to 2000 characters."));
        }
        Guid? shipmentId = null;
        if (input.ShipmentId.HasValue)
        {
            Shipment shipment = await shipments.GetAsync(input.ShipmentId.Value, ct);
            if (shipment == null || shipment.OrgId != ctx.OrgId || shipment.CaseId != caseId)
            {
                return Result<PortalTicketView>.Fail(Errors.NotFound("shipment", input.ShipmentId.Value.ToString()));
            }
            if (category != SupportTicketCategory.DeliveryFollowUp)
            {
                return Result<PortalTicketView>.Fail(Errors.Validation("Only delivery follow-ups can reference a shipment."));
            }
            shipmentId = shipment.ShipmentId;
        }
        SupportTicket ticket = new SupportTicket
        {
            TicketId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            ClinicId = kase.ClinicId,
            Category = category,
            Priority = priority,
            Title = title,
            Description = description,
            Status = SupportTicketStatus.Open,
            ShipmentId = shipmentId,
            DueDate = input.DueDate,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await tickets.AddAsync(ticket, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.ticket-created",
            ActorMembershipId = ctx.MembershipId,
            Detail = $"{category}: {title}",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result<PortalTicketView>.Fail(Errors.Conflict("The ticket could not be saved; retry the operation."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "ticket.created", "case", caseId.ToString(), "success", $"{category}: {title}", null, null, ct);
        await uow.SaveChangesAsync(ct);
        return Result<PortalTicketView>.Ok(await ToPortalTicketViewAsync(ctx, ticket, ct));
    }

    public async Task<Result<PortalTicketView>> RespondMyTicketAsync(MembershipContext ctx, Guid ticketId, string body, CancellationToken ct = default(CancellationToken))
    {
        Result<(SupportTicket Ticket, bool CanWrite)> found = await EnsurePortalTicketAsync(ctx, ticketId, ct);
        if (found.IsFailure)
        {
            return Result<PortalTicketView>.Fail(found.Error);
        }
        if (!found.Value.CanWrite)
        {
            return Result<PortalTicketView>.Fail(Errors.Forbidden("This customer account is read-only. New orders, messages and uploads are disabled."));
        }
        SupportTicket ticket = found.Value.Ticket;
        if (ticket.Status != SupportTicketStatus.WaitingOnClinic)
        {
            return Result<PortalTicketView>.Fail(Errors.Conflict($"Only tickets waiting on the clinic can be answered (current: {ticket.Status})."));
        }
        body = (body ?? string.Empty).Trim();
        if (body.Length < 1 || body.Length > 2000)
        {
            return Result<PortalTicketView>.Fail(Errors.Validation("A response of 1-2000 characters is required."));
        }
        Result writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure)
        {
            return Result<PortalTicketView>.Fail(writable.Error);
        }
        await history.AddNoteAsync(new CaseNote
        {
            CaseNoteId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = ticket.CaseId,
            AuthorMembershipId = ctx.MembershipId,
            Body = body,
            Kind = "Message",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        ticket.Status = SupportTicketStatus.InProgress;
        SupportTicket supportTicket = ticket;
        DateTimeOffset? firstResponseAtUtc = supportTicket.FirstResponseAtUtc;
        firstResponseAtUtc.GetValueOrDefault();
        if (!firstResponseAtUtc.HasValue)
        {
            DateTimeOffset utcNow = clock.UtcNow;
            supportTicket.FirstResponseAtUtc = utcNow;
        }
        await tickets.UpdateAsync(ticket, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = ticket.CaseId,
            Action = "case.ticket-resumed",
            ActorMembershipId = ctx.MembershipId,
            Detail = ticket.Title,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        if (ticket.OwnerMembershipId.HasValue)
        {
            await NotifyPartiesAsync(ctx, ticket, "ticket-responded", [ticket.OwnerMembershipId.Value], ct);
        }
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result<PortalTicketView>.Fail(Errors.Conflict("Ticket changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "ticket.responded", "ticket", ticketId.ToString(), "success", ticket.Title, null, null, ct);
        await uow.SaveChangesAsync(ct);
        return Result<PortalTicketView>.Ok(await ToPortalTicketViewAsync(ctx, ticket, ct));
    }

    private async Task NotifyClinicAsync(MembershipContext ctx, SupportTicket ticket, string eventType, CancellationToken ct)
    {
        foreach (DentistPortalScope scope in await portalScopes.ListByClinicAsync(ctx.OrgId, ticket.ClinicId, ct))
        {
            Membership member = await ActiveMemberAsync(ctx, scope.MembershipId, ct);
            if (member != null && !(member.UserId == Guid.Empty) && !(member.UserId == ctx.UserId))
            {
                await notifications.CreateAsync(ctx.OrgId, member.UserId, eventType, "support", "ticket", ticket.TicketId, ticket.CaseId, ctx.MembershipId, ct,
                    dedupeKey: $"{eventType}:ticket:{ticket.TicketId:N}:{member.UserId:N}");
            }
        }
    }
}

