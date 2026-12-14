// Interactive case presentation: real service composition and audience isolation.
// Isolated Test DB, synthetic fixtures only.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Portal;
using DentalLab.Application.Quality;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CasePresentationTests : IClassFixture<TestDatabase>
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
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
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

    private static byte[] BinaryStl()
    {
        var bytes = new byte[84 + 50];
        BitConverter.GetBytes((uint)1).CopyTo(bytes, 80);
        float[] values = [0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0];
        for (var v = 0; v < values.Length; v++)
            BitConverter.GetBytes(values[v]).CopyTo(bytes, 84 + v * 4);
        return bytes;
    }

    private sealed record Seed(
        MembershipContext Ctx, MembershipContext ClinicCtx, Guid OrgId, Guid ClinicId,
        Guid CaseId, Guid TaskId, Guid AssetId, Guid InspectionId);

    private static async Task<Seed> SeedAsync(ServiceProvider root, MembershipContext ctx, string tag)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinicA = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Presentation Clinic {tag}", null, null, null, null, null, true, null);
        var clinicB = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Other Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"CP-{tag}", "Zirconia Crown", "Crown", "unit", 10m, "USD", null);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinicA.Value, null, $"CP-{tag}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), "Full contour zirconia",
            [new CaseLineInput(item.Value, "16", "A2", "Zirconia", 1, "lingual contact")]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);

        var production = sp.GetRequiredService<ProductionService>();
        var task = await production.CreateTaskAsync(ctx, created.Value.CaseId,
            new TaskInput("Mill zirconia crown", "margin", ctx.MembershipId, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2))));
        Assert.True(task.IsSuccess, task.Error?.ToString());

        var stl = BinaryStl();
        using var content = new MemoryStream(stl);
        var asset = await sp.GetRequiredService<DigitalAssetService>()
            .UploadAsync(ctx, "crown.stl", "model/stl", stl.Length, content, created.Value.CaseId);
        Assert.True(asset.IsSuccess, asset.Error?.ToString());
        // Feature 37: lab files surface to the clinic only after explicit sharing.
        var shared = await sp.GetRequiredService<DigitalAssetService>()
            .SetPortalVisibilityAsync(ctx, created.Value.CaseId, asset.Value.AssetId, visible: true);
        Assert.True(shared.IsSuccess, shared.Error?.ToString());
        var handoff = await sp.GetRequiredService<DesignHandoffService>()
            .CreateAsync(ctx, created.Value.CaseId, asset.Value.AssetId, asset.Value.Version,
                task.Value.TaskId, null, "CAM input");
        Assert.True(handoff.IsSuccess, handoff.Error?.ToString());

        var manufacturing = sp.GetRequiredService<ManufacturingService>();
        var op = await manufacturing.CreateAsync(ctx, created.Value.CaseId, task.Value.TaskId, "Mill", null);
        Assert.True(op.IsSuccess, op.Error?.ToString());
        Assert.True((await manufacturing.CompleteAsync(ctx, created.Value.CaseId, task.Value.TaskId,
            op.Value.OperationId, "margin checked", null)).IsSuccess);

        var inspection = await production.RecordInspectionAsync(
            ctx, created.Value.CaseId, task.Value.TaskId, "Fail", "margin chip");
        Assert.True(inspection.IsSuccess, inspection.Error?.ToString());
        var hold = await sp.GetRequiredService<QualityHoldService>()
            .CreateAsync(ctx, "Case", created.Value.CaseId, "awaiting shade confirmation");
        Assert.True(hold.IsSuccess, hold.Error?.ToString());

        var inv = sp.GetRequiredService<InventoryService>();
        var stock = await inv.CreateItemAsync(ctx, $"ZR-{tag}", "Zirconia Disc", null, "Ceramic", "pc", null, null);
        var loc = await inv.CreateLocationAsync(ctx, "Main Shelf");
        var expiry = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(6));
        Assert.True((await inv.ReceiveAsync(ctx, stock.Value.ItemId, loc.Value.LocationId, 10m, "pc",
            $"LOT-{tag}", null, null, null, null, expiry)).IsSuccess);
        var res = await inv.ReserveAsync(ctx, stock.Value.ItemId, loc.Value.LocationId, 1m,
            created.Value.CaseId, task.Value.TaskId, null, "crown", $"LOT-{tag}", expiry);
        Assert.True(res.IsSuccess, res.Error?.ToString());
        Assert.True((await inv.ConsumeAsync(ctx, res.Value.ReservationId, 1m, "crown", false, null)).IsSuccess);

        var clinicCtx = new MembershipContext(ctx.UserId, ctx.MembershipId, ctx.OrgId, null,
            false, ["portal.read"], ctx.TokenVersion, clinicA.Value);
        var note = await sp.GetRequiredService<PortalService>().PostMyNoteAsync(
            clinicCtx, created.Value.CaseId, "Please confirm the shade before sintering.", null);
        Assert.True(note.IsSuccess, note.Error?.ToString());

        return new Seed(ctx, clinicCtx, ctx.OrgId, clinicA.Value, created.Value.CaseId,
            task.Value.TaskId, asset.Value.AssetId, inspection.Value.InspectionId);
    }

    [Fact]
    public async Task Internal_Presentation_Composes_Real_Authorized_Sections()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "cp1", "cp1@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Presentation Lab 1");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var seed = await SeedAsync(root, ctx, "A");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CasePresentationService>();
        var result = await svc.GetInternalAsync(ctx, seed.CaseId);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        var p = result.Value;
        Assert.Equal("internal", p.Audience);
        Assert.Equal(seed.CaseId, p.CaseId);
        Assert.NotNull(p.Chart);
        Assert.Single(p.Lines);
        Assert.Equal("16", p.Lines[0].Tooth);
        Assert.Equal("Zirconia Crown", p.Lines[0].CatalogName);
        Assert.Equal("lingual contact", p.Lines[0].Notes);
        Assert.Single(p.Assets);
        Assert.StartsWith("/files/", p.Assets[0].ContentPath);
        Assert.NotNull(p.Design);
        Assert.Equal(p.Assets[0].AssetId, p.Design!.ActiveHandoff!.AssetId);
        Assert.NotNull(p.Production);
        Assert.Single(p.Production!);
        Assert.Single(p.Production![0].Operations);
        Assert.Equal("Mill", p.Production[0].Operations[0].Type);
        Assert.NotNull(p.Quality);
        Assert.Single(p.Quality!.Inspections);
        Assert.Single(p.Quality.Holds);
        Assert.NotNull(p.Materials);
        Assert.NotEmpty(p.Materials!);
        Assert.NotEmpty(p.Timeline);
        Assert.Null(p.Messages);
        Assert.True(p.Permissions.CanDownloadAssets);
        Assert.True(p.Permissions.CanOpenStudio);
        Assert.False(p.Permissions.CanComment);
        Assert.Empty(p.Unavailable);
    }

    [Fact]
    public async Task Clinic_Presentation_Omits_Internal_Sections_And_Uses_Portal_Asset_Delivery()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "cp2", "cp2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Presentation Lab 2");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var seed = await SeedAsync(root, ctx, "B");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CasePresentationService>();
        var result = await svc.GetClinicAsync(seed.ClinicCtx, seed.CaseId);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        var p = result.Value;
        Assert.Equal("clinic", p.Audience);
        Assert.Null(p.Production);
        Assert.Null(p.Quality);
        Assert.Null(p.Materials);
        Assert.Null(p.Objective);
        Assert.NotNull(p.Messages);
        Assert.Single(p.Messages!);
        Assert.Equal("Please confirm the shade before sintering.", p.Messages![0].Body);
        Assert.True(p.Messages[0].IsMine);
        Assert.Single(p.Assets);
        Assert.StartsWith($"/portal/cases/{seed.CaseId}/files/", p.Assets[0].ContentPath);
        Assert.Null(p.Assets[0].Sha256);
        Assert.Null(p.Assets[0].Version);
        Assert.All(p.Lines, l => Assert.Null(l.Notes));
        Assert.Empty(p.Chart.Assets);
        Assert.NotNull(p.Design);
        Assert.Empty(p.Design!.Approvals);
        Assert.Empty(p.Design.Revisions);
        Assert.Single(p.Design.Handoffs);
        Assert.False(p.Permissions.CanOpenStudio);
        Assert.True(p.Permissions.CanComment);
        Assert.Contains("production", p.Unavailable);
        Assert.Contains("quality", p.Unavailable);
        Assert.Contains("materials", p.Unavailable);
    }

    [Fact]
    public async Task Presentation_Denies_Unauthorized_Wrong_Clinic_And_Cross_Org_Access()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerA = await SignupAsync(root, mail, "cp3a", "cp3a@lab.test");
        var orgA = await CreateOrgAsync(root, ownerA, "Presentation Lab A");
        var ctxA = await CtxAsync(root, ownerA, orgA);
        var seedA = await SeedAsync(root, ctxA, "C");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CasePresentationService>();

        var noRead = new MembershipContext(ctxA.UserId, ctxA.MembershipId, ctxA.OrgId, null,
            false, ["tasks.read"], ctxA.TokenVersion);
        var forbidden = await svc.GetInternalAsync(noRead, seedA.CaseId);
        Assert.False(forbidden.IsSuccess);
        Assert.Equal("forbidden", forbidden.Error!.Code);

        var noPortal = new MembershipContext(ctxA.UserId, ctxA.MembershipId, ctxA.OrgId, null,
            false, [], ctxA.TokenVersion);
        var noPortalResult = await svc.GetClinicAsync(noPortal, seedA.CaseId);
        Assert.False(noPortalResult.IsSuccess);
        Assert.Equal("forbidden", noPortalResult.Error!.Code);

        // A portal membership scoped to another clinic is a blind 404.
        var wrongClinic = new MembershipContext(ctxA.UserId, ctxA.MembershipId, ctxA.OrgId, null,
            false, ["portal.read"], ctxA.TokenVersion, Guid.NewGuid());
        var wrong = await svc.GetClinicAsync(wrongClinic, seedA.CaseId);
        Assert.False(wrong.IsSuccess);
        Assert.Equal("not-found", wrong.Error!.Code);

        var ownerB = await SignupAsync(root, mail, "cp3b", "cp3b@lab.test");
        var orgB = await CreateOrgAsync(root, ownerB, "Presentation Lab B");
        var ctxB = await CtxAsync(root, ownerB, orgB);
        var crossOrg = await svc.GetInternalAsync(ctxB, seedA.CaseId);
        Assert.False(crossOrg.IsSuccess);
        Assert.Equal("not-found", crossOrg.Error!.Code);

        var crossOrgClinic = new MembershipContext(ctxB.UserId, ctxB.MembershipId, ctxB.OrgId, null,
            false, ["portal.read"], ctxB.TokenVersion, seedA.ClinicId);
        var crossClinic = await svc.GetClinicAsync(crossOrgClinic, seedA.CaseId);
        Assert.False(crossClinic.IsSuccess);
        Assert.Equal("not-found", crossClinic.Error!.Code);
    }

    [Fact]
    public async Task Internal_Permission_Scope_Removes_Optional_Sections()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "cp4", "cp4@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Presentation Lab 4");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var seed = await SeedAsync(root, ctx, "D");

        var limited = new MembershipContext(ctx.UserId, ctx.MembershipId, ctx.OrgId, null,
            false, ["cases.read"], ctx.TokenVersion);
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CasePresentationService>();
        var result = await svc.GetInternalAsync(limited, seed.CaseId);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        var p = result.Value;
        Assert.Empty(p.Assets);
        Assert.Null(p.Production);
        Assert.Null(p.Quality);
        Assert.Null(p.Materials);
        Assert.Contains("assets", p.Unavailable);
        Assert.Contains("production", p.Unavailable);
        Assert.Contains("quality", p.Unavailable);
        Assert.Contains("materials", p.Unavailable);
        Assert.Contains("designHandoffs", p.Unavailable);
        Assert.NotNull(p.Chart);
    }
}
