// INV-1 service-level acceptance: items, locations, ledger, balances, reservations,
// consumption/waste/release, transfers, adjustments, idempotency, concurrency,
// tenant isolation, permissions, audit. Every test starts reset.
// HTTP particle behavior is covered by the inventory E2E (Journey I).

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class InventoryTests : IClassFixture<TestDatabase>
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
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Error?.Code);
        await auth.RequestEmailConfirmationAsync(email,
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var ms = sp.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static async Task<(Guid ClinicId, Guid ItemId, Guid CaseId, Guid TaskId)> CaseFixturesAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<CatalogService>();
        var cases = sp.GetRequiredService<CaseService>();
        var production = sp.GetRequiredService<ProductionService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Inv Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess);
        var item = await catalog.CreateItemAsync(ctx, $"INV-{suffix}", "Zirconia Crown", "Crown",
            "unit", 120m, "USD", null);
        Assert.True(item.IsSuccess);
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"INV-PAT-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Value.ToString());
        var caseId = created.Value.CaseId;
        Assert.True((await cases.SubmitAsync(ctx, caseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, caseId)).IsSuccess);
        var task = await production.CreateTaskAsync(ctx, caseId,
            new TaskInput("Mill coping", null, ctx.MembershipId, null));
        Assert.True(task.IsSuccess, task.Error?.ToString());
        return (clinic.Value, item.Value, caseId, task.Value.TaskId);
    }

    private static async Task<(Guid ItemId, Guid LocationId)> StockFixturesAsync(
        ServiceProvider root, MembershipContext ctx, string sku, decimal onHand = 100m)
    {
        using var scope = root.CreateScope();
        var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
        var item = await inv.CreateItemAsync(ctx, sku, $"Material {sku}", null, "Ceramic", "g", null, 10m);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var location = await inv.CreateLocationAsync(ctx, $"Main {sku}");
        Assert.True(location.IsSuccess, location.Error?.ToString());
        var received = await inv.ReceiveAsync(ctx, item.Value.ItemId, location.Value.LocationId,
            onHand, null, null, null, null, null, null);
        Assert.True(received.IsSuccess, received.Error?.ToString());
        return (item.Value.ItemId, location.Value.LocationId);
    }

    private static InventoryService Inv(ServiceProvider root)
    {
        var scope = root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<InventoryService>();
    }

    private static async Task RunRelayAsync(ServiceProvider root)
    {
        using var scope = root.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
    }

    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }
    private static void Ok(DentalLab.Domain.Common.Result r) =>
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    private static void FailCode(DentalLab.Domain.Common.Result r, string code)
    {
        Assert.True(r.IsFailure);
        Assert.Equal(code, r.Error!.Code);
    }
    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure);
        Assert.Equal(code, r.Error!.Code);
    }

    [Fact]
    public async Task Items_Lifecycle_Sku_Unique_Unit_Closed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner1", "invowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var inv = Inv(root);

        var created = Ok(await inv.CreateItemAsync(ctx, "ZR-01", "Zirconia blank", null, "Ceramic", "pc", "Acme", 5m));
        Assert.Equal("pc", created.Unit);
        FailCode(await inv.CreateItemAsync(ctx, "ZR-01", "Dupe", null, "Ceramic", "pc", null, null), "conflict");
        FailCode(await inv.CreateItemAsync(ctx, "ZR-02", "Bad unit", null, "Ceramic", "ounce", null, null), "validation");
        FailCode(await inv.CreateItemAsync(ctx, "ZR-03", "Neg threshold", null, "Ceramic", "g", null, -1m), "validation");

        var updated = Ok(await inv.UpdateItemAsync(ctx, created.ItemId, "Zirconia blank 98mm", "98mm disc", "Ceramic", "Acme", 8m));
        Assert.Equal("Zirconia blank 98mm", updated.Name);
        Assert.Equal("pc", updated.Unit);
        Ok(await inv.SetItemActiveAsync(ctx, created.ItemId, false));
        var fetched = Ok(await inv.GetItemAsync(ctx, created.ItemId));
        Assert.False(fetched.IsActive);
        var search = Ok(await inv.SearchItemsAsync(ctx, "ZR-0", null, null, 1, 50));
        Assert.Equal(1, search.Total);
    }

    [Fact]
    public async Task Deactivate_Blocked_By_Active_Reservation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner2", "invowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, _, caseId, taskId) = await CaseFixturesAsync(root, ctx, "d1");
        var (itemId, locationId) = await StockFixturesAsync(root, ctx, "ZR-D1");
        var inv = Inv(root);

        var reservation = Ok(await inv.ReserveAsync(ctx, itemId, locationId, 10m, caseId, taskId, null, null));
        FailCode(await inv.SetItemActiveAsync(ctx, itemId, false), "conflict");
        Ok(await inv.ReleaseAsync(ctx, reservation.ReservationId, null));
        Ok(await inv.SetItemActiveAsync(ctx, itemId, false));
        // Inactive items refuse new stock operations.
        FailCode(await inv.ReceiveAsync(ctx, itemId, locationId, 5m, null, null, null, null, null, null), "validation");
        FailCode(await inv.ReserveAsync(ctx, itemId, locationId, 5m, caseId, taskId, null, null), "validation");
    }

    [Fact]
    public async Task Opening_Balance_Once_Then_Adjustments_Compensate()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner3", "invowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var inv = Inv(root);
        var item = Ok(await inv.CreateItemAsync(ctx, "ZR-O1", "Opener", null, "Ceramic", "g", null, null));
        var location = Ok(await inv.CreateLocationAsync(ctx, "Main O1"));

        Ok(await inv.OpenBalanceAsync(ctx, item.ItemId, location.LocationId, 50m, null));
        FailCode(await inv.OpenBalanceAsync(ctx, item.ItemId, location.LocationId, 10m, null), "conflict");
        FailCode(await inv.AdjustAsync(ctx, item.ItemId, location.LocationId, 0m, "no-op", null), "validation");
        FailCode(await inv.AdjustAsync(ctx, item.ItemId, location.LocationId, 5m, "x", null), "validation");
        Ok(await inv.AdjustAsync(ctx, item.ItemId, location.LocationId, -8m, "cycle count short", null));

        var balances = Ok(await inv.BalancesAsync(ctx, item.ItemId, location.LocationId));
        var balance = Assert.Single(balances);
        Assert.Equal(42m, balance.OnHand);
        Assert.Equal(42m, balance.Available);
        // History is append-only: opening + adjustment both present, nothing edited.
        var history = Ok(await inv.ListMovementsAsync(ctx, item.ItemId, location.LocationId, null, null, null, 1, 50));
        Assert.Equal(2, history.Total);
        Assert.Contains(history.Items, m => m.Type == "Opening");
        Assert.Contains(history.Items, m => m.Type == "Adjust" && m.Quantity == -8m);
    }

    [Fact]
    public async Task Receipt_Posts_Idempotently_With_Cost_Record()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner4", "invowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var inv = Inv(root);
        var item = Ok(await inv.CreateItemAsync(ctx, "ZR-R1", "Receipt item", null, "Ceramic", "kg", null, null));
        var location = Ok(await inv.CreateLocationAsync(ctx, "Main R1"));

        FailCode(await inv.ReceiveAsync(ctx, item.ItemId, location.LocationId, 0m, null, null, null, null, null, null), "validation");
        FailCode(await inv.ReceiveAsync(ctx, item.ItemId, location.LocationId, 5m, "g", null, null, null, null, null), "validation");
        FailCode(await inv.ReceiveAsync(ctx, item.ItemId, location.LocationId, 5m, null, null, 3m, null, null, null), "validation");

        var first = Ok(await inv.ReceiveAsync(ctx, item.ItemId, location.LocationId, 5m, "kg",
            "LOT-9", 12.5m, "USD", "PO-77", "recv-1"));
        Assert.Equal(12.5m, first.UnitCost);
        Assert.Equal("USD", first.Currency);
        Assert.Equal("LOT-9", first.Lot);
        var replay = Ok(await inv.ReceiveAsync(ctx, item.ItemId, location.LocationId, 5m, "kg",
            "LOT-9", 12.5m, "USD", "PO-77", "recv-1"));
        Assert.Equal(first.MovementId, replay.MovementId);

        var balances = Ok(await inv.BalancesAsync(ctx, item.ItemId, location.LocationId));
        Assert.Equal(5m, Assert.Single(balances).OnHand);
    }

    [Fact]
    public async Task Reserve_Consume_Waste_Release_Lifecycle()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner5", "invowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, _, caseId, taskId) = await CaseFixturesAsync(root, ctx, "r1");
        var (itemId, locationId) = await StockFixturesAsync(root, ctx, "ZR-RC1");
        var inv = Inv(root);

        var reservation = Ok(await inv.ReserveAsync(ctx, itemId, locationId, 40m, caseId, taskId, "op-r1", null));
        Assert.Equal("Active", reservation.Status);
        Assert.Equal(40m, reservation.RemainingQty);

        var balances = Ok(await inv.BalancesAsync(ctx, itemId, locationId));
        var balance = Assert.Single(balances);
        Assert.Equal(100m, balance.OnHand);
        Assert.Equal(40m, balance.Reserved);
        Assert.Equal(60m, balance.Available);

        // Partial consumption keeps the remainder active.
        var afterConsume = Ok(await inv.ConsumeAsync(ctx, reservation.ReservationId, 25m, null, false, "op-c1"));
        Assert.Equal(15m, afterConsume.RemainingQty);
        Assert.Equal("Active", afterConsume.Status);
        // Over-consumption is rejected.
        FailCode(await inv.ConsumeAsync(ctx, reservation.ReservationId, 16m, null, false, null), "validation");
        // Waste requires a reason.
        FailCode(await inv.ConsumeAsync(ctx, reservation.ReservationId, 5m, null, true, null), "validation");
        var afterWaste = Ok(await inv.ConsumeAsync(ctx, reservation.ReservationId, 5m, "chipped edge", true, null));
        Assert.Equal(10m, afterWaste.RemainingQty);
        // Release frees the remainder.
        var released = Ok(await inv.ReleaseAsync(ctx, reservation.ReservationId, "job done"));
        Assert.Equal("Released", released.Status);
        Assert.Equal(0m, released.RemainingQty);
        FailCode(await inv.ConsumeAsync(ctx, reservation.ReservationId, 1m, null, false, null), "conflict");
        FailCode(await inv.ReleaseAsync(ctx, reservation.ReservationId, null), "conflict");

        var final = Ok(await inv.BalancesAsync(ctx, itemId, locationId));
        var fin = Assert.Single(final);
        Assert.Equal(70m, fin.OnHand);
        Assert.Equal(0m, fin.Reserved);
        Assert.Equal(70m, fin.Available);
    }

    [Fact]
    public async Task Reserve_Rejects_Ineligible_References()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner6", "invowner6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, _, caseId, taskId) = await CaseFixturesAsync(root, ctx, "r2");
        var (itemId, locationId) = await StockFixturesAsync(root, ctx, "ZR-RC2");
        var inv = Inv(root);

        FailCode(await inv.ReserveAsync(ctx, itemId, locationId, 200m, caseId, taskId, null, null), "validation");
        FailCode(await inv.ReserveAsync(ctx, Guid.NewGuid(), locationId, 5m, caseId, taskId, null, null), "not-found");
        FailCode(await inv.ReserveAsync(ctx, itemId, locationId, 5m, Guid.NewGuid(), null, null, null), "not-found");
        FailCode(await inv.ReserveAsync(ctx, itemId, locationId, 5m, null, Guid.NewGuid(), null, null), "not-found");

        // Draft case: no snapshots, no production — no materials.
        Guid draftId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var crm = sp.GetRequiredService<CrmService>();
            var catalog = sp.GetRequiredService<CatalogService>();
            var cases = sp.GetRequiredService<CaseService>();
            var clinic = await crm.CreateClinicAsync(ctx, "Draft Clinic", null, null, null, null, null, true, null);
            var item = await catalog.CreateItemAsync(ctx, "DR-1", "Crown", "Crown", "unit", 10m, "USD", null);
            var created = await cases.CreateAsync(ctx, clinic.Value, null, "DREF", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
                [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
            draftId = created.Value.CaseId;
        }
        FailCode(await inv.ReserveAsync(ctx, itemId, locationId, 5m, draftId, null, null, null), "conflict");

        // Task from another case is rejected.
        var (_, _, caseB, _) = await CaseFixturesAsync(root, ctx, "r2b");
        Guid taskB;
        using (var scope = root.CreateScope())
        {
            var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
            taskB = (await production.CreateTaskAsync(ctx, caseB, new TaskInput("Other", null, null, null))).Value.TaskId;
        }
        FailCode(await inv.ReserveAsync(ctx, itemId, locationId, 5m, caseId, taskB, null, null), "validation");

        // Completed task is rejected.
        using (var scope = root.CreateScope())
        {
            var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var cancelled = await production.CancelTaskAsync(ctx, taskId);
            Assert.True(cancelled.IsSuccess, cancelled.Error?.ToString());
        }
        // Fresh service scope: the shared helper's DbContext would otherwise hand back the
        // tracked pre-cancel task (production resolves a new scope per request too).
        inv = Inv(root);
        FailCode(await inv.ReserveAsync(ctx, itemId, locationId, 5m, caseId, taskId, null, null), "conflict");
    }

    [Fact]
    public async Task Concurrent_Reservations_Cannot_Overallocate()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner7", "invowner7@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 7");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, _, caseId, taskId) = await CaseFixturesAsync(root, ctx, "r3");
        var (itemId, locationId) = await StockFixturesAsync(root, ctx, "ZR-RC3");

        // Two reservations of 60 against 100 available race: at most one may land.
        var attempts = await Task.WhenAll(
            Task.Run(async () =>
            {
                using var scope = root.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<InventoryService>()
                    .ReserveAsync(ctx, itemId, locationId, 60m, caseId, taskId, "race-a", null);
            }),
            Task.Run(async () =>
            {
                using var scope = root.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<InventoryService>()
                    .ReserveAsync(ctx, itemId, locationId, 60m, caseId, taskId, "race-b", null);
            }));

        Assert.Equal(1, attempts.Count(a => a.IsSuccess));
        Assert.Equal(1, attempts.Count(a => a.IsFailure));
        var loser = attempts.Single(a => a.IsFailure);
        Assert.True(loser.Error!.Code is "conflict" or "validation", loser.Error.ToString());

        var balances = Ok(await Inv(root).BalancesAsync(ctx, itemId, locationId));
        var balance = Assert.Single(balances);
        Assert.Equal(100m, balance.OnHand);
        Assert.Equal(60m, balance.Reserved);
        Assert.Equal(40m, balance.Available);
    }

    [Fact]
    public async Task Transfer_Moves_OnHand_Between_Locations()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner8", "invowner8@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 8");
        var ctx = await CtxAsync(root, userId, orgId);
        var inv = Inv(root);
        var item = Ok(await inv.CreateItemAsync(ctx, "ZR-T1", "Transfer item", null, "Ceramic", "g", null, null));
        var main = Ok(await inv.CreateLocationAsync(ctx, "Main T1"));
        var bench = Ok(await inv.CreateLocationAsync(ctx, "Bench T1"));
        Ok(await inv.ReceiveAsync(ctx, item.ItemId, main.LocationId, 50m, null, null, null, null, null, null));

        FailCode(await inv.TransferAsync(ctx, item.ItemId, main.LocationId, main.LocationId, 10m, null), "validation");
        FailCode(await inv.TransferAsync(ctx, item.ItemId, main.LocationId, bench.LocationId, 60m, null), "validation");
        var moved = Ok(await inv.TransferAsync(ctx, item.ItemId, main.LocationId, bench.LocationId, 20m, "tx-1"));
        Assert.NotEqual(moved.Out.MovementId, moved.In.MovementId);

        var balances = Ok(await inv.BalancesAsync(ctx, item.ItemId, null));
        Assert.Equal(2, balances.Count);
        Assert.Equal(30m, balances.Single(b => b.LocationId == main.LocationId).OnHand);
        Assert.Equal(20m, balances.Single(b => b.LocationId == bench.LocationId).OnHand);
    }

    [Fact]
    public async Task Rework_Task_Consumes_Without_Double_Counting()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner9", "invowner9@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 9");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, _, caseId, taskId) = await CaseFixturesAsync(root, ctx, "r4");
        var (itemId, locationId) = await StockFixturesAsync(root, ctx, "ZR-RC4");
        var inv = Inv(root);

        Guid reworkId;
        using (var scope = root.CreateScope())
        {
            var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var failed = await production.RecordInspectionAsync(ctx, caseId, taskId, "Fail", "Porosity.");
            Assert.True(failed.IsSuccess, failed.Error?.ToString());
            var rework = await production.CreateReworkAsync(ctx, caseId, failed.Value.InspectionId,
                new TaskInput("Repress coping", null, ctx.MembershipId, null));
            Assert.True(rework.IsSuccess, rework.Error?.ToString());
            reworkId = rework.Value.TaskId;
        }

        var reservation = Ok(await inv.ReserveAsync(ctx, itemId, locationId, 30m, caseId, reworkId, null, null));
        var consumed = Ok(await inv.ConsumeAsync(ctx, reservation.ReservationId, 30m, null, false, null));
        Assert.Equal("Consumed", consumed.Status);
        // The same reservation cannot be consumed twice through any transition.
        FailCode(await inv.ConsumeAsync(ctx, reservation.ReservationId, 1m, null, false, null), "conflict");

        var usage = Ok(await inv.ListMovementsAsync(ctx, null, null, caseId, null, null, 1, 50));
        Assert.Contains(usage.Items, m => m.Type == "Reserve" && m.TaskId == reworkId);
        Assert.Contains(usage.Items, m => m.Type == "Consume" && m.TaskId == reworkId);
    }

    [Fact]
    public async Task Direct_Consume_Against_Task_Works()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner10", "invowner10@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 10");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, _, caseId, taskId) = await CaseFixturesAsync(root, ctx, "r5");
        var (itemId, locationId) = await StockFixturesAsync(root, ctx, "ZR-RC5");
        var inv = Inv(root);

        var movement = Ok(await inv.ConsumeDirectAsync(ctx, itemId, locationId, 15m, taskId, null, false, null));
        Assert.Equal("Consume", movement.Type);
        Assert.Equal(-15m, movement.Quantity);
        var balances = Ok(await inv.BalancesAsync(ctx, itemId, locationId));
        Assert.Equal(85m, Assert.Single(balances).OnHand);
        FailCode(await inv.ConsumeDirectAsync(ctx, itemId, locationId, 90m, taskId, null, false, null), "validation");
        FailCode(await inv.ConsumeDirectAsync(ctx, itemId, locationId, 5m, taskId, null, true, null), "validation");
        Ok(await inv.ConsumeDirectAsync(ctx, itemId, locationId, 5m, taskId, "support sprue", true, null));
    }

    private static async Task<MembershipContext> ClerkCtxAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx, Guid orgId, string email)
    {
        using (var scope = root.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<IRoleStore>();
            var memberRole = (await roles.ListByOrgAsync(orgId)).Single(r => r.Name == "Member");
            var memberships = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var invited = await memberships.InviteAsync(ownerCtx, email, [memberRole.RoleId]);
            Assert.True(invited.IsSuccess, invited.Error?.ToString());
        }
        using (var scope = root.CreateScope())
        {
            var memberships = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var accepted = await memberships.AcceptAsync(mail.GetToken("invite", email), "clerk", Pw);
            Assert.True(accepted.IsSuccess, accepted.Error?.ToString());
        }
        using var userScope = root.CreateScope();
        var ms = userScope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var user = await userScope.ServiceProvider.GetRequiredService<IUserAccounts>().FindByEmailAsync(email);
        Assert.NotNull(user);
        var m = await ms.FindActiveAsync(user!.UserId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    [Fact]
    public async Task Member_Without_Inventory_Permissions_IsForbidden()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner11", "invowner11@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 11");
        var owner = await CtxAsync(root, userId, orgId);
        var (_, _, caseId, taskId) = await CaseFixturesAsync(root, owner, "r6");
        var (itemId, locationId) = await StockFixturesAsync(root, owner, "ZR-RC6");

        var clerk = await ClerkCtxAsync(root, mail, owner, orgId, "clerk11@lab.test");
        Assert.False(clerk.IsOwner);
        FailCode(await Inv(root).CreateItemAsync(clerk, "X", "Nope", null, "Ceramic", "pc", null, null), "forbidden");
        FailCode(await Inv(root).ReceiveAsync(clerk, itemId, locationId, 5m, null, null, null, null, null, null), "forbidden");
        FailCode(await Inv(root).AdjustAsync(clerk, itemId, locationId, 5m, "hostile", null), "forbidden");
        FailCode(await Inv(root).ReserveAsync(clerk, itemId, locationId, 5m, caseId, taskId, null, null), "forbidden");
        FailCode(await Inv(root).ConsumeDirectAsync(clerk, itemId, locationId, 5m, taskId, null, false, null), "forbidden");
        FailCode(await Inv(root).GetItemAsync(clerk, itemId), "forbidden");
        FailCode(await Inv(root).BalancesAsync(clerk, null, null), "forbidden");
    }

    [Fact]
    public async Task CrossOrganization_Access_IsBlind_NotFound()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "invownerA", "invownerA@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Inv Lab A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var (_, _, caseA, taskA) = await CaseFixturesAsync(root, ctxA, "rA");
        var (itemA, locA) = await StockFixturesAsync(root, ctxA, "ZR-RCA");
        var inv = Inv(root);
        var reservation = Ok(await inv.ReserveAsync(ctxA, itemA, locA, 10m, caseA, taskA, null, null));

        var userB = await SignupAsync(root, mail, "invownerB", "invownerB@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Inv Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);

        FailCode(await inv.GetItemAsync(ctxB, itemA), "not-found");
        FailCode(await inv.GetReservationAsync(ctxB, reservation.ReservationId), "not-found");
        FailCode(await inv.ReceiveAsync(ctxB, itemA, locA, 5m, null, null, null, null, null, null), "not-found");
        FailCode(await inv.ReserveAsync(ctxB, itemA, locA, 5m, caseA, taskA, null, null), "not-found");
        var search = Ok(await inv.SearchItemsAsync(ctxB, null, null, null, 1, 50));
        Assert.Equal(0, search.Total);
        var balances = Ok(await inv.BalancesAsync(ctxB, null, null));
        Assert.Empty(balances);
        var movements = Ok(await inv.ListMovementsAsync(ctxB, null, null, null, null, null, 1, 50));
        Assert.Equal(0, movements.Total);
        // Case-scoped history from another org is blind, never empty200-with-a-hint.
        FailCode(await inv.ListMovementsAsync(ctxB, null, null, caseA, null, null, 1, 50), "not-found");
    }

    [Fact]
    public async Task Inventory_Operations_Are_Audited()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "invowner12", "invowner12@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inv Lab 12");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, _, caseId, taskId) = await CaseFixturesAsync(root, ctx, "r7");
        var (itemId, locationId) = await StockFixturesAsync(root, ctx, "ZR-RC7");
        var inv = Inv(root);

        var reservation = Ok(await inv.ReserveAsync(ctx, itemId, locationId, 20m, caseId, taskId, null, null));
        Ok(await inv.ConsumeAsync(ctx, reservation.ReservationId, 12m, null, false, null));
        Ok(await inv.ReleaseAsync(ctx, reservation.ReservationId, "remainder"));

        await RunRelayAsync(root);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var actions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.TenantId == orgId && (a.ResourceKind == "reservation" || a.ResourceKind == "stock-movement" || a.ResourceKind == "inventory-item"))
                .Select(a => a.Action).ToListAsync();
            Assert.Contains("inventory.reserved", actions);
            Assert.Contains("inventory.consumed", actions);
            Assert.Contains("inventory.released", actions);
        }
    }

    [Fact]
    public async Task Lot_Flows_From_Receipt_Through_Reserve_To_Consume_And_Traces()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "lotowner1", "lotowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Lot Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, _, caseId, taskId) = await CaseFixturesAsync(root, ctx, "lot1");
        var inv = Inv(root);
        var stock = Ok(await inv.CreateItemAsync(ctx, "LOT-1", "Lot Powder", null, "Ceramic", "g", null, null));
        var loc = Ok(await inv.CreateLocationAsync(ctx, "Lot Shelf"));
        var receipt = Ok(await inv.ReceiveAsync(ctx, stock.ItemId, loc.LocationId, 100m, "g", "BATCH-7", null, null, null, null));
        Assert.Equal("BATCH-7", receipt.Lot);

        // Unreceived lots are rejected at reserve time (grounded traceability).
        FailCode(await inv.ReserveAsync(ctx, stock.ItemId, loc.LocationId, 10m, caseId, taskId, null, null, "GHOST-9"), "validation");
        var reservation = Ok(await inv.ReserveAsync(ctx, stock.ItemId, loc.LocationId, 10m, caseId, taskId, null, null, "BATCH-7"));
        Assert.Equal("BATCH-7", reservation.Lot);

        var consumed = Ok(await inv.ConsumeAsync(ctx, reservation.ReservationId, 4m, null, false, null));
        Assert.Equal(6m, consumed.RemainingQty);

        var trace = Ok(await inv.TraceLotAsync(ctx, stock.ItemId, "BATCH-7"));
        Assert.Equal("BATCH-7", trace.Lot);
        Assert.Single(trace.Receipts);
        Assert.Equal(100m, trace.Receipts[0].Quantity);
        var use = Assert.Single(trace.Consumptions);
        Assert.Equal(-4m, use.Quantity);
        Assert.Equal(caseId, use.CaseId);

        // Unknown lots trace empty (honest absence, not an error).
        var empty = Ok(await inv.TraceLotAsync(ctx, stock.ItemId, "NEVER-1"));
        Assert.Empty(empty.Receipts);
        Assert.Empty(empty.Consumptions);

        // Cross-org trace is blind.
        var other = await SignupAsync(root, mail, "lotowner1b", "lotowner1b@lab.test");
        var orgB = await CreateOrgAsync(root, other, "Lot Lab 1B");
        var ctxB = await CtxAsync(root, other, orgB);
        FailCode(await inv.TraceLotAsync(ctxB, stock.ItemId, "BATCH-7"), "not-found");
    }

    [Fact]
    public async Task RecallImpact_ReadsAffectedCasesAndConsumptionFromTheLedger()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "lotowner2", "lotowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Lot Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, _, caseId, taskId) = await CaseFixturesAsync(root, ctx, "lot2");
        var inv = Inv(root);
        var stock = Ok(await inv.CreateItemAsync(ctx, "REC-1", "Recall powder", null, "Ceramic", "g", null, null));
        var loc = Ok(await inv.CreateLocationAsync(ctx, "Recall shelf"));
        var receipt = Ok(await inv.ReceiveAsync(ctx, stock.ItemId, loc.LocationId, 20m, "g",
            "REC-LOT", null, null, null, null));
        var reservation = Ok(await inv.ReserveAsync(ctx, stock.ItemId, loc.LocationId, 20m,
            caseId, taskId, null, null, "REC-LOT"));
        Ok(await inv.ConsumeAsync(ctx, reservation.ReservationId, 12m, null, false, null));

        using var scope = root.CreateScope();
        var intel = scope.ServiceProvider.GetRequiredService<InventoryIntelligenceService>();
        var impact = await intel.GetRecallImpactAsync(ctx, receipt.LotId!.Value);
        Assert.True(impact.IsSuccess, impact.Error?.ToString());
        // No MaterialIssue row exists for this path: the Consume movement is the proof.
        Assert.Empty(impact.Value.Issues);
        Assert.Equal(12m, impact.Value.Consumed);
        Assert.Contains(caseId, impact.Value.CaseIds);
        Assert.NotEmpty(impact.Value.CaseNumbers);

        var forward = await intel.TraceForwardAsync(ctx, receipt.LotId!.Value);
        Assert.True(forward.IsSuccess);
        Assert.Contains(caseId, forward.Value.CaseIds);
        Assert.Contains(forward.Value.Movements, m => m.Type == "Consume" && m.CaseId == caseId);
    }

    [Fact]
    public async Task LotlessAdjustAndTransferFollowTheItemsSingleLot()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "lotowner3", "lotowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Lot Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var inv = Inv(root);
        var stock = Ok(await inv.CreateItemAsync(ctx, "AUTO-1", "Untracked powder", null, "Ceramic", "g", null, null));
        var main = Ok(await inv.CreateLocationAsync(ctx, "Auto main"));
        var bench = Ok(await inv.CreateLocationAsync(ctx, "Auto bench"));
        var receipt = Ok(await inv.ReceiveAsync(ctx, stock.ItemId, main.LocationId, 100m, "g",
            "AUTO-LOT", null, null, null, null));

        // Neither call names a lot; both must land on the item's only lot instead of
        // opening a phantom "no lot" bucket that a later count would adjust again.
        var moved = Ok(await inv.TransferAsync(ctx, stock.ItemId, main.LocationId, bench.LocationId, 25m, null));
        Assert.Equal("AUTO-LOT", moved.Out.Lot);
        Assert.Equal("AUTO-LOT", moved.In.Lot);
        var adjusted = Ok(await inv.AdjustAsync(ctx, stock.ItemId, main.LocationId, 15m, "count correction", null));
        Assert.Equal("AUTO-LOT", adjusted.Lot);
        Assert.Equal(15m, adjusted.Quantity);
        Assert.Equal(receipt.LotId, adjusted.LotId);

        using var scope = root.CreateScope();
        var movements = scope.ServiceProvider.GetRequiredService<IStockMovementStore>();
        var rows = await movements.PhysicalQuantitiesAsync(orgId, main.LocationId, stock.ItemId, null);
        var only = Assert.Single(rows);
        Assert.Equal(receipt.LotId, only.LotId);
        Assert.Equal(90m, only.Quantity); // 100 − 25 transferred out + 15 adjusted

        var counts = scope.ServiceProvider.GetRequiredService<InventoryCountService>();
        var count = Ok(await counts.CreateCountAsync(ctx, main.LocationId, stock.ItemId, null, false, null));
        Assert.Single(count.Lines);
        Assert.Equal(receipt.LotId, count.Lines[0].LotId);
        Assert.Equal(90m, count.Lines[0].ExpectedQuantity);
    }
}
