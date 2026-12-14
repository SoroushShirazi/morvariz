// Batch87: quality + genealogy tests — template versioning, NCR lifecycle
// grounded in failed inspections, investigation/CAPA segregation, holds,
// impact queries over proven links only, metrics definitions, and the
// HTTP auth matrix.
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
using DentalLab.Application.Integration;
using DentalLab.Application.Inventory;
using DentalLab.Application.Quality;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ProductGenealogyTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public ProductGenealogyTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private sealed record Seed(
        MembershipContext Ctx, Guid OrgId, Guid CaseId, Guid AssetId, Guid TaskId,
        Guid OperationId, Guid HandoffId, Guid InspectionId, Guid TemplateId,
        Guid EquipmentId, Guid ItemId, Guid MovementId);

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

    private async Task<Seed> SeedFullAsync(string tag)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var reg = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"st87s{tag}", email = $"st87s{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", $"st87s{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var orgs = sp.GetRequiredService<OrganizationService>();
        var orgId = (await orgs.CreateAsync(userId, $"Quality Seed {tag}", "UTC")).Value;
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        var ctx = new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            true, await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Genealogy Clinic {tag}", null, null, null, null, null, true, null);
        var catalogItem = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"G87-{tag}", "Genealogy Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, $"Q-{tag}",
            "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(catalogItem.Value, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await sp.GetRequiredService<CaseService>().SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await sp.GetRequiredService<CaseService>().AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var prod = sp.GetRequiredService<ProductionService>();
        var task = await prod.CreateTaskAsync(ctx, created.Value.CaseId, new TaskInput("Mill crown", null, null, null));
        Assert.True(task.IsSuccess, task.Error?.ToString());
        var inv = sp.GetRequiredService<InventoryService>();
        var item = await inv.CreateItemAsync(ctx, $"ZR87-{tag}", "Zirconia blank", null, "Ceramic", "pc", "Ivoclar", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        using var locScope = _factory.Services.CreateScope();
        var loc = await locScope.ServiceProvider.GetRequiredService<InventoryService>().CreateLocationAsync(ctx, $"Mill-{tag}");
        var received = await inv.ReceiveAsync(ctx, item.Value.ItemId, loc.Value.LocationId, 10m, "pc", "LOT-7", null, null, null, null, null);
        Assert.True(received.IsSuccess, received.Error?.ToString());
        var reserved = await inv.ReserveAsync(ctx, item.Value.ItemId, loc.Value.LocationId, 4m,
            created.Value.CaseId, task.Value.TaskId, null, null, "LOT-7", null);
        Assert.True(reserved.IsSuccess, reserved.Error?.ToString());
        Assert.True((await inv.ConsumeAsync(ctx, reserved.Value.ReservationId, 2m, null, false, null)).IsSuccess);
        var eq = await sp.GetRequiredService<EquipmentService>()
            .RegisterAsync(ctx, $"Mill {tag}", "DWX-52D", $"SN-Q-{tag}", "Cell A");
        Assert.True(eq.IsSuccess, eq.Error?.ToString());
        var ops = sp.GetRequiredService<ManufacturingService>();
        var op = await ops.CreateAsync(ctx, created.Value.CaseId, task.Value.TaskId, "Mill", eq.Value.EquipmentId);
        Assert.True(op.IsSuccess, op.Error?.ToString());
        Assert.True((await ops.StartAsync(ctx, created.Value.CaseId, task.Value.TaskId, op.Value.OperationId, ctx.MembershipId)).IsSuccess);
        Assert.True((await ops.CompleteAsync(ctx, created.Value.CaseId, task.Value.TaskId, op.Value.OperationId, "within spec", null)).IsSuccess);
        var bytes = new byte[84 + 50];
        BitConverter.GetBytes((uint)1).CopyTo(bytes, 80);
        using var content = new MemoryStream(bytes);
        var uploaded = await sp.GetRequiredService<DigitalAssetService>()
            .UploadAsync(ctx, "arch.stl", "model/stl", bytes.Length, content, created.Value.CaseId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        var handoff = await sp.GetRequiredService<DesignHandoffService>()
            .CreateAsync(ctx, created.Value.CaseId, uploaded.Value.AssetId, 1, task.Value.TaskId, null, null);
        Assert.True(handoff.IsSuccess, handoff.Error?.ToString());
        Assert.True((await sp.GetRequiredService<CaseService>().ReviseAsync(ctx, created.Value.CaseId,
            "Shade correction", "use A3 cervical", null, null, null)).IsSuccess);
        Assert.True((await sp.GetRequiredService<CaseService>().AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var templates = sp.GetRequiredService<QualityTemplateService>();
        var template = await templates.CreateAsync(ctx, $"Crown QC {tag}", "Crown", "Final");
        Assert.True(template.IsSuccess, template.Error?.ToString());
        var rev = await templates.AddRevisionAsync(ctx, template.Value.TemplateId, null,
            """[{"code":"M1","text":"Verify margin continuity","requiresEvidence":true},{"code":"S1","text":"Confirm shade record","requiresEvidence":false}]""");
        Assert.True(rev.IsSuccess, rev.Error?.ToString());
        Assert.True((await templates.SubmitAsync(ctx, template.Value.TemplateId)).IsSuccess);
        Assert.True((await templates.ApproveAsync(ctx, template.Value.TemplateId)).IsSuccess);
        Assert.True((await templates.ReleaseAsync(ctx, template.Value.TemplateId)).IsSuccess);
        var inspection = await prod.RecordInspectionAsync(ctx, created.Value.CaseId, task.Value.TaskId,
            "Fail", "chipped margin", template.Value.TemplateId, 1);
        Assert.True(inspection.IsSuccess, inspection.Error?.ToString());
        var obs = sp.GetRequiredService<QualityObservationService>();
        Assert.True((await obs.AddAsync(ctx, created.Value.CaseId, inspection.Value.InspectionId,
            "M1", "continuous, no gap", null, null, "Fail", uploaded.Value.AssetId)).IsSuccess);
        Assert.True((await obs.AddAsync(ctx, created.Value.CaseId, inspection.Value.InspectionId,
            "S1", "A2", null, null, "Pass", null)).IsSuccess);
        var movementId = (await sp.GetRequiredService<DentalLab.Application.Inventory.Ports.IStockMovementStore>()
            .ListAsync(orgId, item.Value.ItemId, null, null, null, null, 1, 10, default))
            .First(x => x.Lot == "LOT-7").MovementId;
        var measured = await sp.GetRequiredService<DentalLab.Application.Studio.StudioService>()
            .CreateAsync(ctx, created.Value.CaseId,
                new DentalLab.Application.Studio.MeasurementInput(uploaded.Value.AssetId, "cusp span", 0, 0, 0, 5, 0, 0, false, "11"));
        Assert.True(measured.IsSuccess, measured.Error?.ToString());
        return new Seed(ctx, orgId, created.Value.CaseId, uploaded.Value.AssetId, task.Value.TaskId,
            op.Value.OperationId, handoff.Value.HandoffId, inspection.Value.InspectionId,
            template.Value.TemplateId, eq.Value.EquipmentId, item.Value.ItemId, movementId);
    }

    [Fact]
    public async Task Genealogy_Complete_Chain_Has_No_False_Gaps()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("g1");
        using var scope = _factory.Services.CreateScope();
        var genealogy = scope.ServiceProvider.GetRequiredService<ProductGenealogyService>();
        var full = await genealogy.GetCaseGenealogyAsync(s.Ctx, s.CaseId);
        Assert.True(full.IsSuccess, full.Error?.ToString());
        Assert.Single(full.Value.Lines);
        Assert.Equal("11", full.Value.Lines[0].Tooth);
        Assert.NotEmpty(full.Value.Assets);
        Assert.Equal(1, full.Value.Assets[0].Version);
        Assert.Single(full.Value.Measurements);
        Assert.Equal("11", full.Value.Measurements[0].Tooth);
        Assert.Single(full.Value.Handoffs);
        Assert.Equal(1, full.Value.Handoffs[0].AssetVersion);
        Assert.Single(full.Value.Tasks);
        Assert.Single(full.Value.Tasks[0].Operations);
        Assert.Equal(s.EquipmentId, full.Value.Tasks[0].Operations[0].EquipmentId);
        Assert.NotEmpty(full.Value.Movements);
        Assert.All(full.Value.Movements, m => Assert.Equal("LOT-7", m.Lot));
        Assert.Single(full.Value.Inspections);
        Assert.Equal("Fail", full.Value.Inspections[0].Verdict);
        Assert.Equal(s.TemplateId, full.Value.Inspections[0].TemplateId);
        Assert.Equal(1, full.Value.Inspections[0].TemplateRevision);
        Assert.Equal(2, full.Value.Inspections[0].Observations.Count);
        // The only gap is the unshipped product — everything persisted is present.
        Assert.Single(full.Value.Gaps);
        Assert.Contains("shipment", full.Value.Gaps[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Genealogy_Marks_Missing_Links_Explicitly()
    {
        await TestDatabaseSetup.ResetAsync();
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var reg = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register",
            new { userName = "st87g2", email = "st87g2@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", "st87g2@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var orgId = (await sp.GetRequiredService<OrganizationService>().CreateAsync(userId, "Gap Lab", "UTC")).Value;
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        var ctx = new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            true, await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, "Gap Clinic", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, "GAP-1", "Gap Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, "GAP-1",
            "Normal", null, null, [new CaseLineInput(item.Value, "21", "A1", null, 1, null)]);
        Assert.True(created.IsSuccess);
        Assert.True((await sp.GetRequiredService<CaseService>().SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await sp.GetRequiredService<CaseService>().AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var genealogy = sp.GetRequiredService<ProductGenealogyService>();
        var full = await genealogy.GetCaseGenealogyAsync(ctx, created.Value.CaseId);
        Assert.True(full.IsSuccess);
        Assert.Empty(full.Value.Handoffs);
        Assert.Empty(full.Value.Tasks);
        Assert.Empty(full.Value.Inspections);
        Assert.True(full.Value.Gaps.Count >= 4);
        Assert.Contains(full.Value.Gaps, g => g.Contains("handoff", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(full.Value.Gaps, g => g.Contains("production job", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(full.Value.Gaps, g => g.Contains("inspection", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("not-found", (await genealogy.GetCaseGenealogyAsync(ctx, Guid.NewGuid())).Error!.Code);
    }

    [Fact]
    public async Task Template_Lifecycle_Preserves_Revisions_And_Stamps_Inspections()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("t1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var templates = sp.GetRequiredService<QualityTemplateService>();
        var prod = sp.GetRequiredService<ProductionService>();
        Assert.Equal("validation", (await templates.AddRevisionAsync(s.Ctx, s.TemplateId, null, "[]")).Error!.Code);
        // New revision reopens to Draft; release again; inspections keep their stamped revision.
        var r2 = await templates.AddRevisionAsync(s.Ctx, s.TemplateId, null,
            """[{"code":"M1","text":"Verify margin continuity","requiresEvidence":true},{"code":"S1","text":"Confirm shade record","requiresEvidence":false}]""");
        Assert.True(r2.IsSuccess, r2.Error?.ToString());
        Assert.Equal(2, r2.Value.RevisionNumber);
        Assert.Equal("Draft", (await templates.GetAsync(s.Ctx, s.TemplateId)).Value.Status);
        Assert.True((await templates.SubmitAsync(s.Ctx, s.TemplateId)).IsSuccess);
        Assert.True((await templates.ApproveAsync(s.Ctx, s.TemplateId)).IsSuccess);
        Assert.True((await templates.ReleaseAsync(s.Ctx, s.TemplateId)).IsSuccess);
        var revs = await templates.ListRevisionsAsync(s.Ctx, s.TemplateId);
        Assert.Equal(2, revs.Value.Count);
        // Stale-revision inspections are rejected; current stamps work.
        Assert.Equal("conflict", (await prod.RecordInspectionAsync(s.Ctx, s.CaseId, s.TaskId, "Pass", null, s.TemplateId, 1)).Error!.Code);
        var ok = await prod.RecordInspectionAsync(s.Ctx, s.CaseId, s.TaskId, "Pass", "recheck", s.TemplateId, 2);
        Assert.True(ok.IsSuccess, ok.Error?.ToString());
        Assert.Equal(2, ok.Value.TemplateRevisionNumber);
        // Supersede freezes the old template; its inspections still read r2.
        var next = await templates.CreateAsync(s.Ctx, "Crown QC v2", "Crown", "Final");
        Assert.True(next.IsSuccess);
        Assert.True((await templates.SupersedeAsync(s.Ctx, s.TemplateId, next.Value.TemplateId)).IsSuccess);
        Assert.Equal("Superseded", (await templates.GetAsync(s.Ctx, s.TemplateId)).Value.Status);
        var genealogy = sp.GetRequiredService<ProductGenealogyService>();
        var full = await genealogy.GetCaseGenealogyAsync(s.Ctx, s.CaseId);
        Assert.Contains(full.Value.Inspections, i => i.TemplateRevision == 1);
        Assert.Contains(full.Value.Inspections, i => i.TemplateRevision == 2);
        Assert.Equal("conflict", (await templates.AddRevisionAsync(s.Ctx, s.TemplateId, null,
            """[{"text":"Late edit"}]""")).Error!.Code);
    }

    [Fact]
    public async Task Nonconformance_Full_Lifecycle_With_Rework_And_Reinspection()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("n1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var ncrs = sp.GetRequiredService<NonconformanceService>();
        var prod = sp.GetRequiredService<ProductionService>();
        var created = await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId, "Surface", "Chipped margin",
            "Margin chipped at try-in", s.AssetId, s.TaskId, s.OperationId, s.EquipmentId, s.MovementId, "ncr-op-1");
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal("Open", created.Value.Status);
        // Idempotent replay returns the original row.
        var replay = await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId, "Surface", "Other",
            "Different text", null, null, null, null, null, "ncr-op-1");
        Assert.True(replay.IsSuccess);
        Assert.Equal(created.Value.NcrId, replay.Value.NcrId);
        // Skips are rejected; linear order enforced.
        Assert.Equal("conflict", (await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "InRework", null, null)).Error!.Code);
        Assert.True((await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "UnderInvestigation", null, null)).IsSuccess);
        Assert.True((await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "ActionRequired", null, null)).IsSuccess);
        Assert.Equal("conflict", (await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "InRework", null, null)).Error!.Code);
        // Rework linkage validates the exact rework task.
        var other = await prod.CreateTaskAsync(s.Ctx, s.CaseId, new TaskInput("Unrelated", null, null, null));
        Assert.Equal("validation", (await ncrs.LinkReworkAsync(s.Ctx, created.Value.NcrId, other.Value.TaskId)).Error!.Code);
        var rework = await prod.CreateReworkAsync(s.Ctx, s.CaseId, s.InspectionId, new TaskInput("Rework margin", null, null, null));
        Assert.True(rework.IsSuccess, rework.Error?.ToString());
        Assert.True((await ncrs.LinkReworkAsync(s.Ctx, created.Value.NcrId, rework.Value.TaskId)).IsSuccess);
        Assert.True((await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "InRework", null, null)).IsSuccess);
        Assert.Equal("conflict", (await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "AwaitingVerification", null, null)).Error!.Code);
        Assert.True((await prod.CompleteTaskAsync(s.Ctx, rework.Value.TaskId, "re-milled")).IsSuccess);
        Assert.True((await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "AwaitingVerification", null, null)).IsSuccess);
        // Resolve requires a passing reinspection after the rework.
        Assert.Equal("conflict", (await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "Resolved", null, "looks fine")).Error!.Code);
        var reinspection = await prod.RecordInspectionAsync(s.Ctx, s.CaseId, rework.Value.TaskId, "Pass", "margin now continuous");
        Assert.True(reinspection.IsSuccess, reinspection.Error?.ToString());
        Assert.Equal("validation", (await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "Resolved", null, null)).Error!.Code);
        Assert.True((await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "Resolved", null, "verified against reinspection")).IsSuccess);
        Assert.True((await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "Closed", null, null)).IsSuccess);
        Assert.Equal("conflict", (await ncrs.TransitionAsync(s.Ctx, created.Value.NcrId, "Open", null, null)).Error!.Code);
        // Genealogy shows the rework chain without rewriting history.
        var genealogy = sp.GetRequiredService<ProductGenealogyService>();
        var full = await genealogy.GetCaseGenealogyAsync(s.Ctx, s.CaseId);
        var failNcr = full.Value.Inspections.Single(i => i.InspectionId == s.InspectionId).Nonconformances.Single();
        Assert.Equal("Closed", failNcr.Status);
        Assert.Equal(rework.Value.TaskId, failNcr.ReworkTaskId);
        Assert.True(full.Value.Tasks.Any(t => t.Kind == "Rework"));
    }

    [Fact]
    public async Task Nonconformance_Grounding_Rules_Are_Enforced()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("n2");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var ncrs = sp.GetRequiredService<NonconformanceService>();
        var prod = sp.GetRequiredService<ProductionService>();
        var passing = await prod.RecordInspectionAsync(s.Ctx, s.CaseId, s.TaskId, "Pass", "fine");
        Assert.True(passing.IsSuccess);
        Assert.Equal("conflict", (await ncrs.CreateAsync(s.Ctx, s.CaseId, passing.Value.InspectionId,
            "Surface", "XX", "YY", null, null, null, null, null, null)).Error!.Code);
        Assert.Equal("not-found", (await ncrs.CreateAsync(s.Ctx, s.CaseId, Guid.NewGuid(),
            "Surface", "XX", "YY", null, null, null, null, null, null)).Error!.Code);
        Assert.Equal("not-found", (await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId,
            "Surface", "XX", "YY", null, Guid.NewGuid(), null, null, null, null)).Error!.Code);
        Assert.Equal("not-found", (await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId,
            "Surface", "XX", "YY", null, null, null, Guid.NewGuid(), null, null)).Error!.Code);
        Assert.Equal("not-found", (await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId,
            "Surface", "XX", "YY", null, null, null, null, Guid.NewGuid(), null)).Error!.Code);
        Assert.Equal("not-found", (await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId,
            "Surface", "XX", "YY", Guid.NewGuid(), null, null, null, null, null)).Error!.Code);
        Assert.Equal("not-found", (await ncrs.TransitionAsync(s.Ctx, Guid.NewGuid(), "Closed", null, null)).Error!.Code);
        // Limited member can read but cannot create; resolve/close need override.
        var reader = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), s.OrgId, null, false, ["quality.read"], 1);
        Assert.True((await ncrs.ListForCaseAsync(reader, s.CaseId)).IsSuccess);
        Assert.Equal("forbidden", (await ncrs.CreateAsync(reader, s.CaseId, s.InspectionId,
            "Surface", "XX", "YY", null, null, null, null, null, null)).Error!.Code);
        var writer = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), s.OrgId, null, false, ["quality.inspect"], 1);
        var ncr = await ncrs.CreateAsync(writer, s.CaseId, s.InspectionId, "Surface", "TT", "DD", null, null, null, null, null, null);
        Assert.True(ncr.IsSuccess);
        Assert.Equal("forbidden", (await ncrs.TransitionAsync(writer, ncr.Value.NcrId, "Resolved", null, "x")).Error!.Code);
    }

    [Fact]
    public async Task Investigation_And_Corrective_Action_Lifecycle_With_Segregation()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("c1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var ncrs = sp.GetRequiredService<NonconformanceService>();
        var investigations = sp.GetRequiredService<InvestigationService>();
        var ncr = await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId, "Process", "Sinter profile off",
            "Furnace profile deviation", null, null, null, null, null, null);
        Assert.True(ncr.IsSuccess);
        Assert.True((await ncrs.TransitionAsync(s.Ctx, ncr.Value.NcrId, "UnderInvestigation", null, null)).IsSuccess);
        var inv = await investigations.StartAsync(s.Ctx, ncr.Value.NcrId, null);
        Assert.True(inv.IsSuccess, inv.Error?.ToString());
        Assert.Equal("conflict", (await investigations.StartAsync(s.Ctx, ncr.Value.NcrId, null)).Error!.Code);
        Assert.Equal("validation", (await investigations.UpdateFindingsAsync(s.Ctx, inv.Value.InvestigationId,
            null, "bad profile", null, null)).Error!.Code);
        Assert.True((await investigations.UpdateFindingsAsync(s.Ctx, inv.Value.InvestigationId,
            "Profile log shows 40C overshoot", "overshoot", "Possible", null)).IsSuccess);
        // Possible cause without reviewer cannot close.
        Assert.Equal("validation", (await investigations.CloseAsync(s.Ctx, inv.Value.InvestigationId)).Error!.Code);
        // Corrective actions: due dates real, completion by responsible/owner, verification by another person.
        var past = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        Assert.Equal("validation", (await investigations.CreateActionAsync(s.Ctx, inv.Value.InvestigationId,
            "Recalibrate", s.Ctx.MembershipId, past)).Error!.Code);
        Assert.Equal("validation", (await investigations.CreateActionAsync(s.Ctx, inv.Value.InvestigationId,
            "Recalibrate", Guid.NewGuid(), null)).Error!.Code);
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));
        var action = await investigations.CreateActionAsync(s.Ctx, inv.Value.InvestigationId,
            "Recalibrate furnace", s.Ctx.MembershipId, future);
        Assert.True(action.IsSuccess, action.Error?.ToString());
        var stranger = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), s.OrgId, null, false, ["capa.manage"], 1);
        Assert.Equal("forbidden", (await investigations.CompleteActionAsync(stranger, action.Value.ActionId, "done", null)).Error!.Code);
        Assert.True((await investigations.CompleteActionAsync(s.Ctx, action.Value.ActionId, "furnace recalibrated", null)).IsSuccess);
        // Self-verification is forbidden even for the responsible owner.
        Assert.Equal("forbidden", (await investigations.VerifyActionAsync(s.Ctx, action.Value.ActionId, "looks good")).Error!.Code);
        Assert.Equal("conflict", (await investigations.CloseActionAsync(s.Ctx, action.Value.ActionId)).Error!.Code);
        // Reviewer sign-off unlocks closing with a non-confirmed cause.
        Assert.True((await investigations.UpdateFindingsAsync(s.Ctx, inv.Value.InvestigationId,
            null, null, null, s.Ctx.MembershipId)).IsSuccess);
        var closed = await investigations.CloseAsync(s.Ctx, inv.Value.InvestigationId);
        Assert.True(closed.IsSuccess, closed.Error?.ToString());
        Assert.Equal("conflict", (await investigations.UpdateFindingsAsync(s.Ctx, inv.Value.InvestigationId,
            "late", null, null, null)).Error!.Code);
        // Confirmed causes close without a reviewer.
        var ncr2 = await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId, "Process", "Second finding", 
            "Another deviation", null, null, null, null, null, null);
        Assert.True(ncr2.IsSuccess);
        Assert.True((await ncrs.TransitionAsync(s.Ctx, ncr2.Value.NcrId, "UnderInvestigation", null, null)).IsSuccess);
        var inv2 = await investigations.StartAsync(s.Ctx, ncr2.Value.NcrId, null);
        Assert.True(inv2.IsSuccess);
        Assert.True((await investigations.UpdateFindingsAsync(s.Ctx, inv2.Value.InvestigationId,
            "Confirmed by profile log", "overshoot", "Confirmed", null)).IsSuccess);
        Assert.True((await investigations.CloseAsync(s.Ctx, inv2.Value.InvestigationId)).IsSuccess);
    }

    [Fact]
    public async Task Corrective_Action_Verification_Requires_A_Second_Person()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("c2");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var ncrs = sp.GetRequiredService<NonconformanceService>();
        var investigations = sp.GetRequiredService<InvestigationService>();
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var ncr = await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId, "Process", "TT", "DD", null, null, null, null, null, null);
        Assert.True(ncr.IsSuccess, ncr.Error?.ToString());
        var inv = await investigations.StartAsync(s.Ctx, ncr.Value.NcrId, null);
        Assert.True(inv.IsSuccess, inv.Error?.ToString());
        // Second-person segregation: verification requires a different member than the responsible one.
        var verifier = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), s.OrgId, null, false, ["capa.manage"], 1);
        var action2 = await investigations.CreateActionAsync(s.Ctx, inv.Value.InvestigationId,
            "Update work instruction", s.Ctx.MembershipId, null);
        Assert.True(action2.IsSuccess, action2.Error?.ToString());
        Assert.True((await investigations.CompleteActionAsync(s.Ctx, action2.Value.ActionId, "instruction updated", null)).IsSuccess);
        Assert.True((await investigations.VerifyActionAsync(verifier, action2.Value.ActionId, "instruction reviewed against r2")).IsSuccess);
        // Verification is not effectiveness: closing needs an independent Effective review.
        Assert.Equal("validation", (await investigations.CloseActionAsync(verifier, action2.Value.ActionId)).Error!.Code);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var reviewer = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), s.OrgId, null, false, ["capa.manage"], 1);
        var effectiveness = await investigations.SubmitEffectivenessAsync(reviewer, action2.Value.ActionId,
            "Review of rework records after the instruction change", today.AddDays(-30), today,
            "Effective", null, "No recurrence of the deviation was recorded.");
        Assert.True(effectiveness.IsSuccess, effectiveness.Error?.ToString());
        Assert.True((await investigations.CloseActionAsync(verifier, action2.Value.ActionId)).IsSuccess);
        var listed = await investigations.ListActionsAsync(s.Ctx, inv.Value.InvestigationId);
        Assert.Single(listed.Value.Where(a => a.Status == "Closed"));
    }

    [Fact]
    public async Task Holds_Block_Exports_And_Release_Correctly()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("h1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var holds = sp.GetRequiredService<QualityHoldService>();
        var exchange = sp.GetRequiredService<ExchangeService>();
        var connectors = sp.GetRequiredService<IntegrationService>();
        var reg = await connectors.RegisterAsync(s.Ctx, "Hold Bridge", null, "FileExchange", "FileBased", null, "None", null, null);
        Assert.True(reg.IsSuccess);
        Assert.True((await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId)).IsSuccess);
        Assert.Equal("validation", (await holds.CreateAsync(s.Ctx, "Case", s.CaseId, "x")).Error!.Code);
        Assert.Equal("not-found", (await holds.CreateAsync(s.Ctx, "Case", Guid.NewGuid(), "bad scope")).Error!.Code);
        Assert.Equal("validation", (await holds.CreateAsync(s.Ctx, "Org", s.CaseId, "too broad")).Error!.Code);
        var hold = await holds.CreateAsync(s.Ctx, "Case", s.CaseId, "suspect margin batch");
        Assert.True(hold.IsSuccess, hold.Error?.ToString());
        Assert.Equal("conflict", (await holds.CreateAsync(s.Ctx, "Case", s.CaseId, "duplicate")).Error!.Code);
        Assert.Equal("conflict", (await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId)).Error!.Code);
        Assert.Equal("forbidden", (await holds.ReleaseAsync(
            new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), s.OrgId, null, false, ["quality.inspect"], 1),
            hold.Value.HoldId, "ok")).Error!.Code);
        Assert.True((await holds.ReleaseAsync(s.Ctx, hold.Value.HoldId, "reinspection passed")).IsSuccess);
        Assert.True((await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId)).IsSuccess);
        Assert.Equal("conflict", (await holds.ReleaseAsync(s.Ctx, hold.Value.HoldId, "again")).Error!.Code);
        // Genealogy surfaces the released hold (history, not hidden).
        var genealogy = sp.GetRequiredService<ProductGenealogyService>();
        var full = await genealogy.GetCaseGenealogyAsync(s.Ctx, s.CaseId);
        Assert.Contains(full.Value.Holds, h => h.Status == "Released");
    }

    [Fact]
    public async Task Lot_Impact_Shows_Only_Proven_Links()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("l1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var genealogy = sp.GetRequiredService<ProductGenealogyService>();
        var ncrs = sp.GetRequiredService<NonconformanceService>();
        await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId, "Material", "Porosity",
            "Porosity near margin", null, null, null, null, s.MovementId, null);
        var impact = await genealogy.LotImpactAsync(s.Ctx, s.ItemId, "LOT-7");
        Assert.True(impact.IsSuccess, impact.Error?.ToString());
        Assert.NotEmpty(impact.Value.Movements);
        Assert.Single(impact.Value.CaseNumbers);
        Assert.Contains(s.InspectionId, impact.Value.InspectionIds);
        Assert.Single(impact.Value.NcrIds);
        Assert.Contains(impact.Value.Notes, n => n.Contains("not proof of a defect", StringComparison.OrdinalIgnoreCase));
        var empty = await genealogy.LotImpactAsync(s.Ctx, s.ItemId, "NOPE-1");
        Assert.Empty(empty.Value.Movements);
        Assert.Contains(empty.Value.Notes, n => n.Contains("No recorded", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("not-found", (await genealogy.LotImpactAsync(s.Ctx, Guid.NewGuid(), "LOT-7")).Error!.Code);
        Assert.Equal("validation", (await genealogy.LotImpactAsync(s.Ctx, s.ItemId, "")).Error!.Code);
    }

    [Fact]
    public async Task Equipment_Impact_Is_Scoped_By_Evidence()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("e1");
        using var scope = _factory.Services.CreateScope();
        var genealogy = scope.ServiceProvider.GetRequiredService<ProductGenealogyService>();
        var impact = await genealogy.EquipmentImpactAsync(s.Ctx, s.EquipmentId, null, null);
        Assert.True(impact.IsSuccess, impact.Error?.ToString());
        Assert.Single(impact.Value.Operations);
        Assert.Equal("Mill", impact.Value.Operations[0].Type);
        Assert.Equal(s.CaseId, impact.Value.Operations[0].CaseId);
        var future = await genealogy.EquipmentImpactAsync(s.Ctx, s.EquipmentId, DateTimeOffset.UtcNow.AddDays(30), null);
        Assert.Empty(future.Value.Operations);
        Assert.Contains(future.Value.Notes, n => n.Contains("unknown", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("not-found", (await genealogy.EquipmentImpactAsync(s.Ctx, Guid.NewGuid(), null, null)).Error!.Code);
    }

    [Fact]
    public async Task Metrics_Definitions_Match_Seeded_Records()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("m1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var ncrs = sp.GetRequiredService<NonconformanceService>();
        var holds = sp.GetRequiredService<QualityHoldService>();
        var prod = sp.GetRequiredService<ProductionService>();
        await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId, "Surface", "TT", "DD", null, null, null, null, null, null);
        await holds.CreateAsync(s.Ctx, "Case", s.CaseId, "audit hold");
        await prod.CreateReworkAsync(s.Ctx, s.CaseId, s.InspectionId, new TaskInput("Rework", null, null, null));
        var metrics = await sp.GetRequiredService<QualityMetricsService>().GetAsync(s.Ctx, 30);
        Assert.True(metrics.IsSuccess);
        var byKey = metrics.Value.ToDictionary(m => m.Key);
        Assert.True(int.Parse(byKey["inspections.total"].Value) >= 1);
        Assert.True(int.Parse(byKey["inspections.fail"].Value) >= 1);
        Assert.Contains("denominator", byKey["inspections.fail-rate"].Basis, StringComparison.OrdinalIgnoreCase);
        Assert.True(int.Parse(byKey["ncr.open"].Value) >= 1);
        Assert.True(int.Parse(byKey["rework.total"].Value) >= 1);
        Assert.True(int.Parse(byKey["holds.active"].Value) >= 1);
        Assert.All(metrics.Value, m =>
        {
            Assert.False(string.IsNullOrWhiteSpace(m.Label));
            Assert.False(string.IsNullOrWhiteSpace(m.Basis));
            Assert.False(string.IsNullOrWhiteSpace(m.Window));
        });
        // Window clamps to the supported range instead of failing.
        Assert.True((await sp.GetRequiredService<QualityMetricsService>().GetAsync(s.Ctx, 0)).IsSuccess);
    }

    [Fact]
    public async Task Concurrency_Conflict_On_Ncr_Transition()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("k1");
        using var scopeA = _factory.Services.CreateScope();
        using var scopeB = _factory.Services.CreateScope();
        var svcA = scopeA.ServiceProvider.GetRequiredService<NonconformanceService>();
        var svcB = scopeB.ServiceProvider.GetRequiredService<NonconformanceService>();
        var created = await svcA.CreateAsync(s.Ctx, s.CaseId, s.InspectionId, "Surface", "TT", "DD", null, null, null, null, null, null);
        Assert.True(created.IsSuccess);
        Assert.True((await svcA.GetAsync(s.Ctx, created.Value.NcrId)).IsSuccess);
        Assert.True((await svcB.GetAsync(s.Ctx, created.Value.NcrId)).IsSuccess);
        Assert.True((await svcA.TransitionAsync(s.Ctx, created.Value.NcrId, "UnderInvestigation", null, null)).IsSuccess);
        Assert.Equal("conflict", (await svcB.TransitionAsync(s.Ctx, created.Value.NcrId, "UnderInvestigation", null, null)).Error!.Code);
    }

    [Fact]
    public async Task Quality_Endpoints_Are_Behind_Auth()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("a1");
        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/cases/{s.CaseId}/ncrs")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/cases/{s.CaseId}/genealogy")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{s.OrgId}/quality/templates")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/cases/{s.CaseId}/ncrs", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{s.OrgId}/quality/metrics?days=30")).StatusCode);
    }

    [Fact]
    public async Task CrossOrg_Quality_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("a2");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var ncrs = sp.GetRequiredService<NonconformanceService>();
        var templates = sp.GetRequiredService<QualityTemplateService>();
        var ncr = await ncrs.CreateAsync(s.Ctx, s.CaseId, s.InspectionId, "Surface", "TT", "DD", null, null, null, null, null, null);
        Assert.True(ncr.IsSuccess);
        var template = await templates.CreateAsync(s.Ctx, "Foreign Template", "General", null);
        Assert.True(template.IsSuccess);
        var clientB = _factory.CreateClient();
        var regB = await clientB.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = "st87x2", email = "st87x2@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, regB.StatusCode);
        var userId = (await regB.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await clientB.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", "st87x2@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var memberless = await clientB.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "st87x2", password = Pw });
        memberless.EnsureSuccessStatusCode();
        var ml = await memberless.Content.ReadFromJsonAsync<JsonElement>();
        clientB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ml.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        var created = await clientB.PostAsJsonAsync("/api/v1/orgs", new { legalName = "Foreign Lab 87", timeZone = "UTC" });
        var orgB = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var scoped = await LoginClientAsync(_factory, "st87x2", orgB);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/quality/ncrs/{ncr.Value.NcrId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/cases/{s.CaseId}/genealogy")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/quality/templates/{template.Value.TemplateId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.PostAsJsonAsync($"/api/v1/cases/{s.CaseId}/ncrs",
                new { inspectionId = s.InspectionId, title = "XX", description = "YY" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/orgs/{orgB}/quality/impact/lot?itemId={s.ItemId}&lot=LOT-7")).StatusCode);
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Quality_Writes()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedFullAsync("w1");
        using var scope = _factory.Services.CreateScope();
        var templates = scope.ServiceProvider.GetRequiredService<QualityTemplateService>();
        var template = await templates.CreateAsync(s.Ctx, "Suspended Template", "General", null);
        Assert.True(template.IsSuccess);
        using var suspendedScope = _factory.Services.CreateScope();
        var spSuspended = suspendedScope.ServiceProvider;
        var db = spSuspended.GetRequiredService<OperationsDbContext>();
        var o = await db.Organizations.IgnoreQueryFilters().SingleAsync(x => x.OrgId == s.OrgId);
        o.Status = OrgStatus.Suspended;
        await db.SaveChangesAsync();
        var svcSuspended = spSuspended.GetRequiredService<QualityTemplateService>();
        Assert.Equal("forbidden", (await svcSuspended.CreateAsync(s.Ctx, "Blocked", "General", null)).Error!.Code);
        Assert.True((await svcSuspended.GetAsync(s.Ctx, template.Value.TemplateId)).IsSuccess);
    }
}
