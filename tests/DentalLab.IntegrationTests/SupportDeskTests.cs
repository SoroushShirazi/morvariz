// G37 service-level acceptance: ticket lifecycle on real cases (any status),
// server-enforced transitions, owner eligibility, shipment pairing rules,
// permission gates, tenant isolation, audit + case-history trail.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class SupportDeskTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var auth = sp.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Error?.Code);
        await auth.RequestEmailConfirmationAsync(email,
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var ms = sp.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static T Need<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<(Guid ClinicId, Guid CaseId)> SeedCaseAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinicId = Need(await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Desk Clinic {suffix}", "Lena", "lena@clinic.test",
                null, null, null, true, "Phone"));
        var item = Need(await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"DSK-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null));
        var caseId = Need(await sp.GetRequiredService<CaseService>()
            .CreateAsync(ctx, clinicId, null, $"DSK-{suffix}", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
                [new CaseLineInput(item, "11", "A2", null, 1, null)])).CaseId;
        return (clinicId, caseId);
    }

    private static SupportDeskService Svc(ServiceProvider root)
    {
        var scope = root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<SupportDeskService>();
    }

    [Fact]
    public async Task Lifecycle_Runs_Open_To_Close_With_Measured_Response_Time()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "deskowner", "deskowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Desk Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, caseId) = await SeedCaseAsync(root, ctx, "lc1");
        var svc = Svc(root);

        var created = Need(await svc.CreateAsync(ctx, caseId,
            new TicketInput("Complaint", "Rush", "Shade mismatch", "Patient unhappy with A2",
                ctx.MembershipId, null, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)))));
        Assert.Equal("Open", created.Status);
        Assert.Equal("Complaint", created.Category);
        Assert.Equal("Rush", created.Priority);
        Assert.False(created.Overdue);
        Assert.Null(created.FirstResponseAtUtc);

        // Start requires the owner and stamps first response.
        var started = Need(await svc.StartAsync(ctx, created.TicketId));
        Assert.Equal("InProgress", started.Status);
        Assert.NotNull(started.FirstResponseAtUtc);

        // Wait/resume round-trip with reason.
        var waiting = Need(await svc.WaitAsync(ctx, created.TicketId, "Need a shade photo from the clinic"));
        Assert.Equal("WaitingOnClinic", waiting.Status);
        var resumed = Need(await svc.ResumeAsync(ctx, created.TicketId));
        Assert.Equal("InProgress", resumed.Status);

        // Resolve requires a resolution note; close acknowledges.
        FailCode(await svc.ResolveAsync(ctx, created.TicketId, "ok"), "validation");
        var resolved = Need(await svc.ResolveAsync(ctx, created.TicketId, "Remade in A3; clinic confirmed fit"));
        Assert.Equal("Resolved", resolved.Status);
        Assert.NotNull(resolved.ResolvedAtUtc);
        Assert.True(resolved.ResolvedAtUtc >= resolved.FirstResponseAtUtc);
        var closed = Need(await svc.CloseAsync(ctx, created.TicketId));
        Assert.Equal("Closed", closed.Status);
        Assert.NotNull(closed.ClosedAtUtc);

        // Terminal states reject further transitions.
        FailCode(await svc.StartAsync(ctx, created.TicketId), "conflict");
        FailCode(await svc.CancelAsync(ctx, created.TicketId, "Too late to cancel"), "conflict");
        FailCode(await svc.AssignAsync(ctx, created.TicketId, ctx.MembershipId), "conflict");

        // History + audit trail recorded every transition (drain the relay:
        // org/clinic/item/case setup rows precede the ticket rows in the batch).
        using (var scope = root.CreateScope())
        {
            var relay = scope.ServiceProvider.GetRequiredService<DentalLab.Infrastructure.Processing.OutboxRelay>();
            for (var i = 0; i < 10 && await relay.DispatchDueBatchAsync(CancellationToken.None) > 0; i++) { }
        }
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DentalLab.Infrastructure.Persistence.OperationsDbContext>();
            // Create is filed under the case resource (task.created precedent);
            // transitions are filed under the ticket resource.
            var actions = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
                db.AuditEvents.IgnoreQueryFilters()
                    .Where(a => a.TenantId == orgId && a.Action.StartsWith("ticket."))
                    .Select(a => a.Action));
            Assert.Contains("ticket.created", actions);
            Assert.Contains("ticket.resolved", actions);
            var events = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
                db.CaseEvents.IgnoreQueryFilters()
                    .Where(e => e.OrgId == orgId && e.CaseId == caseId && e.Action.StartsWith("case.ticket-"))
                    .Select(e => e.Action));
            Assert.Contains("case.ticket-created", events);
            Assert.Contains("case.ticket-resolved", events);
        }
    }

    [Fact]
    public async Task Validation_Ownership_And_Shipment_Pairing_Hold()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "deskowner2", "deskowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Desk Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, caseId) = await SeedCaseAsync(root, ctx, "v1");
        var svc = Svc(root);
        TicketInput Input(string category = "Request", string priority = "Normal") =>
            new(category, priority, "T", null, null, null, null);

        FailCode(await svc.CreateAsync(ctx, Guid.NewGuid(), Input()), "not-found");
        FailCode(await svc.CreateAsync(ctx, caseId, Input(category: "Plumbing")), "validation");
        FailCode(await svc.CreateAsync(ctx, caseId, Input(priority: "Critical")), "validation");
        FailCode(await svc.CreateAsync(ctx, caseId,
            new TicketInput("Request", "Normal", "", null, null, null, null)), "validation");
        // Shipment links require an existing same-case shipment + the follow-up category.
        FailCode(await svc.CreateAsync(ctx, caseId,
            new TicketInput("Request", "Normal", "T", null, null, Guid.NewGuid(), null)), "not-found");

        var ticket = Need(await svc.CreateAsync(ctx, caseId, Input()));
        // Start without an owner is rejected; unknown owners are rejected.
        FailCode(await svc.StartAsync(ctx, ticket.TicketId), "conflict");
        FailCode(await svc.AssignAsync(ctx, ticket.TicketId, Guid.NewGuid()), "validation");
        // Illegal transitions are rejected server-side.
        FailCode(await svc.ResolveAsync(ctx, ticket.TicketId, "Too early"), "conflict");
        FailCode(await svc.CloseAsync(ctx, ticket.TicketId), "conflict");
        FailCode(await svc.WaitAsync(ctx, ticket.TicketId, "Still open, not started"), "conflict");
        // Once started, short reasons fail validation instead.
        Need(await svc.AssignAsync(ctx, ticket.TicketId, ctx.MembershipId));
        Need(await svc.StartAsync(ctx, ticket.TicketId));
        FailCode(await svc.WaitAsync(ctx, ticket.TicketId, "no"), "validation");
        FailCode(await svc.CancelAsync(ctx, ticket.TicketId, "x"), "validation");
        var cancelled = Need(await svc.CancelAsync(ctx, ticket.TicketId, "Duplicate of front-desk call log"));
        Assert.Equal("Cancelled", cancelled.Status);
    }

    [Fact]
    public async Task Desk_Is_Permission_Gated_Searchable_And_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "deskowner3", "deskowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Desk Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, caseId) = await SeedCaseAsync(root, ctx, "s1");
        var svc = Svc(root);
        var ticket = Need(await svc.CreateAsync(ctx, caseId,
            new TicketInput("Correction", "Normal", "Wrong tooth", null, ctx.MembershipId, null, null)));

        // Search filters work on real rows.
        var all = Need(await svc.SearchAsync(ctx, null, null, null, null, null, null, false, 1, 50));
        Assert.Equal(1, all.Total);
        var byCategory = Need(await svc.SearchAsync(ctx, null, null, null, null, "Correction", null, false, 1, 50));
        Assert.Equal(1, byCategory.Total);
        var byOther = Need(await svc.SearchAsync(ctx, null, null, null, null, "Complaint", null, false, 1, 50));
        Assert.Equal(0, byOther.Total);
        var mine = Need(await svc.SearchAsync(ctx, null, null, "me", null, null, null, false, 1, 50));
        Assert.Equal(1, mine.Total);
        var unassigned = Need(await svc.SearchAsync(ctx, null, null, "unassigned", null, null, null, false, 1, 50));
        Assert.Equal(0, unassigned.Total);
        FailCode(await svc.SearchAsync(ctx, null, null, null, "Bogus", null, null, false, 1, 50), "validation");
        var got = Need(await svc.GetAsync(ctx, ticket.TicketId));
        Assert.Equal("Wrong tooth", got.Title);

        // Permissions: support.manage gates reads/writes, support.assign gates assignment.
        var reader = ctx with { IsOwner = false, Permissions = ["cases.read", "users.read"] };
        FailCode(await svc.CreateAsync(reader, caseId,
            new TicketInput("Request", "Normal", "T", null, null, null, null)), "forbidden");
        FailCode(await svc.GetAsync(reader, ticket.TicketId), "forbidden");
        var manager = ctx with { IsOwner = false, Permissions = ["support.manage", "users.read"] };
        FailCode(await svc.AssignAsync(manager, ticket.TicketId, ctx.MembershipId), "forbidden");
        var assigner = ctx with { IsOwner = false, Permissions = ["support.manage", "support.assign", "users.read"] };
        var assigned = Need(await svc.AssignAsync(assigner, ticket.TicketId, ctx.MembershipId));
        Assert.Equal(ctx.MembershipId, assigned.OwnerMembershipId);

        // Cross-org ids are blind.
        var userB = await SignupAsync(root, mail, "deskowner3b", "deskowner3b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Desk Lab 3B");
        var ctxB = await CtxAsync(root, userB, orgB);
        FailCode(await svc.GetAsync(ctxB, ticket.TicketId), "not-found");
        FailCode(await svc.CreateAsync(ctxB, caseId,
            new TicketInput("Request", "Normal", "T", null, null, null, null)), "not-found");
        var empty = Need(await svc.SearchAsync(ctxB, null, null, null, null, null, null, false, 1, 50));
        Assert.Equal(0, empty.Total);
    }
}
