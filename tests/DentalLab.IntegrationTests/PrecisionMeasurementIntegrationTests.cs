// MP15 acceptance: real mesh parsing + server recalculation + persistence +
// authorization + comparison + section geometry. Synthetic STL fixtures only.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Studio;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Studio;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class PrecisionMeasurementIntegrationTests : IClassFixture<TestDatabase>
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

    private static async Task<(Guid OrgId, Guid CaseId, Guid AssetId, MembershipContext Ctx)>
        SeedAsync(ServiceProvider root, string tag, byte[]? stl = null)
    {
        var userId = await SignupAsync(root, root.GetRequiredService<TestMailBox>(), tag);
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var orgId = (await sp.GetRequiredService<OrganizationService>().CreateAsync(userId, $"Precision {tag}", "UTC")).Value;
        var ctx = await CtxAsync(root, userId, orgId);
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"P15-{tag}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null,
            $"P15-{tag}", "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        using var stream = new MemoryStream(stl ?? TriangleStl());
        var uploaded = await sp.GetRequiredService<DigitalAssetService>().UploadAsync(
            ctx, "measurement.stl", "model/stl", (stl ?? TriangleStl()).Length, stream, created.Value.CaseId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        return (orgId, created.Value.CaseId, uploaded.Value.AssetId, ctx);
    }

    private static byte[] TriangleStl()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(new byte[80]);
        writer.Write(1u);
        writer.Write(0f); writer.Write(0f); writer.Write(1f);
        writer.Write(0f); writer.Write(0f); writer.Write(0f);
        writer.Write(10f); writer.Write(0f); writer.Write(0f);
        writer.Write(0f); writer.Write(10f); writer.Write(0f);
        writer.Write((ushort)0);
        writer.Flush();
        return stream.ToArray();
    }

    private static byte[] QuadStl()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(new byte[80]);
        writer.Write(2u);
        void Facet((float X, float Y, float Z) a, (float X, float Y, float Z) b, (float X, float Y, float Z) c)
        {
            writer.Write(0f); writer.Write(0f); writer.Write(1f);
            foreach (var p in new[] { a, b, c })
            {
                writer.Write(p.X); writer.Write(p.Y); writer.Write(p.Z);
            }
            writer.Write((ushort)0);
        }
        Facet((0, 0, 0), (1, 0, 0), (1, 1, 0));
        Facet((0, 0, 0), (1, 1, 0), (0, 1, 0));
        writer.Flush();
        return stream.ToArray();
    }

    private static PrecisionMeasurementInput Distance(
        Guid assetId, double ax, double ay, double az, double bx, double by, double bz,
        string? name = null, string? featureKey = null) =>
        new(MeasurementTypes.Distance, assetId, name, null, featureKey, null,
            [new PrecisionMeasurementAnchor(ax, ay, az), new PrecisionMeasurementAnchor(bx, by, bz)]);

    [Fact]
    public async Task Distance_angle_and_bounds_are_recalculated_and_persisted_with_provenance()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a1");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<PrecisionMeasurementService>();
        var workspace = await svc.GetWorkspaceAsync(seed.Ctx, seed.CaseId, seed.AssetId);
        Assert.True(workspace.IsSuccess, workspace.Error?.ToString());
        Assert.Equal(1, workspace.Value.Version);
        Assert.Equal(MeasurementUnitStates.Unknown, workspace.Value.UnitState);
        Assert.Equal("coordinate units", workspace.Value.UnitLabel);
        Assert.Equal(MeasurementScopes.MeshLocal, workspace.Value.CoordinateSpace);
        Assert.Empty(workspace.Value.Measurements);

        var distance = await svc.CreateAsync(seed.Ctx, seed.CaseId,
            Distance(seed.AssetId, 0, 0, 0, 10, 0, 0, "Span"));
        Assert.True(distance.IsSuccess, distance.Error?.ToString());
        Assert.Equal(10d, distance.Value.ResultValue, 9);
        Assert.Equal(MeasurementMethods.Euclidean3D, distance.Value.Method);
        Assert.Equal(1, distance.Value.AssetVersion);
        Assert.Equal(64, distance.Value.SourceSha256!.Length);
        Assert.Equal("coordinate units", distance.Value.UnitLabel);
        Assert.Equal(2, distance.Value.Anchors.Count);

        var angle = await svc.CreateAsync(seed.Ctx, seed.CaseId,
            new PrecisionMeasurementInput(MeasurementTypes.Angle, seed.AssetId, "Corner", null, null, "11",
                [new(1, 0, 0), new(0, 0, 0), new(0, 1, 0)]));
        Assert.True(angle.IsSuccess, angle.Error?.ToString());
        Assert.Equal(90d, angle.Value.ResultValue, 9);
        Assert.Equal(MeasurementMethods.ThreePointAngle, angle.Value.Method);
        Assert.Equal("11", angle.Value.Tooth);

        var bounds = await svc.CreateAsync(seed.Ctx, seed.CaseId,
            new PrecisionMeasurementInput(MeasurementTypes.Bounds, seed.AssetId, "Extents", null, null, null, null));
        Assert.True(bounds.IsSuccess, bounds.Error?.ToString());
        Assert.Equal(Math.Sqrt(200), bounds.Value.ResultValue, 9);
        Assert.Contains("\"sizeX\":10", bounds.Value.ResultDetailJson);
        Assert.Empty(bounds.Value.Anchors);

        var reloaded = await svc.GetWorkspaceAsync(seed.Ctx, seed.CaseId, seed.AssetId);
        Assert.Equal(3, reloaded.Value.Measurements.Count);
        Assert.All(reloaded.Value.Measurements, m => Assert.False(m.Stale));
        Assert.All(reloaded.Value.Measurements, m => Assert.False(m.Superseded));
    }

    [Fact]
    public async Task Invalid_measurements_are_rejected_without_rows()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a2");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<PrecisionMeasurementService>();

        Assert.Equal("validation", (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            new PrecisionMeasurementInput(MeasurementTypes.Distance, seed.AssetId, null, null, null, null,
                [new(0, 0, 0)]))).Error!.Code);
        Assert.Equal("validation", (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            Distance(seed.AssetId, 1, 1, 1, 1, 1, 1))).Error!.Code);
        Assert.Equal("validation", (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            new PrecisionMeasurementInput(MeasurementTypes.Angle, seed.AssetId, null, null, null, null,
                [new(1, 0, 0), new(0, 0, 0), new(0, 0, 0)]))).Error!.Code);
        Assert.Equal("validation", (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            new PrecisionMeasurementInput("surface-distance", seed.AssetId, null, null, null, null, null))).Error!.Code);
        Assert.Equal("validation", (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            new PrecisionMeasurementInput(MeasurementTypes.Distance, seed.AssetId, null, null, null, null,
                [new(double.NaN, 0, 0), new(0, 0, 0)]))).Error!.Code);

        var workspace = await svc.GetWorkspaceAsync(seed.Ctx, seed.CaseId, seed.AssetId);
        Assert.Empty(workspace.Value.Measurements);
    }

    [Fact]
    public async Task Comparison_requires_explicit_feature_correspondence_and_same_context()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a3");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<PrecisionMeasurementService>();
        var first = (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            Distance(seed.AssetId, 0, 0, 0, 10, 0, 0, "A", "span"))).Value;
        var second = (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            Distance(seed.AssetId, 0, 0, 0, 12, 0, 0, "B", "span"))).Value;
        var noKey = (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            Distance(seed.AssetId, 0, 0, 0, 5, 0, 0, "C"))).Value;

        var compared = await svc.CompareAsync(seed.Ctx, seed.CaseId, first.MeasurementId, second.MeasurementId);
        Assert.True(compared.IsSuccess, compared.Error?.ToString());
        Assert.Equal(10, compared.Value.EarlierValue, 9);
        Assert.Equal(12, compared.Value.LaterValue, 9);
        Assert.Equal(2, compared.Value.Difference, 9);
        Assert.Equal(0.2, compared.Value.RelativeDifference!.Value, 9);
        Assert.True(compared.Value.SameSourceGeometry);

        var missingKey = await svc.CompareAsync(seed.Ctx, seed.CaseId, first.MeasurementId, noKey.MeasurementId);
        Assert.Equal("conflict", missingKey.Error!.Code);
        Assert.Contains("feature key", missingKey.Error.Message, StringComparison.OrdinalIgnoreCase);

        await svc.ArchiveAsync(seed.Ctx, seed.CaseId, noKey.MeasurementId);
        var archived = await svc.GetAsync(seed.Ctx, seed.CaseId, noKey.MeasurementId);
        Assert.True(archived.Value.Archived);
        Assert.Equal(5, archived.Value.ResultValue, 9);
    }

    [Fact]
    public async Task Section_uses_real_triangle_plane_intersection_and_reports_raw_units()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a4", QuadStl());

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<PrecisionMeasurementService>();
        var section = await svc.ComputeSectionAsync(seed.Ctx, seed.CaseId,
            new PrecisionSectionRequest(seed.AssetId, 0, 0.5, 0, 0, 1, 0));
        Assert.True(section.IsSuccess, section.Error?.ToString());
        Assert.Equal(1d, section.Value.TotalLength, 9);
        Assert.Equal(2, section.Value.SegmentCount);
        Assert.False(section.Value.Truncated);
        Assert.Equal("coordinate units", section.Value.UnitLabel);

        var invalid = await svc.ComputeSectionAsync(seed.Ctx, seed.CaseId,
            new PrecisionSectionRequest(seed.AssetId, 0, 0, 0, 0, 0, 0));
        Assert.Equal("validation", invalid.Error!.Code);

        var axis = await svc.ComputeAxisSectionAsync(seed.Ctx, seed.CaseId,
            new PrecisionAxisSectionRequest(seed.AssetId, "y"));
        Assert.True(axis.IsSuccess, axis.Error?.ToString());
        Assert.Equal(2, axis.Value.SegmentCount);
        Assert.Equal(1d, axis.Value.TotalLength, 9);
        Assert.All(axis.Value.Segments, s => Assert.Equal(0.5, s.Ay, 9));
    }

    [Fact]
    public async Task Unit_declaration_is_version_scoped_and_historical_unknown_records_stay_unknown()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a8");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<PrecisionMeasurementService>();
        var before = (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            Distance(seed.AssetId, 0, 0, 0, 10, 0, 0, "Before", "span"))).Value;
        Assert.Equal(MeasurementUnitStates.Unknown, before.UnitState);
        Assert.Equal("coordinate units", before.UnitLabel);

        var declared = await svc.DeclareUnitAsync(seed.Ctx, seed.CaseId, seed.AssetId, "mm",
            "CAD export is known to be millimetres.");
        Assert.True(declared.IsSuccess, declared.Error?.ToString());
        Assert.Equal(MeasurementUnitStates.Declared, declared.Value.UnitState);
        Assert.Equal("mm", declared.Value.Unit);

        var after = (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            Distance(seed.AssetId, 0, 0, 0, 10, 0, 0, "After", "span"))).Value;
        Assert.Equal(MeasurementUnitStates.Declared, after.UnitState);
        Assert.Equal("mm", after.UnitLabel);

        var section = await svc.ComputeAxisSectionAsync(seed.Ctx, seed.CaseId,
            new PrecisionAxisSectionRequest(seed.AssetId, "x"));
        Assert.True(section.IsSuccess, section.Error?.ToString());
        Assert.Equal(MeasurementUnitStates.Declared, section.Value.UnitState);
        Assert.Equal("mm", section.Value.UnitLabel);

        var historical = await svc.GetAsync(seed.Ctx, seed.CaseId, before.MeasurementId);
        Assert.Equal(MeasurementUnitStates.Unknown, historical.Value.UnitState);
        Assert.Equal("coordinate units", historical.Value.UnitLabel);

        var duplicate = await svc.DeclareUnitAsync(seed.Ctx, seed.CaseId, seed.AssetId, "mm", null);
        Assert.Equal("conflict", duplicate.Error!.Code);
    }

    [Fact]
    public async Task Surface_distance_uses_real_mesh_edge_path_and_persists_it()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a9", QuadStl());

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<PrecisionMeasurementService>();
        var preview = await svc.ComputeSurfacePathAsync(seed.Ctx, seed.CaseId, seed.AssetId,
            0, 0, 0, 1, 1, 0);
        Assert.True(preview.IsSuccess, preview.Error?.ToString());
        Assert.True(preview.Value.Length > 0);
        Assert.True(preview.Value.Points.Count >= 2);

        var saved = await svc.CreateAsync(seed.Ctx, seed.CaseId,
            new PrecisionMeasurementInput(MeasurementTypes.SurfaceDistance, seed.AssetId,
                "Surface span", null, "surface", null,
                [new(0, 0, 0), new(1, 1, 0)]));
        Assert.True(saved.IsSuccess, saved.Error?.ToString());
        Assert.Equal(MeasurementMethods.SurfaceEdgeDijkstra, saved.Value.Method);
        Assert.Equal(preview.Value.Length, saved.Value.ResultValue, 9);
        Assert.True(saved.Value.Path.Count >= 2);
        Assert.Contains("pathMethod", saved.Value.ResultDetailJson);
    }

    [Fact]
    public async Task Cross_version_comparison_uses_feature_key_and_is_explicitly_unregistered()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "b1", QuadStl());

        Guid v2;
        using (var scope = root.CreateScope())
        {
            var v2Bytes = QuadStl();
            v2Bytes[0] = 0x58; // valid different binary STL header/hash
            using var stream = new MemoryStream(v2Bytes);
            var uploaded = await scope.ServiceProvider.GetRequiredService<DigitalAssetService>()
                .UploadAsync(seed.Ctx, "measurement-v2.stl", "model/stl", v2Bytes.Length, stream,
                    seed.CaseId, default, seed.AssetId);
            Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
            v2 = uploaded.Value.AssetId;
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<PrecisionMeasurementService>();
            var first = (await svc.CreateAsync(seed.Ctx, seed.CaseId,
                Distance(seed.AssetId, 0, 0, 0, 1, 1, 0, "V1 span", "span"))).Value;
            var second = (await svc.CreateAsync(seed.Ctx, seed.CaseId,
                Distance(v2, 0, 0, 0, 1.1, 1, 0, "V2 span", "span"))).Value;

            var comparison = await svc.CompareAsync(seed.Ctx, seed.CaseId,
                first.MeasurementId, second.MeasurementId);
            Assert.True(comparison.IsSuccess, comparison.Error?.ToString());
            Assert.False(comparison.Value.SameSourceGeometry);
            Assert.Contains("Different source versions", comparison.Value.Note);

            var workspace = await svc.GetWorkspaceAsync(seed.Ctx, seed.CaseId, seed.AssetId);
            Assert.Contains(workspace.Value.RelatedMeasurements,
                m => m.MeasurementId == second.MeasurementId && m.AssetVersion == 2 && m.FeatureKey == "span");
        }
    }

    [Fact]
    public async Task Cross_org_read_only_and_suspended_writes_are_rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a5");
        var (_, otherCase, otherAsset, _) = await SeedAsync(root, "a6");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<PrecisionMeasurementService>();
        var saved = (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            Distance(seed.AssetId, 0, 0, 0, 10, 0, 0))).Value;

        var readOnly = seed.Ctx with { IsOwner = false, Permissions = ["design.read"] };
        Assert.Equal("forbidden", (await svc.CreateAsync(readOnly, seed.CaseId,
            Distance(seed.AssetId, 0, 0, 0, 1, 0, 0))).Error!.Code);
        Assert.Equal("not-found", (await svc.GetWorkspaceAsync(seed.Ctx, seed.CaseId, otherAsset)).Error!.Code);
        Assert.Equal("not-found", (await svc.GetAsync(seed.Ctx, otherCase, saved.MeasurementId)).Error!.Code);

        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var org = await db.Organizations.IgnoreQueryFilters().SingleAsync(o => o.OrgId == seed.OrgId);
        org.Status = OrgStatus.Suspended;
        await db.SaveChangesAsync();
        Assert.Equal("forbidden", (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            Distance(seed.AssetId, 0, 0, 0, 2, 0, 0))).Error!.Code);
    }

    [Fact]
    public async Task Workspace_marks_stale_when_the_recorded_source_hash_no_longer_matches()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, _) = New();
        var seed = await SeedAsync(root, "a7");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<PrecisionMeasurementService>();
        var saved = (await svc.CreateAsync(seed.Ctx, seed.CaseId,
            Distance(seed.AssetId, 0, 0, 0, 10, 0, 0))).Value;
        Assert.False(saved.Stale);

        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var row = await db.CaseMeasurements.IgnoreQueryFilters().SingleAsync(m => m.CaseMeasurementId == saved.MeasurementId);
        row.SourceSha256 = new string('0', 64);
        await db.SaveChangesAsync();

        var workspace = await svc.GetWorkspaceAsync(seed.Ctx, seed.CaseId, seed.AssetId);
        Assert.True(workspace.Value.Measurements.Single().Stale);
        Assert.Equal(10, workspace.Value.Measurements.Single().ResultValue, 9); // historical result unchanged
    }
}
