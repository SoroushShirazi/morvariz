// MP13 acceptance: design workspace composition, persisted brief, immutable spec
// revisions, tooth-scoped observations, tenant isolation, permissions, suspension,
// and optimistic concurrency. Focused vs shared DP: each act uses a fresh scope.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class RestorationDesignTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static readonly byte[] PngBytes =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    ];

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

    private static async Task<Guid> CreateCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Design Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"RDN-{suffix}", "Zirconia Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx,
            clinic.Value, null, "P-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return created.Value.CaseId;
    }

    private static async Task<Guid> UploadAsync(ServiceProvider root, MembershipContext ctx, Guid caseId)
    {
        using var scope = root.CreateScope();
        using var content = new MemoryStream(PngBytes);
        var uploaded = await scope.ServiceProvider.GetRequiredService<DigitalAssetService>()
            .UploadAsync(ctx, "design.png", "image/png", PngBytes.Length, content, caseId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        return uploaded.Value.AssetId;
    }

    [Fact]
    public async Task Workspace_Composes_Case_Lines_Assets_And_Empty_Design_Honestly()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "rdn1", "rdn1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Restoration Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "a");
        var assetId = await UploadAsync(root, ctx, caseId);

        using var scope = root.CreateScope();
        var ws = (await scope.ServiceProvider.GetRequiredService<RestorationDesignService>()
            .GetWorkspaceAsync(ctx, caseId)).Value;

        Assert.Equal("Draft", ws.CaseStatus);
        Assert.Single(ws.Lines);
        Assert.Equal("11", ws.Lines[0].Tooth);
        Assert.Equal("Zirconia Crown", ws.Lines[0].CatalogName);
        Assert.Equal("A2", ws.Lines[0].Shade);
        Assert.Equal("Zirconia", ws.Lines[0].Material);
        Assert.Single(ws.Assets);
        Assert.Equal(assetId, ws.Assets[0].AssetId);
        Assert.Null(ws.Design);
        Assert.Empty(ws.Revisions);
        Assert.Empty(ws.Annotations);
        Assert.Empty(ws.Approvals);
        Assert.Empty(ws.Handoffs);
        Assert.True(ws.CanEdit);
        Assert.True(ws.CanReview);
    }

    [Fact]
    public async Task Brief_Persists_Revisions_Snapshot_History_And_Concurrency_Is_Enforced()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "rdn2", "rdn2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Restoration Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "b");
        var assetId = await UploadAsync(root, ctx, caseId);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<RestorationDesignService>();
            var saved = await svc.SaveBriefAsync(ctx, caseId,
                new DesignBriefInput("Full contour zirconia.", "Keep distal contact light.", "Check occlusion.", assetId, null));
            Assert.True(saved.IsSuccess, saved.Error?.ToString());
            Assert.Equal(1, saved.Value.SourceAssetVersion);
        }

        string v1;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<RestorationDesignService>();
            var ws = (await svc.GetWorkspaceAsync(ctx, caseId)).Value;
            Assert.NotNull(ws.Design);
            Assert.Equal("Full contour zirconia.", ws.Design!.Objective);
            v1 = ws.Design.RowVersion;

            var revision = await svc.CreateRevisionAsync(ctx, caseId,
                new DesignRevisionInput("Initial design brief approved for review.", null));
            Assert.True(revision.IsSuccess, revision.Error?.ToString());
            Assert.Equal(1, revision.Value.RevisionNumber);
            Assert.Equal("Full contour zirconia.", revision.Value.Objective);
        }

        // Update moves the row; the stale token must be rejected.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<RestorationDesignService>();
            var updated = await svc.SaveBriefAsync(ctx, caseId,
                new DesignBriefInput("Full contour zirconia.", "Open mesial contact slightly.", "Check occlusion.", null, v1));
            Assert.True(updated.IsSuccess, updated.Error?.ToString());
            Assert.Null(updated.Value.SourceAssetId);

            var stale = await svc.SaveBriefAsync(ctx, caseId,
                new DesignBriefInput("Stale overwrite.", null, null, null, v1));
            Assert.True(stale.IsFailure);
            Assert.Equal("conflict", stale.Error!.Code);
        }

        // Revision 1 keeps its snapshot even after the brief changes.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<RestorationDesignService>();
            var ws = (await svc.GetWorkspaceAsync(ctx, caseId)).Value;
            Assert.Single(ws.Revisions);
            Assert.Equal("Full contour zirconia.", ws.Revisions[0].Objective);
            Assert.Equal("Keep distal contact light.", ws.Revisions[0].Constraints);
            Assert.Equal("Open mesial contact slightly.", ws.Design!.Constraints);
        }
    }

    [Fact]
    public async Task Observations_Are_Tooth_Scoped_Validated_And_Read_Back()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "rdn3", "rdn3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Restoration Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "c");
        var assetId = await UploadAsync(root, ctx, caseId);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignRevisionService>();
            var ok = await svc.CreateAsync(ctx, caseId, assetId, "Check mesial contact on 11.", "11");
            Assert.True(ok.IsSuccess, ok.Error?.ToString());
            Assert.Equal("11", ok.Value.Tooth);

            var bad = await svc.CreateAsync(ctx, caseId, assetId, "Bad tooth.", "99");
            Assert.True(bad.IsFailure);
            Assert.Equal("validation", bad.Error!.Code);
        }

        using (var scope = root.CreateScope())
        {
            var ws = (await scope.ServiceProvider.GetRequiredService<RestorationDesignService>()
                .GetWorkspaceAsync(ctx, caseId)).Value;
            var observation = Assert.Single(ws.Annotations);
            Assert.Equal("11", observation.Tooth);
            Assert.Equal(1, observation.AssetVersion);
            Assert.Equal("Open", observation.Status);
        }
    }

    [Fact]
    public async Task Foreign_Org_Is_Blind_And_Read_Only_Membership_Cannot_Edit()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "rdna", "rdna@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Restoration Lab A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var caseA = await CreateCaseAsync(root, ctxA, "d");

        var userB = await SignupAsync(root, mail, "rdnb", "rdnb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Restoration Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<RestorationDesignService>();
            var foreign = await svc.GetWorkspaceAsync(ctxB, caseA);
            Assert.True(foreign.IsFailure);
            Assert.Equal("not-found", foreign.Error!.Code);

            var readOnly = ctxA with { IsOwner = false, Permissions = ["cases.read"] };
            var denied = await svc.SaveBriefAsync(readOnly, caseA,
                new DesignBriefInput("Should not save.", null, null, null, null));
            Assert.True(denied.IsFailure);
            Assert.Equal("forbidden", denied.Error!.Code);
        }
    }

    [Fact]
    public async Task Suspended_Organization_Cannot_Save_Design()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "rdns", "rdns@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Restoration Suspended");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "e");

        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DentalLab.Infrastructure.Persistence.OperationsDbContext>();
            var org = await db.Organizations.IgnoreQueryFilters().SingleAsync(o => o.OrgId == orgId);
            org.Status = OrgStatus.Suspended;
            await db.SaveChangesAsync();
        }

        using (var scope = root.CreateScope())
        {
            var blocked = await scope.ServiceProvider.GetRequiredService<RestorationDesignService>()
                .SaveBriefAsync(ctx, caseId, new DesignBriefInput("Blocked", null, null, null, null));
            Assert.True(blocked.IsFailure);
            Assert.Equal("forbidden", blocked.Error!.Code);
        }
    }
}
