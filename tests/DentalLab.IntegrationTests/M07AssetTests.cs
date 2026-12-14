// M07 acceptance: real bytes on disk + metadata in SQL, integrity, tenant isolation,
// soft delete, and case association. Uses the real LocalFileStore (temp root per run) —
// no storage mock, so "uploaded" means the file is actually readable back.

using System.Security.Cryptography;
using System.Text;
using DentalLab.Application.Cases;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M07AssetTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    // Minimal valid PNG (8-byte signature + IHDR chunk) — passes signature sniffing.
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

    private static (ServiceProvider Root, TestMailBox Mail, TestOptions Options) New()
    {
        var options = new TestOptions();
        var root = TestServices.Build(options);
        return (root, root.GetRequiredService<TestMailBox>(), options);
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var auth = sp.GetRequiredService<AuthService>();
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
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>();
        var cases = sp.GetRequiredService<CaseService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Asset Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await catalog.CreateItemAsync(ctx, $"AST-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "P-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return created.Value.CaseId;
    }

    [Fact]
    public async Task Upload_Download_RoundTrips_Real_Bytes_With_Hash()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail, _) = New();
        var userId = await SignupAsync(root, mail, "assetowner", "assetowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Asset Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "r1");

        Guid assetId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            using var content = new MemoryStream(PngBytes);
            var uploaded = await svc.UploadAsync(ctx, "intraoral.png", "image/png", PngBytes.Length, content, caseId);
            Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
            assetId = uploaded.Value.AssetId;
            Assert.Equal(PngBytes.Length, uploaded.Value.SizeBytes);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(PngBytes)), uploaded.Value.Sha256);

            var list = await svc.ListForCaseAsync(ctx, caseId);
            Assert.True(list.IsSuccess);
            Assert.Single(list.Value);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            var download = await svc.DownloadAsync(ctx, assetId);
            Assert.True(download.IsSuccess, download.Error?.ToString());
            using var buffer = new MemoryStream();
            await download.Value.Content.CopyToAsync(buffer);
            download.Value.Content.Dispose();
            Assert.Equal(PngBytes, buffer.ToArray());
        }
    }

    [Fact]
    public async Task Disallowed_Type_And_Spoofed_Content_Are_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail, _) = New();
        var userId = await SignupAsync(root, mail, "assetype", "assetype@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Asset Type Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();

        using var exe = new MemoryStream([0x4D, 0x5A, 0x90, 0x00]);
        var badType = await svc.UploadAsync(ctx, "malware.exe", "application/x-msdownload", 4, exe, null);
        Assert.True(badType.IsFailure);
        Assert.Equal("validation", badType.Error!.Code);

        // Declared PNG but bytes are not a PNG: signature sniffing must refuse.
        using var fake = new MemoryStream(Encoding.UTF8.GetBytes("not a png at all"));
        var spoofed = await svc.UploadAsync(ctx, "fake.png", "image/png", 16, fake, null);
        Assert.True(spoofed.IsFailure);
        Assert.Equal("validation", spoofed.Error!.Code);
    }

    [Fact]
    public async Task Cross_Organization_Access_Is_Blind()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail, _) = New();
        var userA = await SignupAsync(root, mail, "asseta", "asseta@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Asset A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var userB = await SignupAsync(root, mail, "assetb", "assetb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Asset B");
        var ctxB = await CtxAsync(root, userB, orgB);
        var caseA = await CreateCaseAsync(root, ctxA, "iso");

        Guid assetId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            using var content = new MemoryStream(PngBytes);
            var uploaded = await svc.UploadAsync(ctxA, "scan.png", "image/png", PngBytes.Length, content, caseA);
            Assert.True(uploaded.IsSuccess);
            assetId = uploaded.Value.AssetId;
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            var meta = await svc.GetAsync(ctxB, assetId);
            Assert.True(meta.IsFailure);
            Assert.Equal("not-found", meta.Error!.Code);

            var download = await svc.DownloadAsync(ctxB, assetId);
            Assert.True(download.IsFailure);
            Assert.Equal("not-found", download.Error!.Code);

            var list = await svc.ListForCaseAsync(ctxB, caseA);
            Assert.True(list.IsFailure);
            Assert.Equal("not-found", list.Error!.Code);

            var del = await svc.DeleteAsync(ctxB, assetId);
            Assert.True(del.IsFailure);
            Assert.Equal("not-found", del.Error!.Code);
        }
    }

    [Fact]
    public async Task Delete_Removes_Bytes_And_Hides_Metadata()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail, _) = New();
        var userId = await SignupAsync(root, mail, "assetdel", "assetdel@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Asset Del Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid assetId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            using var content = new MemoryStream(PngBytes);
            var uploaded = await svc.UploadAsync(ctx, "temp.png", "image/png", PngBytes.Length, content, null);
            assetId = uploaded.Value.AssetId;
            Assert.True((await svc.DeleteAsync(ctx, assetId)).IsSuccess);

            var again = await svc.GetAsync(ctx, assetId);
            Assert.Equal("not-found", again.Error!.Code);
            var download = await svc.DownloadAsync(ctx, assetId);
            Assert.Equal("not-found", download.Error!.Code);
            // Idempotent: deleting twice is not an error.
            Assert.True((await svc.DeleteAsync(ctx, assetId)).IsSuccess);
        }
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Asset_Delete_Keeps_Reads()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail, _) = New();
        var userId = await SignupAsync(root, mail, "assetsuspdel", "assetsuspdel@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Asset SuspDel Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid assetId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            using var content = new MemoryStream(PngBytes);
            var uploaded = await svc.UploadAsync(ctx, "keep.png", "image/png", PngBytes.Length, content, null);
            Assert.True(uploaded.IsSuccess);
            assetId = uploaded.Value.AssetId;
        }

        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var o = await db.Organizations.IgnoreQueryFilters().SingleAsync(o => o.OrgId == orgId);
            o.Status = OrgStatus.Suspended;
            await db.SaveChangesAsync();
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            Assert.True((await svc.GetAsync(ctx, assetId)).IsSuccess); // reads preserved
            var del = await svc.DeleteAsync(ctx, assetId);
            Assert.True(del.IsFailure);
            Assert.Equal("forbidden", del.Error!.Code);
            Assert.True((await svc.GetAsync(ctx, assetId)).IsSuccess); // still stored
        }
    }

    [Fact]
    public async Task Link_And_Unlink_Are_Tracked_On_The_Case()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail, _) = New();
        var userId = await SignupAsync(root, mail, "assetlink", "assetlink@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Asset Link Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "link");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
        var cases = scope.ServiceProvider.GetRequiredService<CaseService>();

        Guid assetId;
        using (var content = new MemoryStream(PngBytes))
        {
            var uploaded = await svc.UploadAsync(ctx, "loose.png", "image/png", PngBytes.Length, content, null);
            assetId = uploaded.Value.AssetId;
        }

        Assert.True((await svc.AttachAsync(ctx, caseId, assetId)).IsSuccess);
        // Duplicate attach is a conflict, not a silent second row.
        var duplicate = await svc.AttachAsync(ctx, caseId, assetId);
        Assert.True(duplicate.IsFailure);
        Assert.Equal("conflict", duplicate.Error!.Code);

        var events = await cases.ListEventsAsync(ctx, caseId);
        Assert.Contains(events.Value, e => e.Action == "case.asset-attached");

        Assert.True((await svc.DetachAsync(ctx, caseId, assetId)).IsSuccess);
        var after = await svc.ListForCaseAsync(ctx, caseId);
        Assert.Empty(after.Value);
        Assert.Equal("not-found", (await svc.DetachAsync(ctx, caseId, assetId)).Error!.Code);
    }

    // G09-S1: version chains — denormalized depth, identical-SHA reject, single
    // successor, blind cross-org, no auto-attach of the new version to cases.
    [Fact]
    public async Task Versions_Chain_With_Guards_And_No_Auto_Attach()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail, _) = New();
        var userId = await SignupAsync(root, mail, "assetver", "assetver@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Asset Version Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "ver");

        // Same PNG header (sniffing passes) but a different trailing byte: distinct bytes.
        var altBytes = (byte[])PngBytes.Clone();
        altBytes[^1] = (byte)(altBytes[^1] ^ 0xFF);
        var thirdBytes = (byte[])PngBytes.Clone();
        thirdBytes[^1] = (byte)(thirdBytes[^1] ^ 0x0F);
        thirdBytes[^2] = (byte)(thirdBytes[^2] ^ 0xF0);

        Guid v1, v2;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            using var content = new MemoryStream(PngBytes);
            var first = await svc.UploadAsync(ctx, "scan.png", "image/png", PngBytes.Length, content, caseId);
            Assert.True(first.IsSuccess, first.Error?.ToString());
            Assert.Equal(1, first.Value.Version);
            Assert.Null(first.Value.SupersedesAssetId);
            v1 = first.Value.AssetId;

            using var second = new MemoryStream(altBytes);
            var v2Result = await svc.UploadAsync(ctx, "scan.png", "image/png", altBytes.Length,
                second, null, supersedesAssetId: v1);
            Assert.True(v2Result.IsSuccess, v2Result.Error?.ToString());
            Assert.Equal(2, v2Result.Value.Version);
            Assert.Equal(v1, v2Result.Value.SupersedesAssetId);
            v2 = v2Result.Value.AssetId;

            // No auto-attach: the new version serves no case until explicitly attached.
            var listed = await svc.ListForCaseAsync(ctx, caseId);
            Assert.True(listed.IsSuccess);
            Assert.Equal([v1], listed.Value.Select(a => a.AssetId).ToList());

            // Identical bytes are not a new version.
            using var same = new MemoryStream(PngBytes);
            var identical = await svc.UploadAsync(ctx, "scan.png", "image/png", PngBytes.Length,
                same, null, supersedesAssetId: v1);
            Assert.True(identical.IsFailure);
            Assert.Equal("conflict", identical.Error!.Code);

            // Chains only: v1 already has a successor.
            using var branch = new MemoryStream(thirdBytes);
            var fork = await svc.UploadAsync(ctx, "scan.png", "image/png", thirdBytes.Length,
                branch, null, supersedesAssetId: v1);
            Assert.True(fork.IsFailure);
            Assert.Equal("conflict", fork.Error!.Code);

            // The chain extends: v3 supersedes v2.
            using var third = new MemoryStream(thirdBytes);
            var v3Result = await svc.UploadAsync(ctx, "scan.png", "image/png", thirdBytes.Length,
                third, null, supersedesAssetId: v2);
            Assert.True(v3Result.IsSuccess, v3Result.Error?.ToString());
            Assert.Equal(3, v3Result.Value.Version);

            // Unknown predecessor is a blind 404, not a leak.
            using var ghost = new MemoryStream(thirdBytes);
            var missing = await svc.UploadAsync(ctx, "scan.png", "image/png", thirdBytes.Length,
                ghost, null, supersedesAssetId: Guid.NewGuid());
            Assert.True(missing.IsFailure);
            Assert.Equal("not-found", missing.Error!.Code);
        }

        // Cross-org predecessor ids stay blind.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            var userB = await SignupAsync(root, mail, "assetverb", "assetverb@lab.test");
            var orgB = await CreateOrgAsync(root, userB, "Asset Version B");
            var ctxB = await CtxAsync(root, userB, orgB);
            using var cross = new MemoryStream(thirdBytes);
            var denied = await svc.UploadAsync(ctxB, "scan.png", "image/png", thirdBytes.Length,
                cross, null, supersedesAssetId: v1);
            Assert.True(denied.IsFailure);
            Assert.Equal("not-found", denied.Error!.Code);
        }

        // A deleted predecessor cannot be superseded.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            Assert.True((await svc.DeleteAsync(ctx, v2)).IsSuccess);
            using var late = new MemoryStream(altBytes);
            var gone = await svc.UploadAsync(ctx, "scan.png", "image/png", altBytes.Length,
                late, null, supersedesAssetId: v2);
            Assert.True(gone.IsFailure);
            Assert.Equal("not-found", gone.Error!.Code);
        }
    }
}
