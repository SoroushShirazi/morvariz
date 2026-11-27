// MP16 acceptance: exact-version comparison, file/structure/geometry, reuse,
// unit limitations, version-chain and tenant isolation.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Comparison;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Reviews;
using DentalLab.Application.Studio;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ModelComparisonTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, $"{user}@lab.test", Pw);
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync($"{user}@lab.test",
            (id, token) => mail.SendEmailConfirmAsync($"{user}@lab.test", id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", $"{user}@lab.test"))).IsSuccess);
        return created.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        return new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            true, await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static string Quad(double z) => $"""
        solid quad
        facet normal 0 0 1
        outer loop
        vertex 0 0 {z}
        vertex 10 0 {z}
        vertex 10 10 {z}
        endloop
        endfacet
        facet normal 0 0 1
        outer loop
        vertex 0 0 {z}
        vertex 10 10 {z}
        vertex 0 10 {z}
        endloop
        endfacet
        endsolid quad
        """;

    private static async Task<(Guid OrgId, Guid CaseId, Guid V1, Guid V2, MembershipContext Ctx)>
        SeedAsync(ServiceProvider root, string tag)
    {
        var userId = await SignupAsync(root, root.GetRequiredService<TestMailBox>(), tag);
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var orgId = (await sp.GetRequiredService<OrganizationService>().CreateAsync(userId, $"Cmp {tag}", "UTC")).Value;
        var ctx = await CtxAsync(root, userId, orgId);
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Cmp Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"CMP-{tag}", "Crown", "Crown", "unit", 10m, "USD", null);
        var kase = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null,
            $"CMP-{tag}", "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(kase.IsSuccess, kase.Error?.ToString());

        async Task<Guid> Upload(string name, string text, Guid? supersedes)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(text);
            using var stream = new MemoryStream(bytes);
            var result = await sp.GetRequiredService<DigitalAssetService>().UploadAsync(
                ctx, name, "model/stl", bytes.Length, stream, kase.Value.CaseId, default, supersedes);
            Assert.True(result.IsSuccess, result.Error?.ToString());
            return result.Value.AssetId;
        }

        var v1 = await Upload("v1.stl", Quad(0), null);
        var v2 = await Upload("v2.stl", Quad(2), v1);
        return (orgId, kase.Value.CaseId, v1, v2, ctx);
    }

    [Fact]
    public async Task File_structure_and_geometry_are_compared_with_exact_sources_and_reused()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a1");
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ModelComparisonService>();
        var result = await svc.RunAsync(seed.Ctx, seed.V2, seed.V1);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        var d = result.Value;
        Assert.Equal("Completed", d.Status);
        Assert.Equal("direct-raw-coordinates", d.Compatibility);
        Assert.NotNull(d.File);
        Assert.False(d.File!.SameBinary);
        Assert.Equal("2", d.Structure!.Rows.Single(r => r.Code == "triangles").ReferenceValue);
        Assert.NotNull(d.Geometry);
        Assert.True(d.Geometry!.Available);
        Assert.Equal(2d, d.Geometry.SymmetricMax!.Value, 6);
        Assert.Equal("coordinate units", d.Geometry.UnitLabel);
        Assert.Equal("none", d.Geometry.Alignment);
        Assert.Contains(d.Findings, f => f.Code == "compatibility.no-registration");
        Assert.Contains(d.Geometry.Heatmap, h => Math.Abs(h.Distance - 2) < 1e-6);
        Assert.Equal(1, d.ReferenceVersion);
        Assert.Equal(2, d.TargetVersion);

        var again = await svc.RunAsync(seed.Ctx, seed.V2, seed.V1);
        Assert.True(again.IsSuccess);
        Assert.Equal(d.ComparisonId, again.Value.ComparisonId);

        var workspace = await svc.GetWorkspaceAsync(seed.Ctx, seed.V2);
        Assert.Contains(workspace.Value.History, h => h.ComparisonId == d.ComparisonId);
        Assert.Equal(seed.V1, workspace.Value.DefaultReferenceAssetId);
    }

    [Fact]
    public async Task Workspace_exposes_structured_revision_fields_and_review_context()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a10");
        using var scope = root.CreateScope();
        var designs = scope.ServiceProvider.GetRequiredService<RestorationDesignService>();
        var brief1 = await designs.SaveBriefAsync(seed.Ctx, seed.CaseId,
            new DesignBriefInput("Objective A", "Constraint A", null, seed.V1, null));
        Assert.True(brief1.IsSuccess, brief1.Error?.ToString());
        var rev1 = await designs.CreateRevisionAsync(seed.Ctx, seed.CaseId,
            new DesignRevisionInput("First revision", seed.V1));
        Assert.True(rev1.IsSuccess, rev1.Error?.ToString());

        var brief2 = await designs.SaveBriefAsync(seed.Ctx, seed.CaseId,
            new DesignBriefInput("Objective B", "Constraint B", "Handoff B", seed.V2, brief1.Value.RowVersion));
        Assert.True(brief2.IsSuccess, brief2.Error?.ToString());
        var rev2 = await designs.CreateRevisionAsync(seed.Ctx, seed.CaseId,
            new DesignRevisionInput("Second revision", seed.V2));
        Assert.True(rev2.IsSuccess, rev2.Error?.ToString());

        var reviews = scope.ServiceProvider.GetRequiredService<ReviewService>();
        var session = await reviews.CreateSessionAsync(seed.Ctx, seed.CaseId,
            new CreateReviewSessionInput(seed.V2, "Review revision 2", "Scope", rev2.Value.RevisionId, null));
        Assert.True(session.IsSuccess, session.Error?.ToString());

        var workspace = await scope.ServiceProvider.GetRequiredService<ModelComparisonService>()
            .GetWorkspaceAsync(seed.Ctx, seed.V2);
        Assert.True(workspace.IsSuccess, workspace.Error?.ToString());
        var revisions = workspace.Value.Revisions.OrderBy(r => r.RevisionNumber).ToList();
        Assert.Equal(2, revisions.Count);
        Assert.Equal("Objective A", revisions[0].Objective);
        Assert.Equal("Constraint A", revisions[0].Constraints);
        Assert.Equal("Objective B", revisions[1].Objective);
        Assert.Equal("Constraint B", revisions[1].Constraints);
        Assert.Equal("Handoff B", revisions[1].HandoffNotes);
        Assert.Equal(seed.V2, revisions[1].SourceAssetId);
        Assert.Equal(session.Value.SessionId, revisions[1].ReviewSessionId);
        Assert.Equal("Open", revisions[1].ReviewStatus);
        Assert.Equal("Review revision 2", revisions[1].ReviewTitle);
    }

    [Fact]
    public async Task Mixed_unit_declarations_limit_geometry_and_remain_traceable()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a2");
        using var scope = root.CreateScope();
        var declared = await scope.ServiceProvider.GetRequiredService<PrecisionMeasurementService>()
            .DeclareUnitAsync(seed.Ctx, seed.CaseId, seed.V2, "mm", null);
        Assert.True(declared.IsSuccess, declared.Error?.ToString());

        var result = await scope.ServiceProvider.GetRequiredService<ModelComparisonService>()
            .RunAsync(seed.Ctx, seed.V2, seed.V1);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        Assert.Equal("CompletedWithLimitations", result.Value.Status);
        Assert.Equal("unit-mismatch", result.Value.Compatibility);
        Assert.False(result.Value.Geometry!.Available);
        Assert.Contains("different unit contexts", result.Value.Geometry.UnavailableReason);
        Assert.Contains(result.Value.Findings, f => f.Code == "compatibility.unit-mismatch");
        Assert.NotNull(result.Value.Structure);
    }

    [Fact]
    public async Task Unsupported_format_is_incompatible_with_file_evidence_only()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a3");
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var bytes = System.Text.Encoding.UTF8.GetBytes("not a mesh");
        using var stream = new MemoryStream(bytes);
        var textAsset = await sp.GetRequiredService<DigitalAssetService>().UploadAsync(
            seed.Ctx, "notes.txt", "text/plain", bytes.Length, stream, seed.CaseId, default, seed.V2);
        Assert.True(textAsset.IsSuccess);
        var result = await sp.GetRequiredService<ModelComparisonService>()
            .RunAsync(seed.Ctx, textAsset.Value.AssetId, seed.V2);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        Assert.Equal("Incompatible", result.Value.Status);
        Assert.Equal("unsupported", result.Value.Compatibility);
        Assert.NotNull(result.Value.File);
        Assert.Null(result.Value.Structure);
        Assert.False(result.Value.Geometry!.Available);
        Assert.Equal("unsupported-format", result.Value.ErrorCode);
    }

    [Fact]
    public async Task Different_chains_and_cross_org_are_rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var a = await SeedAsync(root, "a4");
        var b = await SeedAsync(root, "a5");
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ModelComparisonService>();
        Assert.Equal("not-found", (await svc.RunAsync(a.Ctx, a.V2, b.V1)).Error!.Code);
        Assert.Equal("not-found", (await svc.GetWorkspaceAsync(b.Ctx, a.V2)).Error!.Code);
        var readOnly = a.Ctx with { IsOwner = false, Permissions = ["assets.read"] };
        Assert.Equal("forbidden", (await svc.RunAsync(readOnly, a.V2, a.V1)).Error!.Code);
    }
}
