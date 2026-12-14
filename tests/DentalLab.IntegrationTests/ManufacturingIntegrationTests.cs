// Batch86: manufacturing network tests — connector registry, exchange
// packages, job orchestration (idempotency + retry), capability guards,
// tenant isolation, and the HTTP auth matrix.
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Integration;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ManufacturingIntegrationTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public ManufacturingIntegrationTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private sealed record Seed(MembershipContext Ctx, Guid OrgId, Guid CaseId, Guid AssetId, Guid HandoffId);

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

    private async Task<Seed> SeedCaseAsync(string tag)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var reg = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"st86s{tag}", email = $"st86s{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", $"st86s{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var orgs = sp.GetRequiredService<OrganizationService>();
        var orgId = (await orgs.CreateAsync(userId, $"Integration Seed {tag}", "UTC")).Value;
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        var ctx = new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            true, await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Net Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"NB-{tag}", "Net Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, $"N-{tag}",
            "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await sp.GetRequiredService<CaseService>().SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await sp.GetRequiredService<CaseService>().AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var bytes = new byte[84 + 50];
        BitConverter.GetBytes((uint)1).CopyTo(bytes, 80);
        using var content = new MemoryStream(bytes);
        var uploaded = await sp.GetRequiredService<DigitalAssetService>()
            .UploadAsync(ctx, "arch.stl", "model/stl", bytes.Length, content, created.Value.CaseId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        var handoff = await sp.GetRequiredService<DesignHandoffService>()
            .CreateAsync(ctx, created.Value.CaseId, uploaded.Value.AssetId, 1, null, null, null);
        Assert.True(handoff.IsSuccess, handoff.Error?.ToString());
        return new Seed(ctx, orgId, created.Value.CaseId, uploaded.Value.AssetId, handoff.Value.HandoffId);
    }

    [Fact]
    public async Task Registry_Lifecycle_And_Config_Validation()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("r1");
        using var scope = _factory.Services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IntegrationService>();
        var created = await svc.RegisterAsync(s.Ctx, "Lab Mill", "Vendor A", "Mill", "FileBased",
            """{"label":"cell-a","notes":"main mill"}""", "None", null, null);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal("1.0", created.Value.ConnectorVersion);
        Assert.Contains("package.export", created.Value.Capabilities);
        Assert.True(created.Value.ConfigVersion == 1);
        // Duplicate names conflict; bad category/kind rejected.
        Assert.Equal("conflict", (await svc.RegisterAsync(s.Ctx, "Lab Mill", null, "Mill", "FileBased", null, "None", null, null)).Error!.Code);
        Assert.Equal("validation", (await svc.RegisterAsync(s.Ctx, "X", null, "Bogus", "FileBased", null, "None", null, null)).Error!.Code);
        Assert.Equal("validation", (await svc.RegisterAsync(s.Ctx, "Y", null, "Mill", "LaserBeam", null, "None", null, null)).Error!.Code);
        // Secrets can never be smuggled into configuration.
        Assert.Equal("validation", (await svc.RegisterAsync(s.Ctx, "Z1", null, "Mill", "FileBased", """{"apiKey":"abc"}""", "None", null, null)).Error!.Code);
        Assert.Equal("validation", (await svc.RegisterAsync(s.Ctx, "Z2", null, "Mill", "FileBased", """{"password":"x"}""", "None", null, null)).Error!.Code);
        Assert.Equal("validation", (await svc.RegisterAsync(s.Ctx, "Z3", null, "Mill", "FileBased", """{"unknownKey":"x"}""", "None", null, null)).Error!.Code);
        Assert.Equal("validation", (await svc.RegisterAsync(s.Ctx, "Z4", null, "Mill", "FileBased", "not-json", "None", null, null)).Error!.Code);
        // Credential references are names, never values; auth pairing enforced.
        Assert.Equal("validation", (await svc.RegisterAsync(s.Ctx, "Z5", null, "Mill", "FileBased", null, "CredentialReference", null, null)).Error!.Code);
        Assert.Equal("validation", (await svc.RegisterAsync(s.Ctx, "Z6", null, "Mill", "FileBased", null, "None", "SOME_SLOT", null)).Error!.Code);
        Assert.Equal("validation", (await svc.RegisterAsync(s.Ctx, "Z7", null, "Mill", "FileBased", null, "CredentialReference", "has space", null)).Error!.Code);
        var withRef = await svc.RegisterAsync(s.Ctx, "Lab Scanner", null, "Scanner", "FileBased", null, "CredentialReference", "SCANNER_API_SLOT", null);
        Assert.True(withRef.IsSuccess, withRef.Error?.ToString());
        Assert.Equal("SCANNER_API_SLOT", withRef.Value.CredentialRef);
        // Forged equipment links are blind 404s.
        Assert.Equal("not-found", (await svc.RegisterAsync(s.Ctx, "Z8", null, "Mill", "FileBased", null, "None", null, Guid.NewGuid())).Error!.Code);
        // Config edits bump the version; renames re-check uniqueness.
        var updated = await svc.UpdateAsync(s.Ctx, created.Value.ConnectorId, "Lab Mill", null, "Mill",
            """{"label":"cell-b"}""", "None", null, null);
        Assert.True(updated.IsSuccess, updated.Error?.ToString());
        Assert.Equal(2, updated.Value.ConfigVersion);
        var same = await svc.UpdateAsync(s.Ctx, created.Value.ConnectorId, "Lab Mill", null, "Mill",
            """{"label":"cell-b"}""", "None", null, null);
        Assert.Equal(2, same.Value.ConfigVersion);
    }

    [Fact]
    public async Task Status_Toggle_Preserves_History_And_Gates_Use()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("r2");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<IntegrationService>();
        var jobs = sp.GetRequiredService<IntegrationJobService>();
        var reg = await svc.RegisterAsync(s.Ctx, "Toggle Mill", null, "Mill", "FileBased", null, "None", null, null);
        Assert.True(reg.IsSuccess);
        var tested = await svc.TestConnectionAsync(s.Ctx, reg.Value.ConnectorId);
        Assert.True(tested.IsSuccess, tested.Error?.ToString());
        Assert.Equal("Succeeded", tested.Value.Status);
        Assert.NotNull((await svc.GetAsync(s.Ctx, reg.Value.ConnectorId)).Value.LastSuccessAtUtc);
        // Disabling preserves history but blocks new work.
        var disabled = await svc.SetStatusAsync(s.Ctx, reg.Value.ConnectorId, false);
        Assert.Equal("Disabled", disabled.Value.Status);
        Assert.Equal("conflict", (await svc.TestConnectionAsync(s.Ctx, reg.Value.ConnectorId)).Error!.Code);
        Assert.Equal("conflict", (await jobs.SubmitAsync(s.Ctx, reg.Value.ConnectorId, "TestConnection", "k-toggle-1", null, null, null)).Error!.Code);
        var history = await jobs.ListRecentAsync(s.Ctx, reg.Value.ConnectorId);
        Assert.True(history.IsSuccess);
        Assert.Single(history.Value);
        var enabled = await svc.SetStatusAsync(s.Ctx, reg.Value.ConnectorId, true);
        Assert.Equal("Enabled", enabled.Value.Status);
        Assert.True((await svc.TestConnectionAsync(s.Ctx, reg.Value.ConnectorId)).IsSuccess);
    }

    [Fact]
    public async Task Connectors_Report_Honest_Check_Results()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("r3");
        using var scope = _factory.Services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IntegrationService>();
        var file = await svc.RegisterAsync(s.Ctx, "File Bridge", null, "FileExchange", "FileBased", null, "None", null, null);
        var fileTest = await svc.TestConnectionAsync(s.Ctx, file.Value.ConnectorId, null);
        Assert.True(fileTest.IsSuccess, fileTest.Error?.ToString());
        Assert.DoesNotContain("SIMULATED", fileTest.Value.ResultSummary);
        Assert.Contains("No external calls", fileTest.Value.ResultSummary);
        Assert.Null(fileTest.Value.ExternalJobId);
        var sim = await svc.RegisterAsync(s.Ctx, "Loopback", null, "FileExchange", "TestAdapter", null, "None", null, null);
        var simTest = await svc.TestConnectionAsync(s.Ctx, sim.Value.ConnectorId, null);
        Assert.True(simTest.IsSuccess);
        Assert.StartsWith("SIMULATED", simTest.Value.ResultSummary);
        Assert.Null(simTest.Value.ExternalJobId);
    }

    [Fact]
    public async Task Export_Pins_Exact_Version_And_Manifest()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("r4");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<IntegrationService>();
        var exchange = sp.GetRequiredService<ExchangeService>();
        var reg = await svc.RegisterAsync(s.Ctx, "Export Bridge", null, "CamSoftware", "FileBased", null, "None", null, null);
        var exported = await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId);
        Assert.True(exported.IsSuccess, exported.Error?.ToString());
        var manifest = JsonDocument.Parse(exported.Value.Package.ManifestJson);
        Assert.Equal("1.0", manifest.RootElement.GetProperty("packageVersion").GetString());
        Assert.Equal("internal-v1", manifest.RootElement.GetProperty("mappingVersion").GetString());
        Assert.Equal(1, manifest.RootElement.GetProperty("assetVersion").GetInt32());
        Assert.Equal(s.AssetId, manifest.RootElement.GetProperty("assetId").GetGuid());
        Assert.Equal(s.HandoffId, manifest.RootElement.GetProperty("handoffId").GetGuid());
        Assert.False(string.IsNullOrWhiteSpace(manifest.RootElement.GetProperty("sha256").GetString()));
        Assert.Equal("Succeeded", exported.Value.Job.Status);
        Assert.Equal(1, exported.Value.Job.AttemptCount);
        Assert.Null(exported.Value.Job.ExternalJobId);
        // Forged handoff and cross-case handoff are blind 404s.
        Assert.Equal("not-found", (await exchange.CreateExportAsync(s.Ctx, s.CaseId, Guid.NewGuid(), reg.Value.ConnectorId)).Error!.Code);
        Assert.Equal("not-found", (await exchange.CreateExportAsync(s.Ctx, Guid.NewGuid(), s.HandoffId, reg.Value.ConnectorId)).Error!.Code);
        // A newer asset version does not rewrite the pin: exporting the handoff
        // still references the exact v1 bytes (history preserved, not mutated).
        using var scope2 = _factory.Services.CreateScope();
        var sp2 = scope2.ServiceProvider;
        var bytes = new byte[84 + 50];
        BitConverter.GetBytes((uint)1).CopyTo(bytes, 80);
        bytes[100] = (byte)(bytes[100] ^ 0xFF);
        using var content = new MemoryStream(bytes);
        var v2 = await sp2.GetRequiredService<DigitalAssetService>()
            .UploadAsync(s.Ctx, "arch.stl", "model/stl", bytes.Length, content, s.CaseId, supersedesAssetId: s.AssetId);
        Assert.True(v2.IsSuccess, v2.Error?.ToString());
        var again = await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId);
        Assert.True(again.IsSuccess, again.Error?.ToString());
        Assert.Equal(1, again.Value.Package.AssetVersion);
        Assert.Equal(exported.Value.Package.Sha256, again.Value.Package.Sha256);
        // Deleting the pinned bytes blocks export (Failed job persisted, retryable).
        Assert.True((await sp.GetRequiredService<DigitalAssetService>().DeleteAsync(s.Ctx, s.AssetId)).IsSuccess);
        Assert.Equal("conflict", (await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId)).Error!.Code);
    }

    [Fact]
    public async Task Import_Validation_Reports_Server_Verifiable_Facts()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("r5");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var exchange = sp.GetRequiredService<ExchangeService>();
        var ok = await exchange.ValidateImportAsync(s.Ctx, s.CaseId, s.AssetId, null);
        Assert.True(ok.IsSuccess, ok.Error?.ToString());
        Assert.True(ok.Value.Package.Passed == true);
        Assert.Null(ok.Value.Job);
        var svc = sp.GetRequiredService<IntegrationService>();
        var regI = await svc.RegisterAsync(s.Ctx, "Import Bridge", null, "Scanner", "FileBased", null, "None", null, null);
        Assert.True(regI.IsSuccess);
        var ok2 = await exchange.ValidateImportAsync(s.Ctx, s.CaseId, s.AssetId, regI.Value.ConnectorId);
        Assert.True(ok2.IsSuccess, ok2.Error?.ToString());
        Assert.Equal("Succeeded", ok2.Value.Job!.Status);
        Assert.Equal(1, ok2.Value.Job.AttemptCount);
        // Unlinked file: validation runs and reports failure (no exception, no record faked as linked).
        using var scope2 = _factory.Services.CreateScope();
        var bytes = new byte[84 + 50];
        BitConverter.GetBytes((uint)1).CopyTo(bytes, 80);
        using var content = new MemoryStream(bytes);
        var loose = await scope2.ServiceProvider.GetRequiredService<DigitalAssetService>()
            .UploadAsync(s.Ctx, "loose.stl", "model/stl", bytes.Length, content, null);
        Assert.True(loose.IsSuccess, loose.Error?.ToString());
        var failed = await exchange.ValidateImportAsync(s.Ctx, s.CaseId, loose.Value.AssetId, null);
        Assert.True(failed.IsSuccess, failed.Error?.ToString());
        Assert.True(failed.Value.Package.Passed == false);
        Assert.Contains("not linked", failed.Value.Package.ManifestJson);
        // Forged asset is a blind 404.
        Assert.Equal("not-found", (await exchange.ValidateImportAsync(s.Ctx, s.CaseId, Guid.NewGuid(), null)).Error!.Code);
        // Deleted bytes fail integrity instead of throwing.
        Assert.True((await sp.GetRequiredService<DigitalAssetService>().DeleteAsync(s.Ctx, loose.Value.AssetId)).IsSuccess);
        var gone = await exchange.ValidateImportAsync(s.Ctx, s.CaseId, loose.Value.AssetId, null);
        Assert.True(gone.IsSuccess, gone.Error?.ToString());
        Assert.True(gone.Value.Package.Passed == false);
    }

    [Fact]
    public async Task Jobs_Are_Idempotent_And_Retry_Is_Attempt_Counted()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("r6");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<IntegrationService>();
        var jobs = sp.GetRequiredService<IntegrationJobService>();
        var exchange = sp.GetRequiredService<ExchangeService>();
        var reg = await svc.RegisterAsync(s.Ctx, "Idem Bridge", null, "FileExchange", "FileBased", null, "None", null, null);
        var first = await jobs.SubmitAsync(s.Ctx, reg.Value.ConnectorId, "TestConnection", "idem-key-1", null, null, null);
        Assert.True(first.IsSuccess, first.Error?.ToString());
        var replay = await jobs.SubmitAsync(s.Ctx, reg.Value.ConnectorId, "TestConnection", "idem-key-1", null, null, null);
        Assert.True(replay.IsSuccess);
        Assert.Equal(first.Value.JobId, replay.Value.JobId);
        var mine = await jobs.ListRecentAsync(s.Ctx, reg.Value.ConnectorId);
        Assert.Single(mine.Value);
        // Unknown operations and key violations are rejected, not executed.
        Assert.Equal("validation", (await jobs.SubmitAsync(s.Ctx, reg.Value.ConnectorId, "LaunchMissiles", "k-x", null, null, null)).Error!.Code);
        Assert.Equal("validation", (await jobs.SubmitAsync(s.Ctx, reg.Value.ConnectorId, "StatusQuery", "k-q", null, null, null)).Error!.Code);
        Assert.Equal("validation", (await jobs.SubmitAsync(s.Ctx, reg.Value.ConnectorId, "ExportPackage", "k-e", null, null, null)).Error!.Code);
        Assert.Equal("validation", (await jobs.SubmitAsync(s.Ctx, reg.Value.ConnectorId, "TestConnection", new string('k', 101), null, null, null)).Error!.Code);
        // Retry on a succeeded job conflicts; a failed export persists a Failed
        // row (no package) that retry re-executes on the same row.
        Assert.Equal("conflict", (await jobs.RetryAsync(s.Ctx, first.Value.JobId)).Error!.Code);
        var exported = await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId);
        Assert.True(exported.IsSuccess);
        Assert.True((await sp.GetRequiredService<DigitalAssetService>().DeleteAsync(s.Ctx, s.AssetId)).IsSuccess);
        Assert.Equal("conflict", (await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId)).Error!.Code);
        var failed = (await jobs.ListRecentAsync(s.Ctx, reg.Value.ConnectorId)).Value.First();
        Assert.Equal("Failed", failed.Status);
        Assert.Equal("ExportPackage", failed.Operation);
        var retried = await jobs.RetryAsync(s.Ctx, failed.JobId);
        Assert.True(retried.IsSuccess, retried.Error?.ToString());
        Assert.Equal("Failed", retried.Value.Status);
        Assert.Equal(2, retried.Value.AttemptCount);
        Assert.Contains("no longer intact", retried.Value.LastError);
        var again = await jobs.RetryAsync(s.Ctx, failed.JobId);
        Assert.Equal(3, again.Value.AttemptCount);
        // No package was duplicated by the failure or the retries.
        var pkgs = await exchange.ListForCaseAsync(s.Ctx, s.CaseId);
        Assert.Single(pkgs.Value);
    }

    [Fact]
    public async Task Disabled_Connectors_Block_Submit_And_Packages()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("r7");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<IntegrationService>();
        var jobs = sp.GetRequiredService<IntegrationJobService>();
        var exchange = sp.GetRequiredService<ExchangeService>();
        var reg = await svc.RegisterAsync(s.Ctx, "Gated Mill", null, "Mill", "FileBased", null, "None", null, null);
        Assert.True((await svc.SetStatusAsync(s.Ctx, reg.Value.ConnectorId, false)).IsSuccess);
        Assert.Equal("conflict", (await jobs.SubmitAsync(s.Ctx, reg.Value.ConnectorId, "TestConnection", "k-g1", null, null, null)).Error!.Code);
        Assert.Equal("conflict", (await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId)).Error!.Code);
        Assert.Equal("conflict", (await exchange.ValidateImportAsync(s.Ctx, s.CaseId, s.AssetId, reg.Value.ConnectorId)).Error!.Code);
    }

    [Fact]
    public async Task Failure_Diagnostics_Never_Echo_Configuration()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("r8");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<IntegrationService>();
        var jobs = sp.GetRequiredService<IntegrationJobService>();
        var exchange = sp.GetRequiredService<ExchangeService>();
        var reg = await svc.RegisterAsync(s.Ctx, "Quiet Mill", null, "Mill", "FileBased",
            """{"label":"secret-cell-label"}""", "CredentialReference", "QUIET_SLOT", null);
        Assert.True(reg.IsSuccess);
        var exported = await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId);
        Assert.True(exported.IsSuccess);
        Assert.True((await sp.GetRequiredService<DigitalAssetService>().DeleteAsync(s.Ctx, s.AssetId)).IsSuccess);
        Assert.Equal("conflict", (await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId)).Error!.Code);
        var failed = (await jobs.ListRecentAsync(s.Ctx, reg.Value.ConnectorId)).Value.First();
        Assert.Equal("Failed", failed.Status);
        var retried = await jobs.RetryAsync(s.Ctx, failed.JobId);
        Assert.Equal("Failed", retried.Value.Status);
        Assert.DoesNotContain("secret-cell-label", retried.Value.LastError ?? "");
        Assert.DoesNotContain("QUIET_SLOT", retried.Value.LastError ?? "");
        var sys = await svc.GetAsync(s.Ctx, reg.Value.ConnectorId);
        Assert.DoesNotContain("secret-cell-label", sys.Value.LastError ?? "");
    }

    [Fact]
    public async Task Limited_Member_Can_Read_But_Not_Write()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("r9");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<IntegrationService>();
        var jobs = sp.GetRequiredService<IntegrationJobService>();
        var reg = await svc.RegisterAsync(s.Ctx, "Guarded", null, "Other", "FileBased", null, "None", null, null);
        var reader = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), s.OrgId, null, false, ["integrations.read"], 1);
        Assert.True((await svc.SearchAsync(reader, null, null, null)).IsSuccess);
        Assert.True((await svc.GetAsync(reader, reg.Value.ConnectorId)).IsSuccess);
        Assert.True((await jobs.ListRecentAsync(reader, null)).IsSuccess);
        Assert.Equal("forbidden", (await svc.RegisterAsync(reader, "Nope", null, "Other", "FileBased", null, "None", null, null)).Error!.Code);
        Assert.Equal("forbidden", (await svc.TestConnectionAsync(reader, reg.Value.ConnectorId)).Error!.Code);
        Assert.Equal("forbidden", (await jobs.SubmitAsync(reader, reg.Value.ConnectorId, "TestConnection", "k", null, null, null)).Error!.Code);
        Assert.Equal("forbidden", (await svc.SetStatusAsync(reader, reg.Value.ConnectorId, false)).Error!.Code);
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Integration_Writes()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("r10");
        using var scope = _factory.Services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IntegrationService>();
        var reg = await svc.RegisterAsync(s.Ctx, "Suspension Test", null, "Other", "FileBased", null, "None", null, null);
        Assert.True(reg.IsSuccess);
        using var suspendedScope = _factory.Services.CreateScope();
        var spSuspended = suspendedScope.ServiceProvider;
        var db = spSuspended.GetRequiredService<OperationsDbContext>();
        var o = await db.Organizations.IgnoreQueryFilters().SingleAsync(x => x.OrgId == s.OrgId);
        o.Status = OrgStatus.Suspended;
        await db.SaveChangesAsync();
        var svcSuspended = spSuspended.GetRequiredService<IntegrationService>();
        Assert.Equal("forbidden", (await svcSuspended.RegisterAsync(s.Ctx, "Blocked", null, "Other", "FileBased", null, "None", null, null)).Error!.Code);
        Assert.Equal("forbidden", (await svcSuspended.TestConnectionAsync(s.Ctx, reg.Value.ConnectorId)).Error!.Code);
        Assert.True((await svcSuspended.GetAsync(s.Ctx, reg.Value.ConnectorId)).IsSuccess);
    }

    [Fact]
    public async Task Integration_Endpoints_Are_Behind_Auth()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("a1");
        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{s.OrgId}/integration/connectors")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{s.OrgId}/integration/jobs")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/integration/connectors", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/integration/packages/export", new { })).StatusCode);
    }

    [Fact]
    public async Task CrossOrg_Integration_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedCaseAsync("a2");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<IntegrationService>();
        var exchange = sp.GetRequiredService<ExchangeService>();
        var reg = await svc.RegisterAsync(s.Ctx, "Foreign-Proof", null, "Mill", "FileBased", null, "None", null, null);
        var exported = await exchange.CreateExportAsync(s.Ctx, s.CaseId, s.HandoffId, reg.Value.ConnectorId);
        Assert.True(exported.IsSuccess);
        var tested = await svc.TestConnectionAsync(s.Ctx, reg.Value.ConnectorId);
        Assert.True(tested.IsSuccess);
        var clientB = _factory.CreateClient();
        var regB = await clientB.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = "st86x2", email = "st86x2@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, regB.StatusCode);
        var userId = (await regB.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await clientB.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", "st86x2@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var memberless = await clientB.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "st86x2", password = Pw });
        memberless.EnsureSuccessStatusCode();
        var ml = await memberless.Content.ReadFromJsonAsync<JsonElement>();
        clientB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ml.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        var created = await clientB.PostAsJsonAsync("/api/v1/orgs", new { legalName = "Foreign Lab 86", timeZone = "UTC" });
        var orgB = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var scoped = await LoginClientAsync(_factory, "st86x2", orgB);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/integration/connectors/{reg.Value.ConnectorId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/integration/packages/{exported.Value.Package.PackageId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/integration/jobs/{tested.Value.JobId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.PostAsJsonAsync($"/api/v1/integration/connectors/{reg.Value.ConnectorId}/test", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.PostAsJsonAsync($"/api/v1/orgs/{orgB}/integration/packages/export",
                new { caseId = s.CaseId, handoffId = s.HandoffId, connectorId = reg.Value.ConnectorId, idempotencyKey = (string?)null })).StatusCode);
    }
}
