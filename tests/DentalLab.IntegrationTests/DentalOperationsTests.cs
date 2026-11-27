// Batch84: dental domain tests — prescription fields, numbering, grouping,
// revision-pinned handoffs, manufacturing operations, QC observations,
// calibration records, material identity/expiry, measurement tooth context.
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Equipment;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Inventory;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class DentalOperationsTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public DentalOperationsTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private sealed record Seed(
        MembershipContext Ctx, Guid UserId, string User, Guid OrgId, Guid CaseId,
        Guid AssetId, Guid TaskId, Guid InspectionId, Guid ItemId, Guid LocationId, Guid EquipmentId);

    private static async Task<HttpClient> LoginClientAsync(ApiFactory factory, string user, Guid orgId)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", body.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        return client;
    }

    [Fact]
    public async Task Operations_And_Observations_Are_Behind_Auth()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("h1");
        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/cases/{s.CaseId}/tasks/{s.TaskId}/operations")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/cases/{s.CaseId}/inspections/{s.InspectionId}/observations")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/equipment/{s.EquipmentId}/calibration", new { })).StatusCode);
    }

    [Fact]
    public async Task CrossOrg_Operations_And_Calibration_Are_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("h2");
        var clientB = _factory.CreateClient();
        var reg = await clientB.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = "st84h2x", email = "st84h2x@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await clientB.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", "st84h2x@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var memberless = await clientB.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "st84h2x", password = Pw });
        memberless.EnsureSuccessStatusCode();
        var ml = await memberless.Content.ReadFromJsonAsync<JsonElement>();
        clientB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ml.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        var created = await clientB.PostAsJsonAsync("/api/v1/orgs", new { legalName = "Foreign Lab", timeZone = "UTC" });
        var orgB = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var scoped = _factory.CreateClient();
        var login = await scoped.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "st84h2x", password = Pw, organizationId = orgB });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        scoped.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", body.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/cases/{s.CaseId}/tasks/{s.TaskId}/operations")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/cases/{s.CaseId}/inspections/{s.InspectionId}/observations")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.PostAsJsonAsync($"/api/v1/equipment/{s.EquipmentId}/calibration", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.PostAsJsonAsync($"/api/v1/cases/{s.CaseId}/tasks/{s.TaskId}/operations", new { type = "mill" })).StatusCode);
    }

    private async Task<Seed> SeedFullAsync(string tag, bool withAsset = true)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var reg = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"st84s{tag}", email = $"st84s{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", $"st84s{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var orgs = sp.GetRequiredService<OrganizationService>();
        var orgId = (await orgs.CreateAsync(userId, $"Dental Seed {tag}", "UTC")).Value;
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        var ctx = new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            true, await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Dental Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"ST84-{tag}", "Zirconia Crown", "Crown", "unit", 10m, "USD", null);
        var group = Guid.NewGuid();
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, "P-84",
            "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 1, null, "Vita Classical", "Astra", "TX-4.0", group, "Abutment"),
             new CaseLineInput(item.Value, "12", "A2", "Zirconia", 1, null, "Vita Classical", null, null, group, "Pontic")]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await sp.GetRequiredService<CaseService>().SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await sp.GetRequiredService<CaseService>().AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        Guid assetId = Guid.Empty;
        if (withAsset)
        {
            var bytes = new byte[84 + 50];
            BitConverter.GetBytes((uint)1).CopyTo(bytes, 80);
            using var content = new MemoryStream(bytes);
            var uploaded = await sp.GetRequiredService<DigitalAssetService>()
                .UploadAsync(ctx, "arch.stl", "model/stl", bytes.Length, content, created.Value.CaseId);
            Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
            assetId = uploaded.Value.AssetId;
        }
        var task = await sp.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, created.Value.CaseId, new TaskInput("Mill bridge", null, null, null));
        Assert.True(task.IsSuccess, task.Error?.ToString());
        var inspection = await sp.GetRequiredService<ProductionService>()
            .RecordInspectionAsync(ctx, created.Value.CaseId, task.Value.TaskId, "Fail", "chipped margin");
        Assert.True(inspection.IsSuccess, inspection.Error?.ToString());
        var inv = sp.GetRequiredService<InventoryService>();
        var invItem = await inv.CreateItemAsync(ctx, $"ZRS-{tag}", "Zirconia blank", null, "Ceramic", "pc", "Ivoclar", null, "Ivoclar", "Z-98-14");
        Assert.True(invItem.IsSuccess, invItem.Error?.ToString());
        using var locScope = _factory.Services.CreateScope();
        var loc = await locScope.ServiceProvider.GetRequiredService<InventoryService>().CreateLocationAsync(ctx, $"Mill-{tag}");
        var eq = await sp.GetRequiredService<EquipmentService>()
            .RegisterAsync(ctx, $"Mill {tag}", "DWX-52D", $"SN-{tag}", "Workcell A");
        Assert.True(eq.IsSuccess, eq.Error?.ToString());
        return new Seed(ctx, userId, $"st84s{tag}", orgId, created.Value.CaseId, assetId,
            task.Value.TaskId, inspection.Value.InspectionId,
            invItem.Value.ItemId, loc.Value.LocationId, eq.Value.EquipmentId);
    }

    [Fact]
    public async Task PrescriptionFields_RoundTrip_And_Validated()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("p1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var lines = await sp.GetRequiredService<CaseService>().ListLinesAsync(s.Ctx, s.CaseId);
        Assert.True(lines.IsSuccess);
        Assert.Equal(2, lines.Value.Count);
        var abutment = lines.Value.Single(l => l.Tooth == "11");
        Assert.Equal("Vita Classical", abutment.ShadeSystem);
        Assert.Equal("Astra", abutment.ImplantSystem);
        Assert.Equal("TX-4.0", abutment.ImplantComponentRef);
        Assert.Equal("Abutment", abutment.UnitRole);
        Assert.NotNull(abutment.ProsthesisGroupId);
        var pontic = lines.Value.Single(l => l.Tooth == "12");
        Assert.Equal(pontic.ProsthesisGroupId, abutment.ProsthesisGroupId);
        Assert.Equal("Pontic", pontic.UnitRole);
        Assert.Null(pontic.ImplantSystem);
        // Overlong implant reference is rejected.
        var bad = await sp.GetRequiredService<CaseService>().AddLineAsync(s.Ctx, s.CaseId,
            new CaseLineInput(Guid.NewGuid(), "13", "A2", null, 1, null, null, new string('X', 101), null, null, null));
        Assert.NotNull(bad.Error);
    }

    [Fact]
    public async Task NumberingSystem_Stored_Explicitly()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("p2");
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var kase = await db.Cases.IgnoreQueryFilters().SingleAsync(c => c.CaseId == s.CaseId);
        Assert.Equal("FDI", kase.NumberingSystem);
    }

    [Fact]
    public async Task Handoff_Pins_Prescription_Revision()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("p3");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var cases = sp.GetRequiredService<CaseService>();
        Assert.True((await cases.ReviseAsync(s.Ctx, s.CaseId, "Shade correction", "use A3 cervical", null, null, null)).IsSuccess);
        // Revision returns the case to Submitted: re-approval is required before handoff.
        Assert.True((await cases.AcceptAsync(s.Ctx, s.CaseId)).IsSuccess);
        var svc = sp.GetRequiredService<DesignHandoffService>();
        var ok = await svc.CreateAsync(s.Ctx, s.CaseId, s.AssetId, 1, s.TaskId, null, null, 1);
        Assert.True(ok.IsSuccess, ok.Error?.ToString());
        Assert.Equal(1, ok.Value.SourceRevisionNumber);
        var missing = await svc.CreateAsync(s.Ctx, s.CaseId, s.AssetId, 1, null, null, null, 99);
        Assert.Equal("not-found", missing.Error!.Code);
    }

    [Fact]
    public async Task Operation_Lifecycle_Transitions_And_Scope()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("p4");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<ManufacturingService>();
        var created = await svc.CreateAsync(s.Ctx, s.CaseId, s.TaskId, "Mill", null);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal("Pending", created.Value.Status);
        var started = await svc.StartAsync(s.Ctx, s.CaseId, s.TaskId, created.Value.OperationId, null);
        Assert.True(started.IsSuccess, started.Error?.ToString());
        Assert.Equal("InProgress", started.Value.Status);
        Assert.NotNull(started.Value.StartedAtUtc);
        // Restart is rejected.
        Assert.Equal("conflict", (await svc.StartAsync(s.Ctx, s.CaseId, s.TaskId, created.Value.OperationId, null)).Error!.Code);
        var done = await svc.CompleteAsync(s.Ctx, s.CaseId, s.TaskId, created.Value.OperationId, "within spec", null);
        Assert.True(done.IsSuccess, done.Error?.ToString());
        Assert.Equal("Done", done.Value.Status);
        // Terminal transitions are rejected.
        Assert.Equal("conflict", (await svc.SkipAsync(s.Ctx, s.CaseId, s.TaskId, created.Value.OperationId, null)).Error!.Code);
        var listed = await svc.ListAsync(s.Ctx, s.CaseId, s.TaskId);
        Assert.Single(listed.Value);
        // Same-org foreign case is blind-404.
        using var scope2 = _factory.Services.CreateScope();
        var other = scope2.ServiceProvider.GetRequiredService<CaseService>();
        _ = other;
        Assert.Equal("not-found", (await svc.ListAsync(s.Ctx, Guid.NewGuid(), s.TaskId)).Error!.Code);
    }

    [Fact]
    public async Task Observation_Lifecycle_And_Evidence_Rules()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("p5");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<QualityObservationService>();
        var added = await svc.AddAsync(s.Ctx, s.CaseId, s.InspectionId, "Margin integrity", "continuous, no gap", "mm", "visual", "Pass", s.AssetId);
        Assert.True(added.IsSuccess, added.Error?.ToString());
        Assert.Equal("Pass", added.Value.Result);
        var listed = await svc.ListAsync(s.Ctx, s.CaseId, s.InspectionId);
        Assert.Single(listed.Value);
        // Invented result values are rejected.
        var bad = await svc.AddAsync(s.Ctx, s.CaseId, s.InspectionId, "Shade", "A2", null, null, "Perfect", null);
        Assert.Equal("validation", bad.Error!.Code);
        // Evidence must belong to the inspection's case.
        var forged = await svc.AddAsync(s.Ctx, s.CaseId, s.InspectionId, "File", "ok", null, null, null, Guid.NewGuid());
        Assert.Equal("not-found", forged.Error!.Code);
        // Suspended org blocks writes (fresh scope: no tracked Active copy).
        using var scopeSuspended = _factory.Services.CreateScope();
        var spSuspended = scopeSuspended.ServiceProvider;
        var db = spSuspended.GetRequiredService<OperationsDbContext>();
        var o = await db.Organizations.IgnoreQueryFilters().SingleAsync(x => x.OrgId == s.OrgId);
        o.Status = OrgStatus.Suspended;
        await db.SaveChangesAsync();
        var svcSuspended = spSuspended.GetRequiredService<QualityObservationService>();
        Assert.Equal("forbidden", (await svcSuspended.AddAsync(s.Ctx, s.CaseId, s.InspectionId, "X", "y", null, null, null, null)).Error!.Code);
    }

    [Fact]
    public async Task Calibration_Recorded_Without_Enforcement()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("p6");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<EquipmentService>();
        var when = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);
        var rec = await svc.RecordCalibrationAsync(s.Ctx, s.EquipmentId, when, new DateOnly(2027, 1, 15), "CERT-77");
        Assert.True(rec.IsSuccess, rec.Error?.ToString());
        Assert.Equal(when, rec.Value.LastCalibrationAt);
        Assert.Equal(new DateOnly(2027, 1, 15), rec.Value.CalibrationDueAt);
        Assert.Equal("Active", rec.Value.Status);
        // Future calibration timestamps are rejected.
        var future = await svc.RecordCalibrationAsync(s.Ctx, s.EquipmentId, DateTimeOffset.UtcNow.AddDays(30), null, null);
        Assert.Equal("validation", future.Error!.Code);
    }

    [Fact]
    public async Task Material_Identity_And_Expiry_Are_Declared()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("p7");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var inv = sp.GetRequiredService<InventoryService>();
        var updated = await inv.UpdateItemAsync(s.Ctx, s.ItemId, "Zirconia blank", null, "Ceramic", "Ivoclar", null, "Ivoclar", "Z-98-16");
        Assert.True(updated.IsSuccess, updated.Error?.ToString());
        Assert.Equal("Ivoclar", updated.Value.Manufacturer);
        Assert.Equal("Z-98-16", updated.Value.ManufacturerProductCode);
        var expiry = new DateOnly(2028, 6, 30);
        var rcv = await inv.ReceiveAsync(s.Ctx, s.ItemId, s.LocationId, 10m, "pc", "LOT-9", null, null, null, null, expiry);
        Assert.True(rcv.IsSuccess, rcv.Error?.ToString());
        Assert.Equal(expiry, rcv.Value.ExpiryDate);
        var res = await inv.ReserveAsync(s.Ctx, s.ItemId, s.LocationId, 4m, s.CaseId, s.TaskId, null, null, "LOT-9", expiry);
        Assert.True(res.IsSuccess, res.Error?.ToString());
        Assert.Equal(expiry, res.Value.ExpiryDate);
        var used = await inv.ConsumeAsync(s.Ctx, res.Value.ReservationId, 4m, null, false, null);
        Assert.True(used.IsSuccess, used.Error?.ToString());
        // Consumption propagates the declared lot expiry to the movement.
        using var scope2 = _factory.Services.CreateScope();
        var db = scope2.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var consume = await db.Set<DentalLab.Domain.Inventory.StockMovement>().IgnoreQueryFilters()
            .Where(x => x.OrgId == s.OrgId && x.Type == DentalLab.Domain.Inventory.StockMovementType.Consume)
            .OrderByDescending(x => x.CreatedAtUtc).FirstAsync();
        Assert.Equal(expiry, consume.ExpiryDate);
        Assert.Equal("LOT-9", consume.Lot);
    }

    [Fact]
    public async Task Measurement_Tooth_Is_Validated()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("p8");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<DentalLab.Application.Studio.StudioService>();
        var bad = await svc.CreateAsync(s.Ctx, s.CaseId,
            new DentalLab.Application.Studio.MeasurementInput(s.AssetId, "span", 0, 0, 0, 5, 0, 0, false, "99"));
        Assert.Equal("validation", bad.Error!.Code);
        var ok = await svc.CreateAsync(s.Ctx, s.CaseId,
            new DentalLab.Application.Studio.MeasurementInput(s.AssetId, "span", 0, 0, 0, 5, 0, 0, false, "11"));
        Assert.True(ok.IsSuccess, ok.Error?.ToString());
        Assert.Equal("11", ok.Value.Tooth);
    }

    [Fact]
    public async Task Limited_Member_Cannot_Write_Operations_Or_Observations()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("p9");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var limited = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), s.OrgId, null, false, ["tasks.read", "quality.read"], 1);
        var ops = sp.GetRequiredService<ManufacturingService>();
        Assert.Equal("forbidden", (await ops.CreateAsync(limited, s.CaseId, s.TaskId, "Mill", null)).Error!.Code);
        // Reads permitted by the limited context still work.
        Assert.True((await ops.ListAsync(limited, s.CaseId, s.TaskId)).IsSuccess);
        var obs = sp.GetRequiredService<QualityObservationService>();
        Assert.Equal("forbidden", (await obs.AddAsync(limited, s.CaseId, s.InspectionId, "X", "y", null, null, null, null)).Error!.Code);
        Assert.True((await obs.ListAsync(limited, s.CaseId, s.InspectionId)).IsSuccess);
    }
}
