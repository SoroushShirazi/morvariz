// Batch 52: suspension-policy regression tests (isolated Test DB only; Dev untouched).
// REQ-ORG-01: suspended org blocks writes but keeps scoped reads. ProductionService,
// SupportDeskService, StudioService, TaskSavedViewService, and PortalService.PostMyNoteAsync
// had no suspension guard (unlike the 15 guarded services). These tests reproduce the
// bypass (expect Forbidden) and lock the corrected behavior.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Portal;
using DentalLab.Application.Studio;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class StabilizationRegressionTests : IClassFixture<TestDatabase>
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
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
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

    private static async Task<Guid> AcceptedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Stab Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var item = await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
            .CreateItemAsync(ctx, $"STB-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "P-STAB", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    private static byte[] BinaryStl(int facets = 1)
    {
        var bytes = new byte[84 + 50 * facets];
        BitConverter.GetBytes((uint)facets).CopyTo(bytes, 80);
        for (var i = 0; i < facets; i++)
        {
            var at = 84 + 50 * i;
            float[] values = [0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0];
            for (var v = 0; v < values.Length; v++)
                BitConverter.GetBytes(values[v]).CopyTo(bytes, at + v * 4);
        }
        return bytes;
    }

    private static async Task SuspendOrgAsync(ServiceProvider root, Guid orgId)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var o = await db.Organizations.IgnoreQueryFilters().SingleAsync(o => o.OrgId == orgId);
        o.Status = OrgStatus.Suspended;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Production_Task_And_Qc_Writes_Keeps_Reads()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "stab1", "stab1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Stab Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await AcceptedCaseAsync(root, ctx, "t1");

        await SuspendOrgAsync(root, orgId);

        using (var scope = root.CreateScope())
        {
            var prod = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var create = await prod.CreateTaskAsync(ctx, caseId,
                new TaskInput("Should be blocked", null, null, null));
            Assert.True(create.IsFailure);
            Assert.Equal("forbidden", create.Error!.Code);

            var inspect = await prod.RecordInspectionAsync(ctx, caseId, null, "Pass", null);
            Assert.True(inspect.IsFailure);
            Assert.Equal("forbidden", inspect.Error!.Code);

            // Reads preserved.
            var search = await prod.SearchTasksAsync(ctx, caseId, null, null, null);
            Assert.True(search.IsSuccess);
            var list = await prod.ListInspectionsAsync(ctx, caseId);
            Assert.True(list.IsSuccess);
        }
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Support_Studio_And_View_Writes()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "stab2", "stab2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Stab Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await AcceptedCaseAsync(root, ctx, "t2");

        Guid assetId;
        using (var scope = root.CreateScope())
        {
            var files = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            var stl = BinaryStl(2);
            using var content = new MemoryStream(stl);
            var uploaded = await files.UploadAsync(ctx, "stab.stl", "model/stl", stl.Length, content, caseId);
            Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
            assetId = uploaded.Value.AssetId;
        }

        await SuspendOrgAsync(root, orgId);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ticket = await sp.GetRequiredService<SupportDeskService>().CreateAsync(ctx, caseId,
                new TicketInput("Complaint", "Normal", "Shade mismatch", null, null, null, null));
            Assert.True(ticket.IsFailure);
            Assert.Equal("forbidden", ticket.Error!.Code);

            var measure = await sp.GetRequiredService<StudioService>().CreateAsync(ctx, caseId,
                new MeasurementInput(assetId, "Width", 0, 0, 0, 1, 0, 0, true));
            Assert.True(measure.IsFailure);
            Assert.Equal("forbidden", measure.Error!.Code);

            var view = await sp.GetRequiredService<TaskSavedViewService>().CreateAsync(ctx,
                new TaskViewInput("Blocked view", "me", "Open", false));
            Assert.True(view.IsFailure);
            Assert.Equal("forbidden", view.Error!.Code);

            // Reads preserved.
            var views = await sp.GetRequiredService<TaskSavedViewService>().ListAsync(ctx);
            Assert.True(views.IsSuccess);
        }
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Portal_Note_Writes()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "stab3o", "stab3o@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Stab Lab 3");
        var ctxOwner = await CtxAsync(root, ownerId, orgId);

        Guid clinicId;
        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var clinic = await sp.GetRequiredService<CrmService>()
                .CreateClinicAsync(ctxOwner, "Stab Portal Clinic", null, null, null, null, null, true, null);
            Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
            clinicId = clinic.Value;
            var dentist = await sp.GetRequiredService<CrmService>()
                .CreateDentistAsync(ctxOwner, clinicId, "Portal Dentist", "stabdent@lab.test", null, null);
            Assert.True(dentist.IsSuccess, dentist.Error?.ToString());

            var roles = await sp.GetRequiredService<RoleService>().ListAsync(ctxOwner);
            var dentistRole = roles.Value.Single(r => r.Name == "Dentist").RoleId;
            var ms = sp.GetRequiredService<MembershipService>();
            Assert.True((await ms.InviteAsync(ctxOwner, "stabdent@lab.test", [dentistRole], clinicId)).IsSuccess);
        }
        var token = mail.GetToken("invite", "stabdent@lab.test");
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.AcceptAsync(token, "stabdent", Pw)).IsSuccess);
        }
        var dentistUser = await SignupLookupAsync(root, "stabdent");
        MembershipContext ctxDentist;
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
            var m = await ms.FindActiveAsync(dentistUser, orgId);
            Assert.NotNull(m);
            var portalStore = scope.ServiceProvider.GetRequiredService<IDentistPortalScopeStore>();
            var portalScope = await portalStore.GetByMembershipAsync(m!.MembershipId);
            Assert.NotNull(portalScope);
            ctxDentist = new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
                await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion,
                portalScope!.ClinicId);
        }
        Assert.NotNull(ctxDentist.PortalClinicId);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var item = await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
                .CreateItemAsync(ctxOwner, "STB-P3", "Crown", "Crown", "unit", 10m, "USD", null);
            Assert.True(item.IsSuccess, item.Error?.ToString());
            var cases = sp.GetRequiredService<CaseService>();
            var created = await cases.CreateAsync(ctxOwner, clinicId, null, "P-P3", "Normal", null, null,
                [new CaseLineInput(item.Value, "21", "B1", null, 1, null)]);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            Assert.True((await cases.SubmitAsync(ctxOwner, created.Value.CaseId)).IsSuccess);
            Assert.True((await cases.AcceptAsync(ctxOwner, created.Value.CaseId)).IsSuccess);
            caseId = created.Value.CaseId;
        }

        await SuspendOrgAsync(root, orgId);

        using (var scope = root.CreateScope())
        {
            var portal = scope.ServiceProvider.GetRequiredService<PortalService>();
            var note = await portal.PostMyNoteAsync(ctxDentist, caseId, "Should be blocked", null);
            Assert.True(note.IsFailure);
            Assert.Equal("forbidden", note.Error!.Code);

            // Reads preserved.
            var notes = await portal.ListMyNotesAsync(ctxDentist, caseId);
            Assert.True(notes.IsSuccess);
        }
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Case_Note_Writes_Keeps_Reads()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "stab6", "stab6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Stab Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await AcceptedCaseAsync(root, ctx, "nt1");

        await SuspendOrgAsync(root, orgId);

        using (var scope = root.CreateScope())
        {
            var cases = scope.ServiceProvider.GetRequiredService<CaseService>();
            var note = await cases.AddNoteAsync(ctx, caseId, "Should be blocked");
            Assert.True(note.IsFailure);
            Assert.Equal("forbidden", note.Error!.Code);

            var notes = await cases.ListNotesAsync(ctx, caseId);
            Assert.True(notes.IsSuccess);
        }
    }

    private static async Task<Guid> SignupLookupAsync(ServiceProvider root, string userName)
    {
        using var scope = root.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Identity.Ports.IUserAccounts>();
        var user = await users.FindByNameAsync(userName);
        Assert.NotNull(user);
        return user!.UserId;
    }
}
