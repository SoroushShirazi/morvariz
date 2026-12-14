// Batch75: equipment search, org-wide maintenance queue, and equipment-asset
// links (isolated Test DB). Narrow additive contracts only; no state-machine,
// permission, or blindness changes. Synthetic fixtures only.

using DentalLab.Application.Cases;
using DentalLab.Application.Equipment;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class Batch75EquipmentTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    public Batch75EquipmentTests()
    {
    }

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

    [Fact]
    public async Task Equipment_Search_Filters_By_Text_Status_And_Location()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "eq75o", "eq75o@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Equip Lab 75");
        var ctx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            Assert.True((await svc.RegisterAsync(ctx, "Milling Unit", "Ceramill", "SN-101", "Room A")).IsSuccess);
            Assert.True((await svc.RegisterAsync(ctx, "Furnace", "Programat", "SN-102", "Room B")).IsSuccess);
            var retired = await svc.RegisterAsync(ctx, "Old Lathe", null, "SN-103", "Room A");
            Assert.True(retired.IsSuccess);
            Assert.True((await svc.RetireAsync(ctx, retired.Value.EquipmentId, null)).IsSuccess);

            var byName = await svc.SearchAsync(ctx, "mill", null, null);
            Assert.True(byName.IsSuccess);
            Assert.Single(byName.Value);

            var bySerial = await svc.SearchAsync(ctx, "SN-102", null, null);
            Assert.Single(bySerial.Value);

            var byStatus = await svc.SearchAsync(ctx, null, "Retired", null);
            Assert.Single(byStatus.Value);

            var byLocation = await svc.SearchAsync(ctx, null, null, "Room A");
            Assert.Equal(2, byLocation.Value.Count);

            var combined = await svc.SearchAsync(ctx, "SN-10", "Active", "Room B");
            Assert.Single(combined.Value);

            var miss = await svc.SearchAsync(ctx, "zzz-no-such-machine", null, null);
            Assert.Empty(miss.Value);

            var badStatus = await svc.SearchAsync(ctx, null, "Broken", null);
            Assert.Equal("validation", badStatus.Error!.Code);

            var tooLong = await svc.SearchAsync(ctx, new string('x', 101), null, null);
            Assert.Equal("validation", tooLong.Error!.Code);
        }
    }

    [Fact]
    public async Task Maintenance_Queue_Filters_By_Status_And_Due_Window()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "eq75q", "eq75q@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Queue Lab 75");
        var ctx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            var machine = await svc.RegisterAsync(ctx, "Mill Q", null, "SN-Q1", null);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            Assert.True((await svc.ScheduleMaintenanceAsync(ctx, machine.Value.EquipmentId,
                "Overdue service", null, today.AddDays(-2))).IsSuccess);
            var future = await svc.ScheduleMaintenanceAsync(ctx, machine.Value.EquipmentId,
                "Future check", null, today.AddDays(30));
            Assert.True(future.IsSuccess);
            Assert.True((await svc.CompleteMaintenanceAsync(ctx, future.Value.OrderId, "done early")).IsSuccess);

            var open = await svc.ListOrdersAsync(ctx, "Open", null, null);
            Assert.True(open.IsSuccess);
            Assert.Single(open.Value);

            var done = await svc.ListOrdersAsync(ctx, "Done", null, null);
            Assert.Single(done.Value);

            var window = await svc.ListOrdersAsync(ctx, null, today.AddDays(-5), today.AddDays(5));
            Assert.Single(window.Value);

            var badStatus = await svc.ListOrdersAsync(ctx, "Broken", null, null);
            Assert.Equal("validation", badStatus.Error!.Code);

            var badRange = await svc.ListOrdersAsync(ctx, null, today.AddDays(5), today.AddDays(-5));
            Assert.Equal("validation", badRange.Error!.Code);
        }
    }

    [Fact]
    public async Task Equipment_Search_And_Queue_Are_Blind_Cross_Org()
    {        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerA = await SignupAsync(root, mail, "eq75a", "eq75a@lab.test");
        var orgA = await CreateOrgAsync(root, ownerA, "Equip Blind A");
        var ctxA = await CtxAsync(root, ownerA, orgA);
        var ownerB = await SignupAsync(root, mail, "eq75b", "eq75b@lab.test");
        var orgB = await CreateOrgAsync(root, ownerB, "Equip Blind B");
        var ctxB = await CtxAsync(root, ownerB, orgB);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            var machine = await svc.RegisterAsync(ctxA, "Secret Mill", null, "SN-SECRET", "Vault");
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            Assert.True((await svc.ScheduleMaintenanceAsync(ctxA, machine.Value.EquipmentId,
                "Secret service", null, today.AddDays(-1))).IsSuccess);

            var search = await svc.SearchAsync(ctxB, "Secret", null, null);
            Assert.True(search.IsSuccess);
            Assert.Empty(search.Value);

            var queue = await svc.ListOrdersAsync(ctxB, null, null, null);
            Assert.True(queue.IsSuccess);
            Assert.Empty(queue.Value);

            var get = await svc.GetAsync(ctxB, machine.Value.EquipmentId);
            Assert.Equal("not-found", get.Error!.Code);
        }
    }

    [Fact]
    public async Task Equipment_Asset_Links_Are_Explicit_Duplicate_Safe_And_Blind()    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerA = await SignupAsync(root, mail, "eq75d", "eq75d@lab.test");
        var orgA = await CreateOrgAsync(root, ownerA, "Equip Docs A");
        var ctxA = await CtxAsync(root, ownerA, orgA);
        var ownerB = await SignupAsync(root, mail, "eq75e", "eq75e@lab.test");
        var orgB = await CreateOrgAsync(root, ownerB, "Equip Docs B");
        var ctxB = await CtxAsync(root, ownerB, orgB);

        Guid machineId;
        Guid assetId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var svc = sp.GetRequiredService<EquipmentService>();
            var machine = await svc.RegisterAsync(ctxA, "Doc Mill", null, "SN-DOC", null);
            machineId = machine.Value.EquipmentId;
            using var content = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("manual text"));
            var up = await sp.GetRequiredService<DigitalAssetService>()
                .UploadAsync(ctxA, "manual-a.txt", "text/plain", 11, content, null);
            Assert.True(up.IsSuccess, up.Error?.ToString());
            assetId = up.Value.AssetId;

            Assert.True((await svc.LinkAssetAsync(ctxA, machineId, assetId)).IsSuccess);
            var dup = await svc.LinkAssetAsync(ctxA, machineId, assetId);
            Assert.Equal("conflict", dup.Error!.Code);

            var docs = await svc.ListAssetsAsync(ctxA, machineId);
            Assert.True(docs.IsSuccess);
            var doc = Assert.Single(docs.Value);
            Assert.Equal("manual-a.txt", doc.FileName);
            Assert.Equal(11, doc.SizeBytes);
        }

        // Cross-org: blind on both directions.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            Assert.Equal("not-found", (await svc.LinkAssetAsync(ctxB, machineId, assetId)).Error!.Code);
            var missing = await svc.ListAssetsAsync(ctxB, machineId);
            Assert.True(missing.IsFailure);
            Assert.Equal("not-found", missing.Error!.Code);
            var machineB = await svc.RegisterAsync(ctxB, "Other Mill", null, "SN-OTHER", null);
            Assert.Equal("not-found",
                (await svc.LinkAssetAsync(ctxB, machineB.Value.EquipmentId, assetId)).Error!.Code);
        }

        // Unlink removes the row; relink works; second unlink is blind 404.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            Assert.True((await svc.UnlinkAssetAsync(ctxA, machineId, assetId)).IsSuccess);
            Assert.Empty((await svc.ListAssetsAsync(ctxA, machineId)).Value);
            Assert.True((await svc.LinkAssetAsync(ctxA, machineId, assetId)).IsSuccess);
            Assert.Equal("not-found", (await svc.UnlinkAssetAsync(ctxA, machineId, Guid.NewGuid())).Error!.Code);
        }
    }
}
