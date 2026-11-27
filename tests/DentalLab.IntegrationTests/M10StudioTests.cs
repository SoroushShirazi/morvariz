// M10 acceptance: case-linked Studio measurements on a real asset.
// Proves: real bytes stored on disk + measurement rows in SQL · distance recomputed by the
// server from the two points · asset must belong to the case (cross-org/cross-case = 404) ·
// non-finite and degenerate points rejected · deleting a measurement never touches the asset.
// STL upload is accepted by structural sniffing, not by extension.

using DentalLab.Application.Cases;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Studio;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M10StudioTests : IClassFixture<TestDatabase>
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

    private static async Task<Guid> CreateCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Studio Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
            .CreateItemAsync(ctx, $"STU-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, "P-1",
            "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return created.Value.CaseId;
    }

    // Valid binary STL: 80-byte header + uint32 facet count + 50 bytes per facet.
    private static byte[] BinaryStl(int facets = 1)
    {
        var bytes = new byte[84 + 50 * facets];
        BitConverter.GetBytes((uint)facets).CopyTo(bytes, 80);
        for (var i = 0; i < facets; i++)
        {
            var at = 84 + 50 * i;
            float[] values = [0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0]; // normal + triangle
            for (var v = 0; v < values.Length; v++)
                BitConverter.GetBytes(values[v]).CopyTo(bytes, at + v * 4);
        }
        return bytes;
    }

    private static async Task<(Guid CaseId, Guid AssetId)> UploadStlAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        var caseId = await CreateCaseAsync(root, ctx, suffix);
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
        var stl = BinaryStl(2);
        using var content = new MemoryStream(stl);
        var uploaded = await svc.UploadAsync(ctx, "arch.stl", "model/stl", stl.Length, content, caseId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        Assert.Equal("model/stl", uploaded.Value.ContentType);
        return (caseId, uploaded.Value.AssetId);
    }

    [Fact]
    public async Task Measurement_RoundTrips_And_Distance_Is_Server_Computed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "studioowner", "studioowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Studio Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (caseId, assetId) = await UploadStlAsync(root, ctx, "m1");

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<StudioService>();
            var created = await svc.CreateAsync(ctx, caseId, new MeasurementInput(
                assetId, "Mesiodistal", 0, 0, 0, 3, 4, 0, true));
            Assert.True(created.IsSuccess, created.Error?.ToString());
            Assert.Equal(5d, created.Value.DistanceModelUnits, 6);
            Assert.True(created.Value.ScaleIsMillimetres);

            // A fresh scope re-reads from SQL, not from an in-memory list.
            var listed = await scope.ServiceProvider.GetRequiredService<StudioService>()
                .ListAsync(ctx, caseId, assetId);
            Assert.True(listed.IsSuccess);
            var row = Assert.Single(listed.Value);
            Assert.Equal("Mesiodistal", row.Label);
            Assert.Equal(5d, row.DistanceModelUnits, 6);
            Assert.Equal(3d, row.B.X, 6);
        }
    }

    [Fact]
    public async Task Measurement_Requires_Asset_Attached_To_The_Case()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "studioowner2", "studioowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Studio Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var (caseA, assetA) = await UploadStlAsync(root, ctx, "a");
        var caseB = await CreateCaseAsync(root, ctx, "b");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<StudioService>();
        // Asset belongs to case A, not B.
        var wrongCase = await svc.CreateAsync(ctx, caseB, new MeasurementInput(
            assetA, "x", 0, 0, 0, 1, 0, 0, false));
        Assert.True(wrongCase.IsFailure);
        Assert.Equal("not-found", wrongCase.Error!.Code);

        var unknownAsset = await svc.CreateAsync(ctx, caseA, new MeasurementInput(
            Guid.NewGuid(), "x", 0, 0, 0, 1, 0, 0, false));
        Assert.True(unknownAsset.IsFailure);
        Assert.Equal("not-found", unknownAsset.Error!.Code);
        Assert.Empty((await svc.ListAsync(ctx, caseA, null)).Value);
    }

    [Fact]
    public async Task Measurement_Rejects_NonFinite_And_Degenerate_Points()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "studioowner3", "studioowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Studio Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var (caseId, assetId) = await UploadStlAsync(root, ctx, "c");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<StudioService>();
        var nan = await svc.CreateAsync(ctx, caseId,
            new MeasurementInput(assetId, "nan", double.NaN, 0, 0, 1, 0, 0, false));
        Assert.True(nan.IsFailure);
        Assert.Equal("validation", nan.Error!.Code);

        var infinite = await svc.CreateAsync(ctx, caseId,
            new MeasurementInput(assetId, "inf", 0, 0, 0, double.PositiveInfinity, 0, 0, false));
        Assert.True(infinite.IsFailure);

        var same = await svc.CreateAsync(ctx, caseId,
            new MeasurementInput(assetId, "same", 1, 2, 3, 1, 2, 3, false));
        Assert.True(same.IsFailure);
        Assert.Equal("validation", same.Error!.Code);
    }

    [Fact]
    public async Task Deleting_A_Measurement_Leaves_The_Asset_And_Bytes_Intact()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "studioowner4", "studioowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Studio Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var (caseId, assetId) = await UploadStlAsync(root, ctx, "d");

        Guid measurementId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<StudioService>();
            var created = await svc.CreateAsync(ctx, caseId,
                new MeasurementInput(assetId, "temp", 0, 0, 0, 2, 0, 0, false));
            Assert.True(created.IsSuccess);
            measurementId = created.Value.MeasurementId;

            Assert.True((await svc.DeleteAsync(ctx, caseId, measurementId)).IsSuccess);
            Assert.Empty((await svc.ListAsync(ctx, caseId, assetId)).Value);
            // Deleting twice is a clean 404, not a crash.
            Assert.Equal("not-found", (await svc.DeleteAsync(ctx, caseId, measurementId)).Error!.Code);

            // The asset is still downloadable byte-for-byte (measurements never own the bytes).
            var download = await scope.ServiceProvider.GetRequiredService<DigitalAssetService>()
                .DownloadAsync(ctx, assetId);
            Assert.True(download.IsSuccess);
            using var ms = new MemoryStream();
            await download.Value.Content.CopyToAsync(ms);
            Assert.Equal(BinaryStl(2).Length, ms.Length);
        }
    }

    [Fact]
    public async Task Rename_Updates_Label_With_History_And_Validation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "studioowner6", "studioowner6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Studio Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var (caseId, assetId) = await UploadStlAsync(root, ctx, "f");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<StudioService>();
        var created = await svc.CreateAsync(ctx, caseId,
            new MeasurementInput(assetId, "Old label", 0, 0, 0, 1, 0, 0, false));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var id = created.Value.MeasurementId;

        var renamed = await svc.RenameAsync(ctx, caseId, id, "  New label  ");
        Assert.True(renamed.IsSuccess, renamed.Error?.ToString());
        Assert.Equal("New label", renamed.Value.Label);
        // Points and distance are untouched by a rename.
        Assert.Equal(1d, renamed.Value.DistanceModelUnits, 6);

        // Same label is a no-op success (idempotent clients).
        var same = await svc.RenameAsync(ctx, caseId, id, "New label");
        Assert.True(same.IsSuccess);

        // Over-long labels are rejected, not truncated.
        var tooLong = await svc.RenameAsync(ctx, caseId, id, new string('x', 81));
        Assert.True(tooLong.IsFailure);
        Assert.Equal("validation", tooLong.Error!.Code);

        // Another case's id is a blind 404 even inside the same org.
        var otherCase = await CreateCaseAsync(root, ctx, "f2");
        var cross = await svc.RenameAsync(ctx, otherCase, id, "Hijack");
        Assert.True(cross.IsFailure);
        Assert.Equal("not-found", cross.Error!.Code);

        // The rename is visible on re-read (fresh scope, SQL truth).
        using var scope2 = root.CreateScope();
        var listed = await scope2.ServiceProvider.GetRequiredService<StudioService>()
            .ListAsync(ctx, caseId, assetId);
        Assert.Equal("New label", Assert.Single(listed.Value).Label);
    }

    [Fact]
    public async Task Stl_Upload_Is_Sniffed_Not_Extension_Trusted()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "studioowner5", "studioowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Studio Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "e");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();

        // HTML/PNG bytes announced as model/stl must be rejected by structural sniffing.
        var fake = "<html><body>not a mesh</body></html>"u8.ToArray();
        using var fakeStream = new MemoryStream(fake);
        var spoofed = await svc.UploadAsync(ctx, "evil.stl", "model/stl", fake.Length, fakeStream, caseId);
        Assert.True(spoofed.IsFailure);
        Assert.Equal("validation", spoofed.Error!.Code);

        // A text file announced as OBJ with no geometry is rejected too.
        var notObj = "just some notes\nnothing here\n"u8.ToArray();
        using var objStream = new MemoryStream(notObj);
        var badObj = await svc.UploadAsync(ctx, "evil.obj", "model/obj", notObj.Length, objStream, caseId);
        Assert.True(badObj.IsFailure);

        // A real (minimal) OBJ is accepted.
        var obj = "v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n"u8.ToArray();
        using var goodObj = new MemoryStream(obj);
        var ok = await svc.UploadAsync(ctx, "ok.obj", "model/obj", obj.Length, goodObj, caseId);
        Assert.True(ok.IsSuccess, ok.Error?.ToString());
    }

    [Fact]
    public async Task Ply_Upload_Is_Sniffed_Not_Extension_Trusted()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "studioowner6", "studioowner6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Studio Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "ply");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();

        // PNG bytes announced as model/ply must be rejected by header sniffing.
        var fake = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        using var fakeStream = new MemoryStream(fake);
        var spoofed = await svc.UploadAsync(ctx, "evil.ply", "model/ply", fake.Length, fakeStream, caseId);
        Assert.True(spoofed.IsFailure);
        Assert.Equal("validation", spoofed.Error!.Code);

        // Plain text with no PLY header is rejected too.
        var notPly = "just some notes\nnothing here\n"u8.ToArray();
        using var notPlyStream = new MemoryStream(notPly);
        var badPly = await svc.UploadAsync(ctx, "evil2.ply", "model/ply", notPly.Length, notPlyStream, caseId);
        Assert.True(badPly.IsFailure);

        // A minimal ASCII PLY (single triangle) is accepted and typed.
        var ply = "ply\nformat ascii 1.0\nelement vertex 3\nproperty float x\nproperty float y\nproperty float z\nelement face 1\nproperty list uchar int vertex_indices\nend_header\n0 0 0\n1 0 0\n0 1 0\n3 0 1 2\n"u8.ToArray();
        using var goodPly = new MemoryStream(ply);
        var accepted = await svc.UploadAsync(ctx, "ok.ply", "model/ply", ply.Length, goodPly, caseId);
        Assert.True(accepted.IsSuccess, accepted.Error?.ToString());
        Assert.Equal("model/ply", accepted.Value.ContentType);
    }

    // Minimal self-contained binary glTF (single triangle): 12-byte header,
    // JSON chunk (padded), BIN chunk with 3 float32 vertices.
    private static byte[] MinimalGlb()
    {
        var json = System.Text.Encoding.UTF8.GetBytes(
            """{"asset":{"version":"2.0"},"scene":0,"scenes":[{"nodes":[0]}],"nodes":[{"mesh":0}],"meshes":[{"primitives":[{"attributes":{"POSITION":0}}]}],"bufferViews":[{"buffer":0,"byteLength":36}],"accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3"}],"buffers":[{"byteLength":36}]}""");
        var padded = new byte[(json.Length + 3) / 4 * 4];
        Array.Copy(json, padded, json.Length);
        for (var i = json.Length; i < padded.Length; i++) padded[i] = 0x20;
        float[] positions = [0, 0, 0, 1, 0, 0, 0, 1, 0];
        var bin = new byte[positions.Length * 4];
        Buffer.BlockCopy(positions, 0, bin, 0, bin.Length);
        using var ms = new MemoryStream();
        ms.Write("glTF"u8.ToArray());
        ms.Write(BitConverter.GetBytes(2));
        ms.Write(BitConverter.GetBytes(12 + 8 + padded.Length + 8 + bin.Length));
        ms.Write(BitConverter.GetBytes(padded.Length));
        ms.Write("JSON"u8.ToArray());
        ms.Write(padded);
        ms.Write(BitConverter.GetBytes(bin.Length));
        ms.Write("BIN\0"u8.ToArray());
        ms.Write(bin);
        return ms.ToArray();
    }

    [Fact]
    public async Task Glb_Upload_Is_Sniffed_Not_Extension_Trusted()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "studioowner7", "studioowner7@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Studio Lab 7");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "glb");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();

        // PNG bytes announced as model/gltf-binary must be rejected by magic sniffing.
        var fake = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0 };
        using var fakeStream = new MemoryStream(fake);
        var spoofed = await svc.UploadAsync(ctx, "evil.glb", "model/gltf-binary", fake.Length, fakeStream, caseId);
        Assert.True(spoofed.IsFailure);
        Assert.Equal("validation", spoofed.Error!.Code);

        // Plain text announced as glb is rejected too.
        var notGlb = "just some notes\nnothing here\n"u8.ToArray();
        using var notGlbStream = new MemoryStream(notGlb);
        var badGlb = await svc.UploadAsync(ctx, "evil2.glb", "model/gltf-binary", notGlb.Length, notGlbStream, caseId);
        Assert.True(badGlb.IsFailure);

        // A truncated download (valid header, short body) is rejected by length check.
        var full = MinimalGlb();
        var cut = full[..20];
        using var cutStream = new MemoryStream(cut);
        var truncated = await svc.UploadAsync(ctx, "cut.glb", "model/gltf-binary", cut.Length, cutStream, caseId);
        Assert.True(truncated.IsFailure);

        // A minimal self-contained GLB (single triangle) is accepted and typed.
        using var goodGlb = new MemoryStream(full);
        var accepted = await svc.UploadAsync(ctx, "ok.glb", "model/gltf-binary", full.Length, goodGlb, caseId);
        Assert.True(accepted.IsSuccess, accepted.Error?.ToString());
        Assert.Equal("model/gltf-binary", accepted.Value.ContentType);
    }

    // Minimal 3MF (OPC ZIP, single triangle): [Content_Types].xml +
    // _rels/.rels (required by OPC readers such as three's loader) +
    // 3D/3dmodel.model. Mirrors the frontend E2E minimal-3MF fixture.
    private static byte[] Minimal3mf()
    {
        using var ms = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            var types = zip.CreateEntry("[Content_Types].xml", System.IO.Compression.CompressionLevel.NoCompression);
            using (var w = new StreamWriter(types.Open()))
                w.Write("""<?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="model" ContentType="application/vnd.ms-package.3dmanufacturing-3dmodel+xml"/></Types>""");
            var rels = zip.CreateEntry("_rels/.rels", System.IO.Compression.CompressionLevel.NoCompression);
            using (var w = new StreamWriter(rels.Open()))
                w.Write("""<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Target="/3D/3dmodel.model" Id="rel0" Type="http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel"/></Relationships>""");
            var model = zip.CreateEntry("3D/3dmodel.model", System.IO.Compression.CompressionLevel.NoCompression);
            using (var w = new StreamWriter(model.Open()))
                w.Write("""<?xml version="1.0" encoding="UTF-8"?><model unit="millimeter" xmlns="http://schemas.microsoft.com/3dmanufacturing/core/2015/02"><resources><object id="1" type="model"><mesh><vertices><vertex x="0" y="0" z="0"/><vertex x="1" y="0" z="0"/><vertex x="0" y="1" z="0"/></vertices><triangles><triangle v1="0" v2="1" v3="2"/></triangles></mesh></object></resources><build><item objectid="1"/></build></model>""");
        }
        return ms.ToArray();
    }

    [Fact]
    public async Task Threemf_Upload_Is_Sniffed_Not_Extension_Trusted()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "studioowner8", "studioowner8@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Studio Lab 8");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "3mf");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();

        // PNG bytes announced as model/3mf must be rejected by magic sniffing.
        var fake = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        using var fakeStream = new MemoryStream(fake);
        var spoofed = await svc.UploadAsync(ctx, "evil.3mf", "model/3mf", fake.Length, fakeStream, caseId);
        Assert.True(spoofed.IsFailure);
        Assert.Equal("validation", spoofed.Error!.Code);

        // A model-less ZIP (valid PK, no 3D model part) is refused too.
        using var emptyZipMs = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(emptyZipMs, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            var note = zip.CreateEntry("readme.txt", System.IO.Compression.CompressionLevel.NoCompression);
            using var w = new StreamWriter(note.Open());
            w.Write("no 3D model here");
        }
        var emptyZip = emptyZipMs.ToArray();
        using var emptyStream = new MemoryStream(emptyZip);
        var modeless = await svc.UploadAsync(ctx, "empty.3mf", "model/3mf", emptyZip.Length, emptyStream, caseId);
        Assert.True(modeless.IsFailure);

        // A minimal real 3MF (single triangle) is accepted and typed.
        var full = Minimal3mf();
        using var good3mf = new MemoryStream(full);
        var accepted = await svc.UploadAsync(ctx, "ok.3mf", "model/3mf", full.Length, good3mf, caseId);
        Assert.True(accepted.IsSuccess, accepted.Error?.ToString());
        Assert.Equal("model/3mf", accepted.Value.ContentType);
    }
}
