// Batch85: knowledge platform tests — directory identity, controlled-document
// lifecycle, revision preservation, verification gating, links, search,
// scoping, concurrency, and the HTTP auth matrix.
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Equipment;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Inventory;
using DentalLab.Application.Knowledge;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class KnowledgeTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public KnowledgeTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private sealed record Seed(MembershipContext Ctx, Guid UserId, string User, Guid OrgId);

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

    private async Task<Seed> SeedOwnerAsync(string tag)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var reg = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"st85s{tag}", email = $"st85s{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", $"st85s{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var orgs = sp.GetRequiredService<OrganizationService>();
        var orgId = (await orgs.CreateAsync(userId, $"Knowledge Seed {tag}", "UTC")).Value;
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        var ctx = new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            true, await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        return new Seed(ctx, userId, $"st85s{tag}", orgId);
    }

    private static async Task<Guid> UploadPdfAsync(IServiceProvider sp, MembershipContext ctx, string name)
    {
        var svc = sp.GetRequiredService<DigitalAssetService>();
        var bytes = System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n%knowledge-test\n");
        using var content = new MemoryStream(bytes);
        var uploaded = await svc.UploadAsync(ctx, name, "application/pdf", bytes.Length, content, null);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        return uploaded.Value.AssetId;
    }

    [Fact]
    public async Task Manufacturer_Lifecycle_And_Duplicate_Rules()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("m1");
        using var scope = _factory.Services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ManufacturerService>();
        var created = await svc.CreateAsync(s.Ctx, "Ivoclar", "Ivoclar Vivadent", "Liechtenstein",
            "https://www.ivoclar.com", "support@ivoclar.example", "IV-1");
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal("Ivoclar", created.Value.Name);
        var fetched = await svc.GetAsync(s.Ctx, created.Value.ManufacturerId);
        Assert.True(fetched.IsSuccess);
        Assert.Equal("Liechtenstein", fetched.Value.Country);
        // Name uniqueness is org-scoped and exact.
        var dupe = await svc.CreateAsync(s.Ctx, "Ivoclar", null, null, null, null, null);
        Assert.Equal("conflict", dupe.Error!.Code);
        // Shape validation: short name, malformed website.
        Assert.Equal("validation", (await svc.CreateAsync(s.Ctx, "X", null, null, null, null, null)).Error!.Code);
        Assert.Equal("validation", (await svc.CreateAsync(s.Ctx, "Other", null, null, "not-a-url", null, null)).Error!.Code);
        // Update + deactivate round-trip.
        var updated = await svc.UpdateAsync(s.Ctx, created.Value.ManufacturerId, "Ivoclar", null, null, null, null, null, false);
        Assert.True(updated.IsSuccess, updated.Error?.ToString());
        Assert.False(updated.Value.IsActive);
        var listed = await svc.SearchAsync(s.Ctx, "ivoc", null);
        Assert.True(listed.IsSuccess);
        Assert.Single(listed.Value);
        // Limited member (read-only) cannot write.
        var reader = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), s.OrgId, null, false, ["knowledge.read"], 1);
        Assert.Equal("forbidden", (await svc.CreateAsync(reader, "NewCo", null, null, null, null, null)).Error!.Code);
        Assert.True((await svc.SearchAsync(reader, null, null)).IsSuccess);
        Assert.True((await svc.GetAsync(reader, created.Value.ManufacturerId)).IsSuccess);
    }

    [Fact]
    public async Task Product_Links_To_Manufacturer_And_Inventory()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("p1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var makers = sp.GetRequiredService<ManufacturerService>();
        var products = sp.GetRequiredService<ProductService>();
        var maker = (await makers.CreateAsync(s.Ctx, "Vita", null, "Germany", null, null, null)).Value;
        var inv = sp.GetRequiredService<InventoryService>();
        var item = await inv.CreateItemAsync(s.Ctx, "VIT-A2", "Vita Blank A2", null, "Ceramic", "pc", "Vita", null, "Vita", "V-98-14");
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var created = await products.CreateAsync(s.Ctx, maker.ManufacturerId, "Vita Blank", "Vitablocs",
            "VB-14", "CAT-77", "Material", "Millable blank", "Block 14", "14x14x18", item.Value.ItemId);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal("Vita", created.Value.ManufacturerName);
        Assert.Equal(item.Value.ItemId, created.Value.InternalItemId);
        // Forged manufacturer and forged inventory item are blind 404s.
        Assert.Equal("not-found", (await products.CreateAsync(s.Ctx, Guid.NewGuid(), "X2", null, null, null, "Material", null, null, null, null)).Error!.Code);
        Assert.Equal("not-found", (await products.CreateAsync(s.Ctx, maker.ManufacturerId, "X3", null, null, null, "Material", null, null, null, Guid.NewGuid())).Error!.Code);
        // Search by code; listing by manufacturer.
        var byCode = await products.SearchAsync(s.Ctx, "VB-14", null);
        Assert.True(byCode.IsSuccess);
        Assert.Single(byCode.Value);
        var byMaker = await products.ListByManufacturerAsync(s.Ctx, maker.ManufacturerId);
        Assert.True(byMaker.IsSuccess);
        Assert.Single(byMaker.Value);
        Assert.Equal("not-found", (await products.ListByManufacturerAsync(s.Ctx, Guid.NewGuid())).Error!.Code);
    }

    [Fact]
    public async Task Doc_Lifecycle_Preserves_Revisions_And_Points_Current()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("d1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var docs = sp.GetRequiredService<TechDocService>();
        var created = await docs.CreateAsync(s.Ctx, "Zirconia Handling", "HandlingInstruction", "Internal", null);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal("Draft", created.Value.Status);
        Assert.Null(created.Value.CurrentRevisionId);
        var r1 = await docs.AddRevisionAsync(s.Ctx, created.Value.DocId, null, "https://example.com/zirconia-ifu",
            "OfficialManufacturer", "https://example.com/zirconia-ifu", new DateOnly(2025, 5, 1), "en", null, "Initial capture");
        Assert.True(r1.IsSuccess, r1.Error?.ToString());
        Assert.Equal(1, r1.Value.RevisionNumber);
        Assert.Equal("Unverified", r1.Value.Verification);
        var assetId = await UploadPdfAsync(sp, s.Ctx, "zirconia-datasheet.pdf");
        var r2 = await docs.AddRevisionAsync(s.Ctx, created.Value.DocId, assetId, null,
            "OfficialManufacturer", null, null, "en", "Redistribution prohibited", "Corrected file");
        Assert.True(r2.IsSuccess, r2.Error?.ToString());
        Assert.Equal(2, r2.Value.RevisionNumber);
        Assert.Equal(r1.Value.RevisionId, r2.Value.SupersedesRevisionId);
        // History is preserved: both revisions list, current points at r2, hashes recorded.
        var full = await docs.GetAsync(s.Ctx, created.Value.DocId);
        Assert.True(full.IsSuccess, full.Error?.ToString());
        Assert.Equal(2, full.Value.Revisions.Count);
        Assert.Equal(1, full.Value.Revisions[0].RevisionNumber);
        Assert.Equal(2, full.Value.Revisions[1].RevisionNumber);
        Assert.Equal(r2.Value.RevisionId, full.Value.Doc.CurrentRevisionId);
        Assert.Equal(2, full.Value.Doc.CurrentRevisionNumber);
        Assert.NotNull(full.Value.Revisions[1].AssetFileName);
        Assert.False(string.IsNullOrWhiteSpace(full.Value.Revisions[1].AssetSha256));
        Assert.Equal("https://example.com/zirconia-ifu", full.Value.Revisions[0].ExternalUrl);
        // Exactly-one-source rule.
        var both = await docs.AddRevisionAsync(s.Ctx, created.Value.DocId, assetId, "https://example.com/x",
            "OfficialManufacturer", null, null, null, null, null);
        Assert.Equal("validation", both.Error!.Code);
        var neither = await docs.AddRevisionAsync(s.Ctx, created.Value.DocId, null, null,
            "OfficialManufacturer", null, null, null, null, null);
        Assert.Equal("validation", neither.Error!.Code);
        // Forged asset is a blind 404.
        var forged = await docs.AddRevisionAsync(s.Ctx, created.Value.DocId, Guid.NewGuid(), null,
            "OfficialManufacturer", null, null, null, null, null);
        Assert.Equal("not-found", forged.Error!.Code);
    }

    [Fact]
    public async Task Verification_Is_Distinct_From_Upload_And_Gates_Release()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("d2");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var docs = sp.GetRequiredService<TechDocService>();
        var doc = (await docs.CreateAsync(s.Ctx, "Sintering Procedure", "Procedure", "Internal", null)).Value;
        var rev = (await docs.AddRevisionAsync(s.Ctx, doc.DocId, null, "https://example.com/sinter",
            "Internal", null, null, "en", null, null)).Value;
        Assert.Equal("Unverified", rev.Verification);
        // Approval without verification is rejected — upload is not verification.
        var submitted = await docs.SubmitAsync(s.Ctx, doc.DocId, null);
        Assert.True(submitted.IsSuccess, submitted.Error?.ToString());
        Assert.Equal("InReview", submitted.Value.Status);
        Assert.Equal("conflict", (await docs.ApproveAsync(s.Ctx, doc.DocId)).Error!.Code);
        // Invalid decision values are rejected.
        Assert.Equal("validation", (await docs.VerifyAsync(s.Ctx, rev.RevisionId, "Maybe")).Error!.Code);
        var verified = await docs.VerifyAsync(s.Ctx, rev.RevisionId, "Verified");
        Assert.True(verified.IsSuccess, verified.Error?.ToString());
        Assert.Equal("Verified", verified.Value.Verification);
        Assert.NotNull(verified.Value.VerifiedByMembershipId);
        Assert.NotNull(verified.Value.VerifiedAtUtc);
        // Re-deciding a decided revision is a conflict.
        Assert.Equal("conflict", (await docs.VerifyAsync(s.Ctx, rev.RevisionId, "Rejected")).Error!.Code);
        var approved = await docs.ApproveAsync(s.Ctx, doc.DocId);
        Assert.True(approved.IsSuccess, approved.Error?.ToString());
        var released = await docs.ReleaseAsync(s.Ctx, doc.DocId);
        Assert.True(released.IsSuccess, released.Error?.ToString());
        Assert.Equal("Released", released.Value.Status);
        // Released content is frozen: verify + new steps are conflicts, but a new
        // revision reopens the document to Draft (change management, history kept).
        Assert.Equal("conflict", (await docs.VerifyAsync(s.Ctx, rev.RevisionId, "Verified")).Error!.Code);
        var reopened = await docs.AddRevisionAsync(s.Ctx, doc.DocId, null, "https://example.com/sinter-v2",
            "Internal", null, null, "en", null, "Updated information");
        Assert.True(reopened.IsSuccess, reopened.Error?.ToString());
        Assert.Equal("Draft", (await docs.GetAsync(s.Ctx, doc.DocId)).Value.Doc.Status);
    }

    [Fact]
    public async Task Status_Transitions_Are_Guarded()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("d3");
        using var scope = _factory.Services.CreateScope();
        var docs = scope.ServiceProvider.GetRequiredService<TechDocService>();
        var doc = (await docs.CreateAsync(s.Ctx, "Glaze IFU", "InstructionsForUse", "Internal", null)).Value;
        // Cannot submit without a revision; cannot approve/release straight from Draft.
        Assert.Equal("validation", (await docs.SubmitAsync(s.Ctx, doc.DocId, null)).Error!.Code);
        Assert.Equal("conflict", (await docs.ApproveAsync(s.Ctx, doc.DocId)).Error!.Code);
        Assert.Equal("conflict", (await docs.ReleaseAsync(s.Ctx, doc.DocId)).Error!.Code);
        var rev = (await docs.AddRevisionAsync(s.Ctx, doc.DocId, null, "https://example.com/glaze",
            "PublicReference", null, null, null, null, null)).Value;
        Assert.True((await docs.SubmitAsync(s.Ctx, doc.DocId, null)).IsSuccess);
        Assert.True((await docs.RequestChangesAsync(s.Ctx, doc.DocId)).IsSuccess);
        // Reviewer must be an active same-org member (checked on a draft).
        Assert.Equal("validation", (await docs.SubmitAsync(s.Ctx, doc.DocId, Guid.NewGuid())).Error!.Code);
        Assert.True((await docs.SubmitAsync(s.Ctx, doc.DocId, null)).IsSuccess);
        // Request-changes returns to Draft; archived documents reject all writes.
        Assert.True((await docs.RequestChangesAsync(s.Ctx, doc.DocId)).IsSuccess);
        Assert.Equal("Draft", (await docs.GetAsync(s.Ctx, doc.DocId)).Value.Doc.Status);
        Assert.True((await docs.SubmitAsync(s.Ctx, doc.DocId, null)).IsSuccess);
        Assert.True((await docs.VerifyAsync(s.Ctx, rev.RevisionId, "Rejected")).IsSuccess);
        // A rejected current revision still blocks approval.
        Assert.Equal("conflict", (await docs.ApproveAsync(s.Ctx, doc.DocId)).Error!.Code);
        Assert.True((await docs.ArchiveAsync(s.Ctx, doc.DocId)).IsSuccess);
        Assert.Equal("Archived", (await docs.GetAsync(s.Ctx, doc.DocId)).Value.Doc.Status);
        Assert.Equal("conflict", (await docs.AddRevisionAsync(s.Ctx, doc.DocId, null, "https://example.com/glaze-2",
            "PublicReference", null, null, null, null, null)).Error!.Code);
    }

    [Fact]
    public async Task Supersede_Links_Old_And_New_Revisions()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("d4");
        using var scope = _factory.Services.CreateScope();
        var docs = scope.ServiceProvider.GetRequiredService<TechDocService>();
        var old = (await docs.CreateAsync(s.Ctx, "Old Manual", "EquipmentManual", "Internal", null)).Value;
        var oldRev = (await docs.AddRevisionAsync(s.Ctx, old.DocId, null, "https://example.com/old",
            "OfficialManufacturer", null, null, null, null, null)).Value;
        Assert.True((await docs.SubmitAsync(s.Ctx, old.DocId, null)).IsSuccess);
        Assert.True((await docs.VerifyAsync(s.Ctx, oldRev.RevisionId, "Verified")).IsSuccess);
        Assert.True((await docs.ApproveAsync(s.Ctx, old.DocId)).IsSuccess);
        Assert.True((await docs.ReleaseAsync(s.Ctx, old.DocId)).IsSuccess);
        var next = (await docs.CreateAsync(s.Ctx, "New Manual", "EquipmentManual", "Internal", null)).Value;
        // Only released documents can be superseded; no self-supersede; target must exist.
        Assert.Equal("validation", (await docs.SupersedeAsync(s.Ctx, old.DocId, old.DocId)).Error!.Code);
        Assert.Equal("not-found", (await docs.SupersedeAsync(s.Ctx, old.DocId, Guid.NewGuid())).Error!.Code);
        Assert.Equal("conflict", (await docs.SupersedeAsync(s.Ctx, next.DocId, old.DocId)).Error!.Code);
        var done = await docs.SupersedeAsync(s.Ctx, old.DocId, next.DocId);
        Assert.True(done.IsSuccess, done.Error?.ToString());
        Assert.Equal("Superseded", done.Value.Status);
        var full = await docs.GetAsync(s.Ctx, next.DocId);
        Assert.Equal(old.DocId, full.Value.Doc.SupersedesDocId);
    }

    [Fact]
    public async Task Steps_Are_Versioned_Per_Revision_And_Validated()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("d5");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var docs = sp.GetRequiredService<TechDocService>();
        var doc = (await docs.CreateAsync(s.Ctx, "Wash Procedure", "Procedure", "Internal", null)).Value;
        var rev = (await docs.AddRevisionAsync(s.Ctx, doc.DocId, null, "https://example.com/wash",
            "Internal", null, null, "en", null, null)).Value;
        var set = await docs.SetStepsAsync(s.Ctx, rev.RevisionId, ["Load tray", "Run cycle 12 min", "Inspect and log"]);
        Assert.True(set.IsSuccess, set.Error?.ToString());
        Assert.Equal(3, set.Value.Count);
        Assert.Equal(1, set.Value[0].Position);
        var replaced = await docs.SetStepsAsync(s.Ctx, rev.RevisionId, ["Load tray", "Run cycle 14 min"]);
        Assert.True(replaced.IsSuccess, replaced.Error?.ToString());
        Assert.Equal(2, replaced.Value.Count);
        var full = await docs.GetAsync(s.Ctx, doc.DocId);
        Assert.Equal(2, full.Value.CurrentSteps.Count);
        Assert.Equal("Run cycle 14 min", full.Value.CurrentSteps[1].Text);
        // Empty and oversized step lists are rejected; forged revisions 404.
        Assert.Equal("validation", (await docs.SetStepsAsync(s.Ctx, rev.RevisionId, [])).Error!.Code);
        Assert.Equal("not-found", (await docs.SetStepsAsync(s.Ctx, Guid.NewGuid(), ["x"])).Error!.Code);
        // Frozen after release.
        Assert.True((await docs.SubmitAsync(s.Ctx, doc.DocId, null)).IsSuccess);
        Assert.True((await docs.VerifyAsync(s.Ctx, rev.RevisionId, "Verified")).IsSuccess);
        Assert.True((await docs.ApproveAsync(s.Ctx, doc.DocId)).IsSuccess);
        Assert.True((await docs.ReleaseAsync(s.Ctx, doc.DocId)).IsSuccess);
        Assert.Equal("conflict", (await docs.SetStepsAsync(s.Ctx, rev.RevisionId, ["Late edit"])).Error!.Code);
    }

    [Fact]
    public async Task Steps_Edit_After_Verify_Requires_Reverify_Before_Approve()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("d7");
        using var scope = _factory.Services.CreateScope();
        var docs = scope.ServiceProvider.GetRequiredService<TechDocService>();
        var doc = (await docs.CreateAsync(s.Ctx, "Reverify Gate Procedure", "Procedure", "Internal", null)).Value;
        var rev = (await docs.AddRevisionAsync(s.Ctx, doc.DocId, null, "https://example.com/reverify",
            "Internal", null, null, "en", null, null)).Value;
        Assert.True((await docs.SetStepsAsync(s.Ctx, rev.RevisionId, ["Load tray", "Run cycle 12 min"])).IsSuccess);
        Assert.True((await docs.SubmitAsync(s.Ctx, doc.DocId, null)).IsSuccess);
        Assert.True((await docs.VerifyAsync(s.Ctx, rev.RevisionId, "Verified")).IsSuccess);
        // Editing steps after verification invalidates the decision while in review.
        Assert.True((await docs.SetStepsAsync(s.Ctx, rev.RevisionId, ["Load tray", "Run cycle 14 min"])).IsSuccess);
        Assert.Equal("PendingVerification",
            (await docs.GetAsync(s.Ctx, doc.DocId)).Value.Doc.CurrentVerification);
        Assert.Equal("conflict", (await docs.ApproveAsync(s.Ctx, doc.DocId)).Error!.Code);
        Assert.True((await docs.VerifyAsync(s.Ctx, rev.RevisionId, "Verified")).IsSuccess);
        var approved = await docs.ApproveAsync(s.Ctx, doc.DocId);
        Assert.True(approved.IsSuccess, approved.Error?.ToString());
        Assert.Equal("Approved", approved.Value.Status);
    }

    [Fact]
    public async Task Links_Validate_Targets_And_Dedupe()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("d6");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var docs = sp.GetRequiredService<TechDocService>();
        var inv = sp.GetRequiredService<InventoryService>();
        var eq = sp.GetRequiredService<EquipmentService>();
        var item = await inv.CreateItemAsync(s.Ctx, "ZR-1", "Zirconia blank", null, "Ceramic", "pc", "Ivoclar", null, "Ivoclar", "Z-98");
        Assert.True(item.IsSuccess);
        using var locScope = _factory.Services.CreateScope();
        var loc = await locScope.ServiceProvider.GetRequiredService<InventoryService>().CreateLocationAsync(s.Ctx, "Mill");
        var machine = await eq.RegisterAsync(s.Ctx, "Mill 5", "DWX-52D", "SN-K6", "Cell A");
        Assert.True(machine.IsSuccess, machine.Error?.ToString());
        var doc = (await docs.CreateAsync(s.Ctx, "Milling Guide", "IntegrationGuide", "Internal", null)).Value;
        _ = loc;
        var l1 = await docs.AddLinkAsync(s.Ctx, doc.DocId, "InventoryItem", item.Value.ItemId);
        Assert.True(l1.IsSuccess, l1.Error?.ToString());
        Assert.Contains("ZR-1", l1.Value.TargetLabel);
        var l2 = await docs.AddLinkAsync(s.Ctx, doc.DocId, "Equipment", machine.Value.EquipmentId);
        Assert.True(l2.IsSuccess, l2.Error?.ToString());
        // Duplicates conflict; forged targets and forged docs 404; unknown kinds 422.
        Assert.Equal("conflict", (await docs.AddLinkAsync(s.Ctx, doc.DocId, "Equipment", machine.Value.EquipmentId)).Error!.Code);
        Assert.Equal("not-found", (await docs.AddLinkAsync(s.Ctx, doc.DocId, "Equipment", Guid.NewGuid())).Error!.Code);
        Assert.Equal("not-found", (await docs.AddLinkAsync(s.Ctx, Guid.NewGuid(), "Equipment", machine.Value.EquipmentId)).Error!.Code);
        Assert.Equal("validation", (await docs.AddLinkAsync(s.Ctx, doc.DocId, "Nope", machine.Value.EquipmentId)).Error!.Code);
        var full = await docs.GetAsync(s.Ctx, doc.DocId);
        Assert.Equal(2, full.Value.Links.Count);
        Assert.True((await docs.RemoveLinkAsync(s.Ctx, doc.DocId, l1.Value.LinkId)).IsSuccess);
        Assert.Equal("not-found", (await docs.RemoveLinkAsync(s.Ctx, doc.DocId, l1.Value.LinkId)).Error!.Code);
        Assert.Single((await docs.GetAsync(s.Ctx, doc.DocId)).Value.Links);
    }

    [Fact]
    public async Task Search_Is_Tenant_Scoped_Deterministic_And_Bounded()
    {
        await TestDatabaseSetup.ResetAsync();
        var a = await SeedOwnerAsync("s1");
        var b = await SeedOwnerAsync("s2");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var docs = sp.GetRequiredService<TechDocService>();
        var makers = sp.GetRequiredService<ManufacturerService>();
        var advisor = sp.GetRequiredService<KnowledgeAdvisor>();
        await docs.CreateAsync(a.Ctx, "Zebra Guide", "Other", "Internal", null);
        await docs.CreateAsync(a.Ctx, "Alpha Guide", "Other", "Internal", null);
        await docs.CreateAsync(a.Ctx, "Mid Guide", "Other", "Internal", null);
        await docs.CreateAsync(b.Ctx, "Alpha Guide", "Other", "Internal", null);
        await makers.CreateAsync(a.Ctx, "Zebra Corp", null, null, null, null, null);
        var mine = await docs.SearchAsync(a.Ctx, "Guide", null, null);
        Assert.True(mine.IsSuccess);
        Assert.Equal(3, mine.Value.Count);
        Assert.Equal("Alpha Guide", mine.Value[0].Title);
        Assert.Equal("Mid Guide", mine.Value[1].Title);
        Assert.Equal("Zebra Guide", mine.Value[2].Title);
        var theirs = await docs.SearchAsync(b.Ctx, "Guide", null, null);
        Assert.Single(theirs.Value);
        // Federated search composes directory + documents, same-tenant only.
        var fed = await advisor.SearchAsync(a.Ctx, "Zebra", "all");
        Assert.True(fed.IsSuccess, fed.Error?.ToString());
        Assert.Single(fed.Value.Manufacturers);
        Assert.Single(fed.Value.Documents);
        var fedB = await advisor.SearchAsync(b.Ctx, "Zebra", "all");
        Assert.True(fedB.IsSuccess);
        Assert.Empty(fedB.Value.Manufacturers);
        Assert.Empty(fedB.Value.Documents);
        Assert.Equal("validation", (await advisor.SearchAsync(a.Ctx, "", "all")).Error!.Code);
        Assert.Equal("validation", (await advisor.SearchAsync(a.Ctx, "x", "bogus")).Error!.Code);
        // Type/status filters narrow; unknown values are validation errors.
        var typed = await docs.SearchAsync(a.Ctx, null, "Other", null);
        Assert.Equal(3, typed.Value.Count);
        Assert.Equal("validation", (await docs.SearchAsync(a.Ctx, null, "Bogus", null)).Error!.Code);
    }

    [Fact]
    public async Task Restricted_Docs_Are_Blind_404_For_Readers()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("r1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var docs = sp.GetRequiredService<TechDocService>();
        var pub = (await docs.CreateAsync(s.Ctx, "Open Notice", "Other", "Internal", null)).Value;
        var sec = (await docs.CreateAsync(s.Ctx, "Supplier Contract", "Other", "Restricted", null)).Value;
        // Readers see Released only: drive the public doc through verify/approve/release.
        var pubRev = (await docs.AddRevisionAsync(s.Ctx, pub.DocId, null, "https://example.com/open",
            "Internal", null, null, null, null, null)).Value;
        Assert.True((await docs.SubmitAsync(s.Ctx, pub.DocId, null)).IsSuccess);
        Assert.True((await docs.VerifyAsync(s.Ctx, pubRev.RevisionId, "Verified")).IsSuccess);
        Assert.True((await docs.ApproveAsync(s.Ctx, pub.DocId)).IsSuccess);
        Assert.True((await docs.ReleaseAsync(s.Ctx, pub.DocId)).IsSuccess);
        var reader = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), s.OrgId, null, false, ["knowledge.read"], 1);
        Assert.True((await docs.GetAsync(reader, pub.DocId)).IsSuccess);
        Assert.Equal("not-found", (await docs.GetAsync(reader, sec.DocId)).Error!.Code);
        var listed = await docs.SearchAsync(reader, null, null, null);
        Assert.True(listed.IsSuccess);
        Assert.DoesNotContain(listed.Value, d => d.DocId == sec.DocId);
        Assert.Contains(listed.Value, d => d.DocId == pub.DocId);
        Assert.Equal("forbidden", (await docs.VerificationQueueAsync(reader)).Error!.Code);
    }

    [Fact]
    public async Task Reader_Visibility_Is_Released_Only()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("r2");
        using var scope = _factory.Services.CreateScope();
        var docs = scope.ServiceProvider.GetRequiredService<TechDocService>();
        var doc = (await docs.CreateAsync(s.Ctx, "Reader Gate Doc", "Other", "Internal", null)).Value;
        var rev = (await docs.AddRevisionAsync(s.Ctx, doc.DocId, null, "https://example.com/reader-gate",
            "Internal", null, null, null, null, null)).Value;
        var reader = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), s.OrgId, null, false, ["knowledge.read"], 1);
        // Draft is omitted from reader search and direct GET is a generic not-found.
        Assert.DoesNotContain((await docs.SearchAsync(reader, "Reader Gate", null, null)).Value,
            d => d.DocId == doc.DocId);
        Assert.Equal("not-found", (await docs.GetAsync(reader, doc.DocId)).Error!.Code);
        // Release it: readers can now list and render it.
        Assert.True((await docs.SubmitAsync(s.Ctx, doc.DocId, null)).IsSuccess);
        Assert.True((await docs.VerifyAsync(s.Ctx, rev.RevisionId, "Verified")).IsSuccess);
        Assert.True((await docs.ApproveAsync(s.Ctx, doc.DocId)).IsSuccess);
        Assert.True((await docs.ReleaseAsync(s.Ctx, doc.DocId)).IsSuccess);
        Assert.Contains((await docs.SearchAsync(reader, "Reader Gate", null, null)).Value,
            d => d.DocId == doc.DocId);
        var released = await docs.GetAsync(reader, doc.DocId);
        Assert.True(released.IsSuccess, released.Error?.ToString());
        Assert.Equal("Released", released.Value.Doc.Status);
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Knowledge_Writes()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("w1");
        using var scope = _factory.Services.CreateScope();
        var docs = scope.ServiceProvider.GetRequiredService<TechDocService>();
        var doc = (await docs.CreateAsync(s.Ctx, "Some Doc", "Other", "Internal", null)).Value;
        using var suspendedScope = _factory.Services.CreateScope();
        var spSuspended = suspendedScope.ServiceProvider;
        var db = spSuspended.GetRequiredService<OperationsDbContext>();
        var o = await db.Organizations.IgnoreQueryFilters().SingleAsync(x => x.OrgId == s.OrgId);
        o.Status = OrgStatus.Suspended;
        await db.SaveChangesAsync();
        var svcSuspended = spSuspended.GetRequiredService<TechDocService>();
        Assert.Equal("forbidden", (await svcSuspended.CreateAsync(s.Ctx, "Blocked", "Other", "Internal", null)).Error!.Code);
        Assert.Equal("forbidden", (await svcSuspended.AddRevisionAsync(s.Ctx, doc.DocId, null, "https://example.com/x",
            "Internal", null, null, null, null, null)).Error!.Code);
        // Reads still work under suspension.
        Assert.True((await svcSuspended.GetAsync(s.Ctx, doc.DocId)).IsSuccess);
    }

    [Fact]
    public async Task Concurrency_Conflict_On_Doc_Update()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("c1");
        using var scopeA = _factory.Services.CreateScope();
        using var scopeB = _factory.Services.CreateScope();
        var svcA = scopeA.ServiceProvider.GetRequiredService<TechDocService>();
        var svcB = scopeB.ServiceProvider.GetRequiredService<TechDocService>();
        var created = await svcA.CreateAsync(s.Ctx, "Concurrent Doc", "Other", "Internal", null);
        Assert.True(created.IsSuccess);
        // Prime both contexts with the same row version, then race the updates.
        Assert.True((await svcA.GetAsync(s.Ctx, created.Value.DocId)).IsSuccess);
        Assert.True((await svcB.GetAsync(s.Ctx, created.Value.DocId)).IsSuccess);
        Assert.True((await svcA.UpdateAsync(s.Ctx, created.Value.DocId, "Concurrent Doc A", "Other", "Internal")).IsSuccess);
        Assert.Equal("conflict", (await svcB.UpdateAsync(s.Ctx, created.Value.DocId, "Concurrent Doc B", "Other", "Internal")).Error!.Code);
    }

    [Fact]
    public async Task Knowledge_Endpoints_Are_Behind_Auth()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("a1");
        using var scope = _factory.Services.CreateScope();
        var docs = scope.ServiceProvider.GetRequiredService<TechDocService>();
        var doc = (await docs.CreateAsync(s.Ctx, "Auth Doc", "Other", "Internal", null)).Value;
        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{s.OrgId}/knowledge/manufacturers")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/knowledge/documents/{doc.DocId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{s.OrgId}/knowledge/search?q=x&kind=all")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/knowledge/documents", new { })).StatusCode);
    }

    [Fact]
    public async Task CrossOrg_Knowledge_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("a2");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var makers = sp.GetRequiredService<ManufacturerService>();
        var docs = sp.GetRequiredService<TechDocService>();
        var maker = (await makers.CreateAsync(s.Ctx, "Foreign-Proof Inc", null, null, null, null, null)).Value;
        var doc = (await docs.CreateAsync(s.Ctx, "Foreign-Proof Doc", "Other", "Internal", null)).Value;
        var rev = (await docs.AddRevisionAsync(s.Ctx, doc.DocId, null, "https://example.com/fp",
            "Internal", null, null, null, null, null)).Value;
        var clientB = _factory.CreateClient();
        var reg = await clientB.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = "st85x2", email = "st85x2@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await clientB.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", "st85x2@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var memberless = await clientB.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "st85x2", password = Pw });
        memberless.EnsureSuccessStatusCode();
        var ml = await memberless.Content.ReadFromJsonAsync<JsonElement>();
        clientB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ml.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        var created = await clientB.PostAsJsonAsync("/api/v1/orgs", new { legalName = "Foreign Lab 85", timeZone = "UTC" });
        var orgB = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var scoped = await LoginClientAsync(_factory, "st85x2", orgB);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/knowledge/manufacturers/{maker.ManufacturerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/knowledge/documents/{doc.DocId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.PostAsJsonAsync($"/api/v1/knowledge/documents/{doc.DocId}/revisions", new
            {
                assetId = (Guid?)null,
                externalUrl = "https://example.com/evil",
                sourceType = "Unverified",
                sourceUrl = (string?)null,
                publicationDate = (string?)null,
                language = (string?)null,
                licenseNote = (string?)null,
                reason = (string?)null
            })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.PostAsJsonAsync($"/api/v1/knowledge/revisions/{rev.RevisionId}/verify", new { decision = "Verified" })).StatusCode);
        // Forged link target inside the attacker's own doc is also a 404 (victim ids don't resolve there).
        var ownDoc = await scoped.PostAsJsonAsync($"/api/v1/orgs/{orgB}/knowledge/documents",
            new { title = "Attacker Doc", type = "Other", access = "Internal", supersedesDocId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, ownDoc.StatusCode);
        var ownId = (await ownDoc.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("docId").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.PostAsJsonAsync($"/api/v1/knowledge/documents/{ownId}/links",
                new { targetKind = "Equipment", targetId = Guid.NewGuid() })).StatusCode);
    }

    [Fact]
    public async Task Context_Returns_Linked_Docs_With_Sources_Or_Gap_Notes()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedOwnerAsync("k1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var docs = sp.GetRequiredService<TechDocService>();
        var advisor = sp.GetRequiredService<KnowledgeAdvisor>();
        var inv = sp.GetRequiredService<InventoryService>();
        var item = await inv.CreateItemAsync(s.Ctx, "CTX-1", "Context Blank", null, "Ceramic", "pc", null, null, null, null);
        Assert.True(item.IsSuccess);
        var empty = await advisor.GetContextAsync(s.Ctx, "InventoryItem", item.Value.ItemId);
        Assert.True(empty.IsSuccess, empty.Error?.ToString());
        Assert.Empty(empty.Value.LinkedDocs);
        Assert.NotEmpty(empty.Value.Notes);
        Assert.NotEmpty(empty.Value.Sources);
        var doc = (await docs.CreateAsync(s.Ctx, "Blank Handling", "HandlingInstruction", "Internal", null)).Value;
        var rev = (await docs.AddRevisionAsync(s.Ctx, doc.DocId, null, "https://example.com/blank",
            "OfficialManufacturer", null, null, "en", null, null)).Value;
        Assert.True((await docs.AddLinkAsync(s.Ctx, doc.DocId, "InventoryItem", item.Value.ItemId)).IsSuccess);
        var linked = await advisor.GetContextAsync(s.Ctx, "InventoryItem", item.Value.ItemId);
        Assert.True(linked.IsSuccess, linked.Error?.ToString());
        Assert.Single(linked.Value.LinkedDocs);
        Assert.Equal("Blank Handling", linked.Value.LinkedDocs[0].Title);
        Assert.NotEmpty(linked.Value.LinkedDocs[0].Sources);
        Assert.Contains(linked.Value.Notes, n => n.Contains("unverified", StringComparison.OrdinalIgnoreCase));
        // Forged targets are blind 404s.
        Assert.Equal("not-found", (await advisor.GetContextAsync(s.Ctx, "InventoryItem", Guid.NewGuid())).Error!.Code);
        Assert.Equal("validation", (await advisor.GetContextAsync(s.Ctx, "Bogus", item.Value.ItemId)).Error!.Code);
        _ = rev;
    }
}
