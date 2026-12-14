// MP14 acceptance: real parser + persistence + authorization. Uses synthetic
// binary STL fixtures only; assertions come from the implemented algorithms.

using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Mesh;
using DentalLab.Domain.Files;
using DentalLab.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class MeshIntelligenceTests : IClassFixture<TestDatabase>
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

    private static async Task<Guid> UploadAsync(
        ServiceProvider root, MembershipContext ctx, byte[] bytes,
        string name = "mesh.stl", string contentType = "model/stl", Guid? supersedes = null)
    {
        using var scope = root.CreateScope();
        using var stream = new MemoryStream(bytes);
        var uploaded = await scope.ServiceProvider.GetRequiredService<DigitalAssetService>()
            .UploadAsync(ctx, name, contentType, bytes.Length, stream, null, default, supersedes);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        return uploaded.Value.AssetId;
    }

    private static byte[] Stl(float offset)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(new byte[80]);
        writer.Write(1u);
        writer.Write(0f); writer.Write(0f); writer.Write(1f);
        writer.Write(0f + offset); writer.Write(0f); writer.Write(0f);
        writer.Write(1f + offset); writer.Write(0f); writer.Write(0f);
        writer.Write(0f + offset); writer.Write(1f); writer.Write(0f);
        writer.Write((ushort)0);
        writer.Flush();
        return stream.ToArray();
    }

    private static byte[] StlWithDegenerate()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(new byte[80]);
        writer.Write(2u);
        writer.Write(0f); writer.Write(0f); writer.Write(1f);
        writer.Write(0f); writer.Write(0f); writer.Write(0f);
        writer.Write(1f); writer.Write(0f); writer.Write(0f);
        writer.Write(0f); writer.Write(1f); writer.Write(0f);
        writer.Write((ushort)0);
        writer.Write(0f); writer.Write(0f); writer.Write(0f);
        writer.Write(0f); writer.Write(0f); writer.Write(0f);
        writer.Write(0f); writer.Write(0f); writer.Write(0f);
        writer.Write(0f); writer.Write(1f); writer.Write(0f);
        writer.Write((ushort)0);
        writer.Flush();
        return stream.ToArray();
    }

    [Fact]
    public async Task Analysis_Persists_Metrics_Checks_And_Reuses_Exact_Version()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "msh1", "msh1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Mesh Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var assetId = await UploadAsync(root, ctx, Stl(0));

        Guid firstId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<MeshAnalysisService>();
            var result = await svc.RunAsync(ctx, assetId);
            Assert.True(result.IsSuccess, result.Error?.ToString());
            var value = result.Value;
            Assert.Equal(MeshAnalysisStatuses.Completed, value.Status);
            Assert.Equal("STL (binary)", value.Format);
            Assert.NotNull(value.Metrics);
            Assert.Equal(1, value.Metrics!.TriangleCount);
            Assert.Equal(3, value.Metrics.BoundaryEdgeCount);
            Assert.False(value.Metrics.UnitsKnown);
            Assert.Equal("coordinate units", value.Metrics.UnitLabel);
            Assert.Contains(value.Checks, c => c.Code == "geometry.self-intersection" && c.Status == MeshCheckStatus.Unsupported);
            Assert.Contains(value.Checks, c => c.Code == "geometry.volume" && c.Status == MeshCheckStatus.Unsupported);
            firstId = value.AnalysisId;
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<MeshAnalysisService>();
            var again = await svc.RunAsync(ctx, assetId);
            Assert.True(again.IsSuccess);
            Assert.Equal(firstId, again.Value.AnalysisId); // exact version + analyzer + hash reuse
            var history = await svc.GetHistoryAsync(ctx, assetId);
            Assert.True(history.IsSuccess);
            Assert.Single(history.Value.Items);
            Assert.False(history.Value.Items[0].Stale);
        }
    }

    [Fact]
    public async Task Human_Review_Preserves_The_Algorithm_Finding()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "msh2", "msh2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Mesh Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var assetId = await UploadAsync(root, ctx, Stl(0));

        Guid analysisId, findingId;
        string original;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<MeshAnalysisService>();
            var value = (await svc.RunAsync(ctx, assetId)).Value;
            var finding = value.Findings.Single(f => f.Code == "topology.boundary-edges");
            analysisId = value.AnalysisId;
            findingId = finding.FindingId;
            original = finding.Severity;
            var reviewed = await svc.ReviewFindingAsync(ctx, assetId, analysisId, findingId,
                MeshFindingDispositions.Acknowledged, "Open scan boundary is intentional.");
            Assert.True(reviewed.IsSuccess, reviewed.Error?.ToString());
            Assert.Equal(MeshFindingDispositions.Acknowledged, reviewed.Value.Disposition);
        }

        using (var scope = root.CreateScope())
        {
            var detail = await scope.ServiceProvider.GetRequiredService<MeshAnalysisService>()
                .GetAsync(ctx, assetId, analysisId);
            Assert.True(detail.IsSuccess);
            var finding = detail.Value.Findings.Single(f => f.FindingId == findingId);
            Assert.Equal(original, finding.Severity);
            Assert.Equal(MeshFindingDispositions.Acknowledged, finding.Disposition);
            Assert.Equal("Open scan boundary is intentional.", finding.ReviewNote);
        }
    }

    [Fact]
    public async Task Unsupported_Format_Is_Recorded_Without_Fake_Metrics()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "msh3", "msh3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Mesh Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var assetId = await UploadAsync(root, ctx,
            System.Text.Encoding.UTF8.GetBytes("this is not a mesh"), "notes.txt", "text/plain");

        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<MeshAnalysisService>().RunAsync(ctx, assetId);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        Assert.Equal(MeshAnalysisStatuses.Unsupported, result.Value.Status);
        Assert.Null(result.Value.Metrics);
        Assert.Contains(result.Value.Checks, c => c.Code == "format.supported" && c.Status == MeshCheckStatus.Unsupported);
        Assert.Empty(result.Value.Findings);
    }

    [Fact]
    public async Task Cross_Org_And_Read_Only_Are_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "msha", "msha@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Mesh Lab A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var assetA = await UploadAsync(root, ctxA, Stl(0));

        var userB = await SignupAsync(root, mail, "mshb", "mshb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Mesh Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<MeshAnalysisService>();
            Assert.Equal("not-found", (await svc.RunAsync(ctxB, assetA)).Error!.Code);
            Assert.Equal("not-found", (await svc.GetHistoryAsync(ctxB, assetA)).Error!.Code);
            var readOnly = ctxA with { IsOwner = false, Permissions = ["assets.read"] };
            Assert.Equal("forbidden", (await svc.RunAsync(readOnly, assetA)).Error!.Code);
        }
    }

    [Fact]
    public async Task New_Successor_Version_Marks_Old_Analysis_Stale()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "msh4", "msh4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Mesh Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var v1 = await UploadAsync(root, ctx, Stl(0), "v1.stl");
        Guid analysisId;
        using (var scope = root.CreateScope())
        {
            var value = (await scope.ServiceProvider.GetRequiredService<MeshAnalysisService>()
                .RunAsync(ctx, v1)).Value;
            analysisId = value.AnalysisId;
            Assert.False(value.Stale);
        }
        var v2 = await UploadAsync(root, ctx, Stl(3), "v2.stl", supersedes: v1);
        Assert.NotEqual(v1, v2);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<MeshAnalysisService>();
            var detail = (await svc.GetAsync(ctx, v1, analysisId)).Value;
            Assert.True(detail.Stale);
            var history = (await svc.GetHistoryAsync(ctx, v1)).Value;
            Assert.True(history.Items.Single().Stale);
            Assert.Equal(2, history.Versions.Count);
            Assert.Equal(v2, history.Versions.Single(v => v.Version == 2).AssetId);
        }
    }

    [Fact]
    public async Task Suspended_Organization_Cannot_Run_Analysis()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "msh5", "msh5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Mesh Suspended");
        var ctx = await CtxAsync(root, userId, orgId);
        var assetId = await UploadAsync(root, ctx, Stl(0));

        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DentalLab.Infrastructure.Persistence.OperationsDbContext>();
            var org = await db.Organizations.IgnoreQueryFilters().SingleAsync(o => o.OrgId == orgId);
            org.Status = OrgStatus.Suspended;
            await db.SaveChangesAsync();
        }

        using (var scope = root.CreateScope())
        {
            var blocked = await scope.ServiceProvider.GetRequiredService<MeshAnalysisService>().RunAsync(ctx, assetId);
            Assert.True(blocked.IsFailure);
            Assert.Equal("forbidden", blocked.Error!.Code);
        }
    }

    [Fact]
    public async Task Derived_Operation_Creates_New_Version_And_Preserves_Source()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "msh6", "msh6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Mesh Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var assetId = await UploadAsync(root, ctx, StlWithDegenerate(), "degenerate.stl");

        Guid analysisId;
        byte[] sourceBefore;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<MeshAnalysisService>();
            var value = (await svc.RunAsync(ctx, assetId)).Value;
            analysisId = value.AnalysisId;
            Assert.Equal(1, value.Metrics!.DegenerateTriangleCount);
            Assert.Equal(2, value.Metrics.TriangleCount);
            Assert.True(value.CanDerive);

            var downloaded = (await scope.ServiceProvider.GetRequiredService<DigitalAssetService>()
                .DownloadAsync(ctx, assetId)).Value;
            using var sourceStream = downloaded.Content;
            using var buffer = new MemoryStream();
            await sourceStream.CopyToAsync(buffer);
            sourceBefore = buffer.ToArray();

            var readOnly = ctx with { IsOwner = false, Permissions = ["assets.read"] };
            var denied = await svc.CreateDerivedAsync(readOnly, assetId, analysisId,
                MeshDerivedOperations.DropDegenerateTriangles);
            Assert.Equal("forbidden", denied.Error!.Code);
        }

        MeshDerivedDetails derived;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<MeshAnalysisService>();
            var created = await svc.CreateDerivedAsync(ctx, assetId, analysisId,
                MeshDerivedOperations.DropDegenerateTriangles);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            derived = created.Value;
            Assert.Equal(2, derived.DerivedVersion);
            Assert.Equal(1, derived.RemovedTriangleCount);
            Assert.Equal(1, derived.RemainingTriangleCount);
            Assert.Equal(MeshDerivedOperations.DropDegenerateTriangles, derived.Operation);

            var detail = (await svc.GetAsync(ctx, assetId, analysisId)).Value;
            Assert.True(detail.Stale);
            var record = Assert.Single(detail.Derived!);
            Assert.Equal(derived.DerivedAssetId, record.DerivedAssetId);

            var sourceAfter = (await scope.ServiceProvider.GetRequiredService<DigitalAssetService>()
                .DownloadAsync(ctx, assetId)).Value;
            using var sourceAfterStream = sourceAfter.Content;
            using var buffer = new MemoryStream();
            await sourceAfterStream.CopyToAsync(buffer);
            Assert.Equal(sourceBefore, buffer.ToArray());

            var history = (await svc.GetHistoryAsync(ctx, assetId)).Value;
            Assert.Equal(2, history.Versions.Count);
            Assert.Equal(assetId, history.Versions.Single(v => v.Version == 2).SupersedesAssetId);

            var derivedAnalysis = await svc.RunAsync(ctx, derived.DerivedAssetId);
            Assert.True(derivedAnalysis.IsSuccess, derivedAnalysis.Error?.ToString());
            Assert.Equal(1, derivedAnalysis.Value.Metrics!.TriangleCount);
            Assert.Equal(0, derivedAnalysis.Value.Metrics.DegenerateTriangleCount);
            Assert.Equal("STL (binary)", derivedAnalysis.Value.Format);

            var second = await svc.CreateDerivedAsync(ctx, assetId, analysisId,
                MeshDerivedOperations.DropDegenerateTriangles);
            Assert.Equal("conflict", second.Error!.Code);
        }
    }

    [Fact]
    public async Task Derived_Operation_Rejects_Analyses_Without_Degenerate_Triangles()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "msh7", "msh7@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Mesh Lab 7");
        var ctx = await CtxAsync(root, userId, orgId);
        var assetId = await UploadAsync(root, ctx, Stl(0), "clean.stl");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<MeshAnalysisService>();
        var value = (await svc.RunAsync(ctx, assetId)).Value;
        Assert.Equal(0, value.Metrics!.DegenerateTriangleCount);
        var created = await svc.CreateDerivedAsync(ctx, assetId, value.AnalysisId,
            MeshDerivedOperations.DropDegenerateTriangles);
        Assert.True(created.IsFailure);
        Assert.Equal("validation", created.Error!.Code);
        Assert.Empty((await svc.GetAsync(ctx, assetId, value.AnalysisId)).Value.Derived!);
    }
}
