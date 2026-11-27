// Backend query excellence: server-side member search, audit actor/resource
// filters, ticket title search, invoice number search. Synthetic fixtures only.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class BackendQueryTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    public BackendQueryTests(TestDatabase database)
    {
        _ = database;
    }

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        await auth.RequestEmailConfirmationAsync(email,
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    [Fact]
    public async Task Member_Search_Filters_By_Name_And_Status()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "qown", "qown@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Query Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var members = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var all = await members.ListMembersAsync(ownerCtx, null, null, default);
            Assert.True(all.IsSuccess);
            Assert.Single(all.Value);

            var byName = await members.ListMembersAsync(ownerCtx, "QOWN", null, default);
            Assert.True(byName.IsSuccess);
            Assert.Single(byName.Value);

            var byEmail = await members.ListMembersAsync(ownerCtx, "qown@lab.test", null, default);
            Assert.Single(byEmail.Value);

            var none = await members.ListMembersAsync(ownerCtx, "zzz-no-such-person", null, default);
            Assert.Empty(none.Value);

            var suspended = await members.ListMembersAsync(ownerCtx, null, "Suspended", default);
            Assert.Empty(suspended.Value);

            var bad = await members.ListMembersAsync(ownerCtx, null, "Frozen", default);
            Assert.Equal("validation", bad.Error!.Code);

            var tooLong = await members.ListMembersAsync(ownerCtx, new string('x', 101), null, default);
            Assert.Equal("validation", tooLong.Error!.Code);
        }
    }

    [Fact]
    public async Task Audit_Filters_By_Actor_ResourceKind_And_ResourceId()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "qown2", "qown2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Query Lab 2");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        Guid memberId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var audit = sp.GetRequiredService<DentalLab.Application.Audit.IAuditReader>();
            var members = sp.GetRequiredService<MembershipService>();
            var member = await sp.GetRequiredService<IMembershipStore>().FindActiveAsync(ownerId, orgId);
            Assert.NotNull(member);
            memberId = member!.MembershipId;

            // Produce a membership-scoped audit row via an invitation.
            var memberRoleId = (await sp.GetRequiredService<RoleService>().ListAsync(ownerCtx)).Value.Single(r => r.Name == "Member").RoleId;
            Assert.True((await members.InviteAsync(ownerCtx, "qmem2@lab.test", [memberRoleId])).IsSuccess);
        }

        // Audit rows travel via the outbox relay: dispatch before asserting.
        using (var scope = root.CreateScope())
            await scope.ServiceProvider.GetRequiredService<DentalLab.Infrastructure.Processing.OutboxRelay>()
                .DispatchDueBatchAsync(default);

        using (var scope = root.CreateScope())
        {
            var audit = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Audit.IAuditReader>();
            var all = await audit.QueryAsync(orgId, null, null, null, 1, 50, default);
            Assert.True(all.Total >= 1);

            var byActor = await audit.QueryAsync(orgId, null, null, null, 1, 50, default,
                actor: memberId.ToString());
            Assert.True(byActor.Total >= 1);
            Assert.All(byActor.Items, i => Assert.Equal("membership", i.ActorKind));

            var byKind = await audit.QueryAsync(orgId, null, null, null, 1, 50, default,
                resourceKind: "invitation");
            Assert.True(byKind.Total >= 1);
            Assert.All(byKind.Items, i => Assert.Equal("invitation", i.ResourceKind));

            var byMissing = await audit.QueryAsync(orgId, null, null, null, 1, 50, default,
                resourceId: Guid.NewGuid().ToString());
            Assert.Equal(0, byMissing.Total);
        }
    }

    [Fact]
    public async Task Ticket_Search_Filters_By_Title_Substring()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "qown3", "qown3@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Query Lab 3");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var clinic = await sp.GetRequiredService<CrmService>()
                .CreateClinicAsync(ownerCtx, "Q Clinic", null, null, null, null, null, true, null);
            var item = await sp.GetRequiredService<CatalogService>()
                .CreateItemAsync(ownerCtx, "Q-1", "Crown", "Crown", "unit", 10m, "USD", null);
            var created = await sp.GetRequiredService<CaseService>().CreateAsync(ownerCtx, clinic.Value, null,
                "P-1", "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
                [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
            Assert.True(created.IsSuccess);
            var desk = sp.GetRequiredService<SupportDeskService>();
            Assert.True((await desk.CreateAsync(ownerCtx, created.Value.CaseId,
                new TicketInput("Request", "Normal", "Molar shade mismatch", null, null, null, null))).IsSuccess);
            Assert.True((await desk.CreateAsync(ownerCtx, created.Value.CaseId,
                new TicketInput("Request", "Normal", "Late delivery complaint", null, null, null, null))).IsSuccess);

            var match = await desk.SearchAsync(ownerCtx, null, null, null, null, null, null, false, 1, 50, default, "SHADE");
            Assert.True(match.IsSuccess);
            Assert.Single(match.Value.Items);

            var all = await desk.SearchAsync(ownerCtx, null, null, null, null, null, null, false, 1, 50, default, null);
            Assert.Equal(2, all.Value.Total);

            var bad = await desk.SearchAsync(ownerCtx, null, null, null, null, null, null, false, 1, 50, default, new string('x', 101));
            Assert.Equal("validation", bad.Error!.Code);
        }
    }

    [Fact]
    public async Task Invoice_Search_Filters_By_Number_Substring()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "qown4", "qown4@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Query Lab 4");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var clinic = await sp.GetRequiredService<CrmService>()
                .CreateClinicAsync(ownerCtx, "Q Clinic 4", null, null, null, null, null, true, null);
            var item = await sp.GetRequiredService<CatalogService>()
                .CreateItemAsync(ownerCtx, "Q-4", "Crown", "Crown", "unit", 10m, "USD", null);
            var created = await sp.GetRequiredService<CaseService>().CreateAsync(ownerCtx, clinic.Value, null,
                "P-1", "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
                [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
            Assert.True(created.IsSuccess);
            var cases = sp.GetRequiredService<CaseService>();
            Assert.True((await cases.SubmitAsync(ownerCtx, created.Value.CaseId)).IsSuccess);
            Assert.True((await cases.AcceptAsync(ownerCtx, created.Value.CaseId)).IsSuccess);
            var fin = sp.GetRequiredService<FinanceService>();
            var inv = await fin.CreateInvoiceAsync(ownerCtx, created.Value.CaseId, null, 0m);
            Assert.True(inv.IsSuccess, inv.Error?.ToString());

            var all = await fin.SearchAsync(ownerCtx, null, null, null, 1, 50, default, null);
            Assert.Equal(1, all.Value.Total);

            var year = DateTime.UtcNow.Year.ToString();
            var match = await fin.SearchAsync(ownerCtx, null, null, null, 1, 50, default, "INV-" + year);
            Assert.Equal(1, match.Value.Total);

            var miss = await fin.SearchAsync(ownerCtx, null, null, null, 1, 50, default, "ZZZ-NOPE");
            Assert.Equal(0, miss.Value.Total);

            var bad = await fin.SearchAsync(ownerCtx, null, null, null, 1, 50, default, new string('x', 51));
            Assert.Equal("validation", bad.Error!.Code);
        }
    }
}
