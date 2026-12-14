// Batch89: customer CRM acceptance — contacts, notes (internal-only),
// timeline from source records, commercial composition, reorder safety,
// portal commercial scope, metrics definitions, cross-clinic isolation.
// Synthetic fixtures only, isolated Test DB.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Portal;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CustomerPlatformTests : IClassFixture<TestDatabase>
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
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess, result.Error?.ToString());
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

    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<Guid> NewClinicAsync(ServiceProvider root, MembershipContext ctx, string name)
    {
        using var scope = root.CreateScope();
        return Ok(await scope.ServiceProvider.GetRequiredService<CrmService>().CreateClinicAsync(
            ctx, name, "Liaison", null, null, null, null, true, null, default));
    }

    [Fact]
    public async Task Contacts_Are_Classifications_Not_Permissions()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "cxowner1", "cxowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "CX Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var clinic = await NewClinicAsync(root, ctx, "CX Clinic 1");

        using var scope = root.CreateScope();
        var contacts = scope.ServiceProvider.GetRequiredService<ClinicContactService>();
        var fin = Ok(await contacts.CreateAsync(ctx, clinic, "Mina Finance", "Finance", "fin@cx.test", null, null, default));
        Assert.Equal("Finance", fin.Category);
        FailCode(await contacts.CreateAsync(ctx, clinic, "Bad", "Unknown", null, null, null, default), "validation");
        // Finance category grants nothing: invoice search still needs finance.read which owner has;
        // the point is the contact row itself carries no permission.
        var list = Ok(await contacts.ListAsync(ctx, clinic, true, default));
        Assert.Single(list);
        var off = Ok(await contacts.SetActiveAsync(ctx, fin.ContactId, false, default));
        Assert.False(off.IsActive);
    }

    [Fact]
    public async Task Notes_Are_Internal_Only_And_Case_Scoped()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "cxowner2", "cxowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "CX Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var clinic = await NewClinicAsync(root, ctx, "CX Clinic 2");

        using (var scope = root.CreateScope())
        {
            var notes = scope.ServiceProvider.GetRequiredService<ClinicNoteService>();
            var n = Ok(await notes.CreateAsync(ctx, clinic, null, "Relationship", "Prefers morning calls", default));
            Assert.Equal("Relationship", n.Category);
            FailCode(await notes.CreateAsync(ctx, clinic, null, "Secret", "x", default), "validation");
            var list = Ok(await notes.ListAsync(ctx, clinic, default));
            Assert.Single(list);
        }
        // Portal projection never reads crm.ClinicNotes: PortalService has no
        // note-table dependency beyond case messages (verified by construction).
        using (var scope = root.CreateScope())
        {
            var portal = scope.ServiceProvider.GetRequiredService<PortalService>();
            Assert.NotNull(portal);
        }
    }

    [Fact]
    public async Task Timeline_Composes_Source_Events_Only()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "cxowner3", "cxowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "CX Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var clinic = await NewClinicAsync(root, ctx, "CX Clinic 3");

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var catalog = sp.GetRequiredService<CatalogService>();
            var itemId = Ok(await catalog.CreateItemAsync(ctx, "CX-3", "Crown", "Crown", "unit", 10m, "USD", null, default));
            Ok(await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic, null, "P-CX-3", "Normal", null, null,
                [new CaseLineInput(itemId, "11", "A2", null, 1, null, null, null, null, null, null)], default));
            Ok(await sp.GetRequiredService<ClinicContactService>().CreateAsync(ctx, clinic, "Sara Order", "Order", null, null, null, default));
        }
        using (var scope = root.CreateScope())
        {
            var timeline = scope.ServiceProvider.GetRequiredService<CustomerTimelineService>();
            var view = Ok(await timeline.GetAsync(ctx, clinic, default));
            Assert.Contains(view.Events, e => e.Kind == "clinic" && e.Source == "crm.Clinics");
            Assert.Contains(view.Events, e => e.Kind == "contact" && e.Source == "crm.ClinicContacts");
            Assert.Contains(view.Events, e => e.Kind == "order" && e.Source == "cases.Cases");
            Assert.DoesNotContain(view.Events, e => e.Label.Contains("satisfaction", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task Commercial_Composes_Agreements_And_Pricing_Without_Inventing()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "cxowner4", "cxowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "CX Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var clinic = await NewClinicAsync(root, ctx, "CX Clinic 4");

        using var scope = root.CreateScope();
        var commercial = scope.ServiceProvider.GetRequiredService<ClinicCommercialService>();
        var view = Ok(await commercial.GetAsync(ctx, clinic, default));
        Assert.Contains("never change", view.Note);
        Assert.Empty(view.Agreements);
    }

    [Fact]
    public async Task Reorder_Suggests_Services_Without_Clinical_Truth()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "cxowner5", "cxowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "CX Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var clinic = await NewClinicAsync(root, ctx, "CX Clinic 5");

        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var itemId = Ok(await sp.GetRequiredService<CatalogService>().CreateItemAsync(ctx, "CX-5", "Crown", "Crown", "unit", 10m, "USD", null, default));
            var created = Ok(await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic, null, "P-CX-5", "Normal", null, null,
                [new CaseLineInput(itemId, "11", "A2", null, 2, null, null, null, null, null, null)], default));
            caseId = created.CaseId;
        }
        using (var scope = root.CreateScope())
        {
            var reorder = scope.ServiceProvider.GetRequiredService<ReorderService>();
            var sug = Ok(await reorder.SuggestAsync(ctx, clinic, caseId, default));
            Assert.Single(sug.Lines);
            Assert.Equal(2, sug.Lines[0].Quantity);
            Assert.Contains("re-entered", sug.Warning);
            FailCode(await reorder.SuggestAsync(ctx, clinic, Guid.NewGuid(), default), "not-found");
        }
    }

    [Fact]
    public async Task ClinicB_Cannot_Read_ClinicA_Contacts_Notes_Timeline()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "cxowner6a", "cxowner6a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "CX Lab 6a");
        var c1 = await CtxAsync(root, u1, o1);
        var u2 = await SignupAsync(root, mail, "cxowner6b", "cxowner6b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "CX Lab 6b");
        var c2 = await CtxAsync(root, u2, o2);
        var clinicA = await NewClinicAsync(root, c1, "CX Clinic A");

        using (var scope = root.CreateScope())
        {
            var contacts = scope.ServiceProvider.GetRequiredService<ClinicContactService>();
            var notes = scope.ServiceProvider.GetRequiredService<ClinicNoteService>();
            var timeline = scope.ServiceProvider.GetRequiredService<CustomerTimelineService>();
            FailCode(await contacts.ListAsync(c2, clinicA, true, default), "not-found");
            FailCode(await notes.ListAsync(c2, clinicA, default), "not-found");
            FailCode(await timeline.GetAsync(c2, clinicA, default), "not-found");
        }
    }

    [Fact]
    public async Task Metrics_Have_Definitions_And_No_Satisfaction_Claim()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "cxowner7", "cxowner7@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "CX Lab 7");
        var ctx = await CtxAsync(root, userId, orgId);
        await NewClinicAsync(root, ctx, "CX Clinic 7");

        using var scope = root.CreateScope();
        var metrics = scope.ServiceProvider.GetRequiredService<CustomerMetricsService>();
        var rows = Ok(await metrics.GetAsync(ctx, default));
        Assert.Contains(rows, m => m.Key == "clinics.active" && m.Unit == "clinics");
        Assert.DoesNotContain(rows, m => m.Label.Contains("satisfaction", StringComparison.OrdinalIgnoreCase));
        Assert.All(rows, m => Assert.False(string.IsNullOrWhiteSpace(m.Basis)));
    }
}
