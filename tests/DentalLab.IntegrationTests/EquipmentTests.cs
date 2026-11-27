// G14-S1 acceptance: registry with unique serials, explicit status transitions
// (retired terminal, reason required out-of-service), maintenance lifecycle
// with terminal closes, overdue listing from the server date, permission gates
// and blind cross-org behavior. Fresh scope per step.

using DentalLab.Application.Equipment;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Organization;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class EquipmentTests : IClassFixture<TestDatabase>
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

    [Fact]
    public async Task Registry_Lifecycle_Is_Explicit_And_Terminal()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "eqowner", "eqowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Equipment Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid machine;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            var registered = await svc.RegisterAsync(ctx, "Milling Unit 1", "Ceramill", "SN-001", "Room A");
            Assert.True(registered.IsSuccess, registered.Error?.ToString());
            Assert.Equal("Active", registered.Value.Status);
            machine = registered.Value.EquipmentId;

            // Serials are unique per organization.
            var duplicate = await svc.RegisterAsync(ctx, "Milling Unit 2", null, "SN-001", null);
            Assert.True(duplicate.IsFailure);
            Assert.Equal("conflict", duplicate.Error!.Code);
            // ...but reusable across organizations (checked below).

            var listed = await svc.ListAsync(ctx);
            Assert.True(listed.IsSuccess);
            Assert.Single(listed.Value);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            // Out-of-service needs a real reason; repeat is a deterministic no-op.
            Assert.Equal("validation", (await svc.TakeOutOfServiceAsync(ctx, machine, "ok")).Error!.Code);
            Assert.True((await svc.TakeOutOfServiceAsync(ctx, machine, "Spindle vibration, awaiting technician")).IsSuccess);
            Assert.True((await svc.TakeOutOfServiceAsync(ctx, machine, "Spindle vibration, awaiting technician")).IsSuccess);
            Assert.Equal("OutOfService", (await svc.GetAsync(ctx, machine)).Value.Status);

            Assert.True((await svc.ReturnToServiceAsync(ctx, machine)).IsSuccess);
            Assert.Equal("Active", (await svc.GetAsync(ctx, machine)).Value.Status);

            Assert.True((await svc.RetireAsync(ctx, machine, null)).IsSuccess);
            Assert.Equal("Retired", (await svc.GetAsync(ctx, machine)).Value.Status);
            // Retired is terminal in every direction.
            Assert.Equal("conflict", (await svc.ReturnToServiceAsync(ctx, machine)).Error!.Code);
            Assert.Equal("conflict", (await svc.TakeOutOfServiceAsync(ctx, machine, "Another reason here")).Error!.Code);

            // Retired equipment takes no maintenance.
            var refused = await svc.ScheduleMaintenanceAsync(ctx, machine, "Annual service", null,
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)));
            Assert.True(refused.IsFailure);
            Assert.Equal("validation", refused.Error!.Code);
        }

        // Same serial in another org is fine; cross-org ids stay blind.
        var userB = await SignupAsync(root, mail, "eqownerb", "eqownerb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Equipment Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            var other = await svc.RegisterAsync(ctxB, "Milling Unit 1", null, "SN-001", null);
            Assert.True(other.IsSuccess, other.Error?.ToString());
            Assert.Equal("not-found", (await svc.GetAsync(ctxB, machine)).Error!.Code);
            Assert.Equal("not-found", (await svc.TakeOutOfServiceAsync(ctxB, machine, "A proper reason")).Error!.Code);
        }

        // Read-only member lists but cannot mutate.
        var limited = ctx with { IsOwner = false, Permissions = ["equipment.read"] };
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            Assert.True((await svc.ListAsync(limited)).IsSuccess);
            Assert.Equal("forbidden", (await svc.RegisterAsync(limited, "X", null, "SN-X", null)).Error!.Code);
            Assert.Equal("forbidden", (await svc.TakeOutOfServiceAsync(limited, machine, "A proper reason")).Error!.Code);
            Assert.Equal("forbidden", (await svc.RetireAsync(limited, machine, null)).Error!.Code);
        }
    }

    [Fact]
    public async Task Maintenance_Closes_Terminally_And_Overdue_Lists()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "eqmaint", "eqmaint@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Maintenance Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid machine;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            machine = (await svc.RegisterAsync(ctx, "Furnace 1", null, "F-100", null)).Value.EquipmentId;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Guid overdueId, futureId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            var overdue = await svc.ScheduleMaintenanceAsync(ctx, machine, "Replace heating element", null, today.AddDays(-2));
            Assert.True(overdue.IsSuccess, overdue.Error?.ToString());
            Assert.Equal("Open", overdue.Value.Status);
            overdueId = overdue.Value.OrderId;
            var future = await svc.ScheduleMaintenanceAsync(ctx, machine, "Quarterly check", "Bring manual", today.AddDays(30));
            Assert.True(future.IsSuccess, future.Error?.ToString());
            futureId = future.Value.OrderId;

            var overdueList = await svc.ListOverdueAsync(ctx);
            Assert.True(overdueList.IsSuccess);
            Assert.Single(overdueList.Value);
            Assert.Equal(overdueId, overdueList.Value[0].OrderId);

            // Closing needs a real note; closed orders are terminal.
            Assert.Equal("validation", (await svc.CompleteMaintenanceAsync(ctx, overdueId, "ok")).Error!.Code);
            Assert.True((await svc.CompleteMaintenanceAsync(ctx, overdueId, "Element replaced and tested")).IsSuccess);
            Assert.Equal("conflict", (await svc.CompleteMaintenanceAsync(ctx, overdueId, "Again")).Error!.Code);
            Assert.Equal("conflict", (await svc.CancelMaintenanceAsync(ctx, overdueId, "Changed mind")).Error!.Code);
            Assert.True((await svc.CancelMaintenanceAsync(ctx, futureId, "Rescheduled next quarter")).IsSuccess);

            Assert.Empty((await svc.ListOverdueAsync(ctx)).Value);
            var all = await svc.ListMaintenanceAsync(ctx, machine);
            Assert.Equal(2, all.Value.Count);
        }

        // Cross-org order ids stay blind.
        var userB = await SignupAsync(root, mail, "eqmaintb", "eqmaintb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Maintenance Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<EquipmentService>();
            Assert.Equal("not-found", (await svc.CompleteMaintenanceAsync(ctxB, overdueId, "Proper note")).Error!.Code);
            Assert.Equal("not-found", (await svc.ListMaintenanceAsync(ctxB, machine)).Error!.Code);
        }
    }
}
