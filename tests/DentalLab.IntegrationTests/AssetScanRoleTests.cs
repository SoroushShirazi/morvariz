// Batch106: scan-role assignment on case↔asset links. Verbatim role allowlist,
// org-pinned blind 404s, history preserved (role is link metadata, asset untouched).

using System.Text;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Files;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AssetScanRoleTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static (ServiceProvider Root, TestMailBox Mail, TestOptions Options) New()
    {
        var options = new TestOptions();
        var root = TestServices.Build(options);
        return (root, root.GetRequiredService<TestMailBox>(), options);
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

    private static async Task<Guid> CreateCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>();
        var cases = sp.GetRequiredService<CaseService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Role Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var item = await catalog.CreateItemAsync(ctx, $"RL-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"P-RL-{suffix}", "Normal", null, null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return created.Value.CaseId;
    }

    private static async Task<Guid> UploadAsync(ServiceProvider root, MembershipContext ctx, Guid? caseId, string name)
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
        var bytes = Encoding.ASCII.GetBytes($"synthetic-scan-content-{name}");
        using var content = new MemoryStream(bytes);
        var uploaded = await svc.UploadAsync(ctx, $"{name}.txt", "text/plain", bytes.Length, content, caseId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        return uploaded.Value.AssetId;
    }

    [Fact]
    public async Task Attach_With_Role_And_List_Shows_It()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail, _) = New();
        var userId = await SignupAsync(root, mail, "roleowner1", "roleowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Role Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "R1");
        var assetId = await UploadAsync(root, ctx, null, "upper-arch");

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            Assert.True((await svc.AttachAsync(ctx, caseId, assetId, AssetScanRole.UpperArch)).IsSuccess);
            var list = await svc.ListForCaseAsync(ctx, caseId);
            Assert.True(list.IsSuccess);
            var row = Assert.Single(list.Value);
            Assert.Equal(assetId, row.AssetId);
            Assert.Equal(AssetScanRole.UpperArch, row.Role);
        }
    }

    [Fact]
    public async Task Set_Change_And_Clear_Role()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail, _) = New();
        var userId = await SignupAsync(root, mail, "roleowner2", "roleowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Role Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "R2");
        var assetId = await UploadAsync(root, ctx, caseId, "unassigned");

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            var list = await svc.ListForCaseAsync(ctx, caseId);
            Assert.True(list.IsSuccess);
            Assert.Null(Assert.Single(list.Value).Role);

            Assert.True((await svc.SetLinkRoleAsync(ctx, caseId, assetId, AssetScanRole.PreparedTooth)).IsSuccess);
            var after = await svc.ListForCaseAsync(ctx, caseId);
            Assert.Equal(AssetScanRole.PreparedTooth, Assert.Single(after.Value!).Role);

            Assert.True((await svc.SetLinkRoleAsync(ctx, caseId, assetId, AssetScanRole.Antagonist)).IsSuccess);
            var changed = await svc.ListForCaseAsync(ctx, caseId);
            Assert.Equal(AssetScanRole.Antagonist, Assert.Single(changed.Value!).Role);

            Assert.True((await svc.SetLinkRoleAsync(ctx, caseId, assetId, null)).IsSuccess);
            var cleared = await svc.ListForCaseAsync(ctx, caseId);
            Assert.Null(Assert.Single(cleared.Value!).Role);
        }
    }

    [Fact]
    public async Task Unknown_Role_Is_Rejected_And_CrossOrg_Is_Blind()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail, _) = New();
        var u1 = await SignupAsync(root, mail, "roleowner3a", "roleowner3a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "Role Lab 3a");
        var c1 = await CtxAsync(root, u1, o1);
        var u2 = await SignupAsync(root, mail, "roleowner3b", "roleowner3b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "Role Lab 3b");
        var c2 = await CtxAsync(root, u2, o2);
        var caseId = await CreateCaseAsync(root, c1, "R3");
        var assetId = await UploadAsync(root, c1, caseId, "intruder");

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            var bad = await svc.SetLinkRoleAsync(c1, caseId, assetId, "upper jaw!!");
            Assert.True(bad.IsFailure);
            Assert.Equal("validation", bad.Error!.Code);

            var otherOrg = await svc.SetLinkRoleAsync(c2, caseId, assetId, AssetScanRole.LowerArch);
            Assert.True(otherOrg.IsFailure);
            Assert.Equal("not-found", otherOrg.Error!.Code);
        }
    }
}
