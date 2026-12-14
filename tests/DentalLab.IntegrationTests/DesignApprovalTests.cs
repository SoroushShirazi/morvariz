// G09-S2 acceptance: decisions bind exact asset versions (vague → 422/validation),
// history is immutable across resubmits, pinning is explicit (approve never pins),
// pin moves/clears deterministically, and cross-org/cross-case ids stay blind.
// Scope discipline (M07 pattern): every arrange/act step resolves services from a
// fresh scope, so no EF change-tracker state leaks between steps.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Organization;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class DesignApprovalTests : IClassFixture<TestDatabase>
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
        var catalog = sp.GetRequiredService<CatalogService>();
        var cases = sp.GetRequiredService<CaseService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Design Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await catalog.CreateItemAsync(ctx, $"DSN-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "P-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return created.Value.CaseId;
    }

    private static byte[] Variant(byte xor)
    {
        var copy = (byte[])PngBytes.Clone();
        copy[^1] = (byte)(copy[^1] ^ xor);
        return copy;
    }

    private static async Task<Guid> UploadAsync(
        ServiceProvider root, MembershipContext ctx, Guid? caseId, byte[] bytes,
        Guid? supersedesAssetId = null, string name = "design.png")
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
        using var content = new MemoryStream(bytes);
        var uploaded = await svc.UploadAsync(ctx, name, "image/png", bytes.Length, content, caseId,
            supersedesAssetId: supersedesAssetId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        return uploaded.Value.AssetId;
    }

    [Fact]
    public async Task Approve_Binds_Version_And_Pin_Is_Explicit()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "dsnowner", "dsnowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Design Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "s2a");

        // Real version chain: v2 supersedes v1, both linked to the case.
        var v1 = await UploadAsync(root, ctx, caseId, PngBytes);
        var v2 = await UploadAsync(root, ctx, caseId, Variant(0xFF), supersedesAssetId: v1);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignApprovalService>();
            var approved = await svc.ApproveAsync(ctx, caseId, v1, "Approved", "Margins look correct");
            Assert.True(approved.IsSuccess, approved.Error?.ToString());
            Assert.Equal(1, approved.Value.AssetVersion);

            // Approving never pins.
            var listed = await svc.ListAsync(ctx, caseId);
            Assert.True(listed.IsSuccess);
            Assert.Null(listed.Value.PinnedApprovalId);

            // Pin explicitly; repeat pin is a deterministic no-op.
            Assert.True((await svc.PinAsync(ctx, caseId, approved.Value.ApprovalId)).IsSuccess);
            Assert.True((await svc.PinAsync(ctx, caseId, approved.Value.ApprovalId)).IsSuccess);
            listed = await svc.ListAsync(ctx, caseId);
            Assert.Equal(approved.Value.ApprovalId, listed.Value.PinnedApprovalId);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignApprovalService>();
            // Resubmit path (REQ-DSN-03): approving v2 keeps v1 history; the pin still points at v1.
            var second = await svc.ApproveAsync(ctx, caseId, v2, "Approved", "Updated shade file");
            Assert.True(second.IsSuccess, second.Error?.ToString());
            Assert.Equal(2, second.Value.AssetVersion);
            var listed = await svc.ListAsync(ctx, caseId);
            Assert.Equal(2, listed.Value.Items.Count);
            Assert.Equal(2, listed.Value.Items.Select(i => i.AssetVersion).Distinct().Count());
            Assert.Single(listed.Value.Items.Where(i => i.AssetVersion == 1));

            // Move the pin, then clear it.
            Assert.True((await svc.PinAsync(ctx, caseId, second.Value.ApprovalId)).IsSuccess);
            listed = await svc.ListAsync(ctx, caseId);
            Assert.Equal(second.Value.ApprovalId, listed.Value.PinnedApprovalId);
            Assert.True((await svc.UnpinAsync(ctx, caseId)).IsSuccess);
            Assert.True((await svc.UnpinAsync(ctx, caseId)).IsSuccess);
            listed = await svc.ListAsync(ctx, caseId);
            Assert.Null(listed.Value.PinnedApprovalId);
            Assert.Equal(2, listed.Value.Items.Count);
        }

        // Timeline records the real operations.
        using (var scope = root.CreateScope())
        {
            var events = await scope.ServiceProvider.GetRequiredService<CaseService>().ListEventsAsync(ctx, caseId);
            Assert.Contains(events.Value, e => e.Action == "case.design-approved");
            Assert.Contains(events.Value, e => e.Action == "case.design-pinned");
            Assert.Contains(events.Value, e => e.Action == "case.design-unpinned");
        }
    }

    [Fact]
    public async Task Vague_Unlinked_And_Foreign_Approvals_Are_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "dsnneg", "dsnneg@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Design Neg Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "s2b");
        var otherCase = await CreateCaseAsync(root, ctx, "s2c");
        var linked = await UploadAsync(root, ctx, caseId, PngBytes);
        var loose = await UploadAsync(root, ctx, caseId, Variant(0xFF));

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignApprovalService>();
            // Vague: no asset, bad decision, short reason — all 422 validation.
            Assert.Equal("validation", (await svc.ApproveAsync(ctx, caseId, Guid.Empty, "Approved", "Fine detail")).Error!.Code);
            Assert.Equal("validation", (await svc.ApproveAsync(ctx, caseId, linked, "Maybe", "Fine detail")).Error!.Code);
            Assert.Equal("validation", (await svc.ApproveAsync(ctx, caseId, linked, "Approved", "ok")).Error!.Code);
            // Unknown case / unknown approval — blind 404s.
            Assert.Equal("not-found", (await svc.ApproveAsync(ctx, Guid.NewGuid(), linked, "Approved", "Fine detail")).Error!.Code);
            Assert.Equal("not-found", (await svc.PinAsync(ctx, caseId, Guid.NewGuid())).Error!.Code);
        }

        // Detach the file, then a decision on it is rejected (fresh scope: no stale reads).
        using (var scope = root.CreateScope())
        {
            var files = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            Assert.True((await files.DetachAsync(ctx, caseId, loose)).IsSuccess);
        }
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignApprovalService>();
            Assert.Equal("validation", (await svc.ApproveAsync(ctx, caseId, loose, "Approved", "Fine detail")).Error!.Code);
        }

        // Delete the file, then a decision on it is a blind 404 (fresh scope).
        using (var scope = root.CreateScope())
        {
            var files = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            Assert.True((await files.DeleteAsync(ctx, loose)).IsSuccess);
        }
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignApprovalService>();
            Assert.Equal("not-found", (await svc.ApproveAsync(ctx, caseId, loose, "Approved", "Fine detail")).Error!.Code);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignApprovalService>();
            // A decision on another case cannot be pinned here: the asset is not
            // linked to that case (validation), and the own-case decision cannot
            // be pinned from the other case (blind 404).
            var foreign = await svc.ApproveAsync(ctx, otherCase, linked, "Approved", "Other case decision");
            Assert.True(foreign.IsFailure);
            Assert.Equal("validation", foreign.Error!.Code);
            var own = await svc.ApproveAsync(ctx, caseId, linked, "Approved", "Own decision");
            Assert.True(own.IsSuccess, own.Error?.ToString());
            Assert.Equal("not-found", (await svc.PinAsync(ctx, otherCase, own.Value.ApprovalId)).Error!.Code);
        }

        // Cross-org case and asset ids stay blind.
        var userB = await SignupAsync(root, mail, "dsnnegb", "dsnnegb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Design Neg B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignApprovalService>();
            var ownId = (await svc.ListAsync(ctx, caseId)).Value.Items.Single().ApprovalId;
            Assert.Equal("not-found", (await svc.ApproveAsync(ctxB, caseId, linked, "Approved", "Fine detail")).Error!.Code);
            Assert.Equal("not-found", (await svc.ListAsync(ctxB, caseId)).Error!.Code);
            Assert.Equal("not-found", (await svc.PinAsync(ctxB, caseId, ownId)).Error!.Code);
        }

        // Read-only member lists but cannot decide or pin.
        var limited = ctx with { IsOwner = false, Permissions = ["cases.read"] };
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DesignApprovalService>();
            var ownId = (await svc.ListAsync(ctx, caseId)).Value.Items.Single().ApprovalId;
            Assert.True((await svc.ListAsync(limited, caseId)).IsSuccess);
            Assert.Equal("forbidden", (await svc.ApproveAsync(limited, caseId, linked, "Approved", "Fine detail")).Error!.Code);
            Assert.Equal("forbidden", (await svc.PinAsync(limited, caseId, ownId)).Error!.Code);
            Assert.Equal("forbidden", (await svc.UnpinAsync(limited, caseId)).Error!.Code);
        }
    }
}
