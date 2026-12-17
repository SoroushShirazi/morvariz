// Module 03: Smart Prescription Builder end-to-end integration tests.
// Real API host + SQL Server test DB. Covers template lifecycle/versioning,
// clinic discovery/drafts/uploads/validation/submission to real Cases,
// historical rendering, lab revision requests + clinic amendments, security
// isolation, and audit evidence.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class SmartPrescriptionTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private static readonly byte[] PngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/p9sAAAAASUVORK5CYII=");
    private readonly ApiFactory _factory;

    public SmartPrescriptionTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();

    private async Task<HttpClient> LoginAsync(string userOrEmail, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            body.GetProperty("tokens").GetProperty("accessToken").GetString());
        return client;
    }

    private async Task RegisterConfirmAsync(HttpClient client, string user, string email)
    {
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
    }

    private async Task<Guid> CreateOrgAsync(HttpClient owner, string name)
    {
        var response = await owner.PostAsJsonAsync("/api/v1/orgs", new { legalName = name, timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
    }

    private async Task<Guid> CreateClinicAsync(HttpClient owner, Guid orgId, string name)
    {
        var response = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics", new
        {
            name, contactName = (string?)null, email = (string?)null, phone = (string?)null,
            address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
    }

    private async Task<(HttpClient Client, Guid MembershipId)> InvitePortalAsync(
        HttpClient owner, Guid orgId, Guid clinicId, string email, string user, string roleName)
    {
        var dentist = await owner.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Dr Rx", email, phone = (string?)null, specialty = (string?)null });
        Assert.Equal(HttpStatusCode.Created, dentist.StatusCode);
        var roles = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        var roleId = roles.EnumerateArray().Single(r => r.GetProperty("name").GetString() == roleName)
            .GetProperty("roleId").GetGuid();
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roleId }, clinicId });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var membershipId = (await accept.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("membershipId").GetGuid();
        return (await LoginAsync(user, orgId), membershipId);
    }

    private async Task<(HttpClient Client, Guid MembershipId)> InviteLabAsync(
        HttpClient owner, Guid orgId, string email, string user, string[] permissions)
    {
        var roleName = $"Rx Lab {Guid.NewGuid():N}"[..24];
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/roles", new { name = roleName });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var roleId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roleId").GetGuid();
        var put = await owner.PutAsJsonAsync($"/api/v1/roles/{roleId}/permissions", new { permissions });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roleId } });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var membershipId = (await accept.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("membershipId").GetGuid();
        return (await LoginAsync(user, orgId), membershipId);
    }

    private async Task<Guid> CreateCatalogItemAsync(HttpClient owner, Guid orgId, string code, string name, string category)
    {
        var response = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items", new
        {
            code, name, category, unit = "unit", basePrice = 120m, currency = "USD", description = (string?)null
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
    }

    private async Task<Guid> CreateMaterialAsync(HttpClient owner, Guid orgId, string sku, string name)
    {
        var response = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory/items", new
        {
            sku, name, description = (string?)null, category = "Material", unit = "pc",
            supplier = (string?)null, reorderThreshold = (decimal?)null, manufacturer = "Amann",
            manufacturerProductCode = "ZR-1", barcode = (string?)null, trackingMode = "None",
            requiresExpiry = false, requiresInspection = false, itemStatus = "Active"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
    }

    private static Dictionary<string, string> Labels(string en, string fa) =>
        new() { ["en"] = en, ["fa"] = fa };

    private static Dictionary<string, object?> Field(
        string key, string type, string en, string fa, int order,
        bool required = false, string? binding = null, string? optionsSource = null,
        Dictionary<string, object?>? extra = null)
    {
        var field = new Dictionary<string, object?>
        {
            ["key"] = key, ["type"] = type, ["labels"] = Labels(en, fa),
            ["helpTexts"] = new Dictionary<string, string>(), ["placeholders"] = new Dictionary<string, string>(),
            ["required"] = required, ["order"] = order, ["multiple"] = true,
            ["binding"] = binding, ["optionsSource"] = optionsSource,
            ["optionsFilter"] = null, ["shadeSystemFieldKey"] = null,
            ["options"] = Array.Empty<object>(), ["validation"] = null,
            ["visibility"] = null, ["requiredWhen"] = null, ["attachment"] = null
        };
        if (extra is not null)
            foreach (var kv in extra) field[kv.Key] = kv.Value;
        return field;
    }

    private static Dictionary<string, object?> SchemaPayload(
        string name = "Zirconia Crown", string? faName = null, int maxTeeth = 4,
        bool includeMaterial = true, bool includeOptionalConditional = true, bool includeScan = true,
        int schemaVersion = 1)
    {
        var fields = new List<Dictionary<string, object?>>
        {
            Field("patient_ref", "text", "Patient reference", "شناسه بیمار", 1, required: true, binding: "patientRef"),
            Field("product", "catalogItem", "Product", "محصول", 2, required: true, binding: "catalogItem",
                optionsSource: "catalogItems", extra: new() { ["optionsFilter"] = "Crown" }),
            Field("teeth", "toothSelector", "Teeth", "دندان‌ها", 3, required: true, binding: "tooth",
                extra: new() { ["validation"] = new Dictionary<string, object?> { ["minItems"] = 1, ["maxItems"] = maxTeeth } }),
            Field("shade_system", "select", "Shade system", "سیستم رنگ", 4, required: true, binding: "shadeSystem",
                optionsSource: "shadeSystems"),
            Field("shade", "shadeSelector", "Shade", "رنگ", 5, required: true, binding: "shade",
                optionsSource: "shadeValues", extra: new() { ["shadeSystemFieldKey"] = "shade_system" }),
            Field("quantity", "integer", "Quantity", "تعداد", 6, binding: "quantity",
                extra: new() { ["validation"] = new Dictionary<string, object?> { ["min"] = 1, ["max"] = 5 } })
        };
        if (includeMaterial)
            fields.Add(Field("material", "materialSelector", "Material", "متریال", 7, binding: "material",
                optionsSource: "materials"));
        if (includeOptionalConditional)
            fields.Add(Field("implant", "text", "Implant system", "سیستم ایمپلنت", 8, binding: "implantSystem",
                extra: new()
                {
                    ["visibility"] = new Dictionary<string, object?> { ["field"] = "material", ["operator"] = "exists" }
                }));
        fields.Add(Field("priority", "select", "Priority", "اولویت", 9, required: true, binding: "priority",
            optionsSource: "static", extra: new()
            {
                ["options"] = new object[]
                {
                    new Dictionary<string, object?> { ["value"] = "Normal", ["labels"] = Labels("Normal", "عادی"), ["isActive"] = true },
                    new Dictionary<string, object?> { ["value"] = "Rush", ["labels"] = Labels("Rush", "فوری"), ["isActive"] = true }
                }
            }));
        fields.Add(Field("due_date", "date", "Due date", "تاریخ تحویل", 10, binding: "dueDate"));
        fields.Add(Field("notes", "textarea", "Notes", "توضیحات", 11, binding: "notes"));
        if (includeScan)
            fields.Add(Field("scan", "attachment", "Scan file", "فایل اسکن", 12, required: true,
                extra: new()
                {
                    ["attachment"] = new Dictionary<string, object?>
                    {
                        ["category"] = "Scan", ["allowedContentTypes"] = new[] { "image/png", "application/pdf", "model/stl" },
                        ["maxFiles"] = 2, ["maxFileSizeBytes"] = 5_000_000
                    }
                }));
        var schema = new Dictionary<string, object?>
        {
            ["schemaVersion"] = schemaVersion,
            ["name"] = name, ["description"] = "Configurable dental prescription",
            ["nameTranslations"] = Labels(name, faName ?? "روکش زیرکونیا"),
            ["descriptionTranslations"] = Labels("Configurable dental prescription", "نسخه قابل تنظیم"),
            ["defaultLanguage"] = "en", ["supportedLanguages"] = new[] { "en", "fa" },
            ["productCategory"] = "Crown",
            ["sections"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["key"] = "order",
                    ["labels"] = Labels("Order information", "اطلاعات سفارش"),
                    ["helpTexts"] = new Dictionary<string, string>(), ["order"] = 1,
                    ["fields"] = fields
                }
            },
            ["rules"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["key"] = "rush_requires_notes",
                    ["when"] = new Dictionary<string, object?> { ["field"] = "priority", ["operator"] = "equals", ["value"] = "Rush" },
                    ["requiredFields"] = new[] { "notes" }, ["forbiddenFields"] = Array.Empty<string>(),
                    ["message"] = Labels("Notes are required for rush orders.", "برای سفارش فوری توضیحات الزامی است.")
                }
            }
        };
        return schema;
    }

    private async Task<Guid> CreateTemplateAsync(HttpClient owner, Guid orgId, string code,
        Dictionary<string, object?>? schema = null, string? faName = null)
    {
        var response = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/prescriptions/templates",
            new { code, schema = schema ?? SchemaPayload() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("template").GetProperty("templateId").GetGuid();
    }

    private async Task<Guid> PublishTemplateAsync(HttpClient owner, Guid orgId, Guid templateId, string? notes = null)
    {
        var response = await owner.PostAsJsonAsync(
            $"/api/v1/orgs/{orgId}/prescriptions/templates/{templateId}/publish",
            new { versionNotes = notes ?? "Published in test" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("published").GetProperty("versionId").GetGuid();
    }

    private async Task<JsonElement> UploadAsync(HttpClient client, byte[] bytes, string fileName, string contentType)
    {
        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(content, "file", fileName);
        var response = await client.PostAsync("/api/v1/portal/prescriptions/uploads", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<HttpResponseMessage> PostWithKeyAsync(HttpClient client, string path, object body, string? key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body)
        };
        if (key is not null) request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    private static Dictionary<string, object?> ValidValues(
        Guid productId, Guid materialId, Guid assetId, params string[] teeth) => new()
    {
        ["patient_ref"] = "PAT-RX-001",
        ["product"] = productId.ToString(),
        ["teeth"] = teeth.Length == 0 ? new[] { "16", "21" } : teeth,
        ["shade_system"] = "VITA_CLASSICAL",
        ["shade"] = "VITA_CLASSICAL:A2",
        ["material"] = materialId.ToString(),
        ["quantity"] = 1,
        ["priority"] = "Normal",
        ["notes"] = "Please verify margins and contacts.",
        ["scan"] = new[] { assetId.ToString() }
    };

    private sealed record Setup(
        HttpClient Owner, HttpClient ClinicA, HttpClient ClinicB, Guid PortalAClinicId, Guid PortalBClinicId,
        Guid OrgId, Guid ClinicAId, Guid ClinicBId, Guid ProductId, Guid MaterialId,
        Guid TemplateId, Guid TemplateVersionId, string OwnerUser, string ClinicAUser, string ClinicBUser);

    private async Task<Setup> SetupAsync(string tag, bool publish = true, bool includeScan = true,
        Dictionary<string, object?>? schemaOverride = null)
    {
        await TestDatabaseSetup.ResetAsync();
        var ownerUser = $"rxowner{tag}";
        await RegisterConfirmAsync(Anonymous, ownerUser, $"{ownerUser}@lab.test");
        var memberless = await LoginAsync(ownerUser);
        var orgId = await CreateOrgAsync(memberless, $"Rx Lab {tag}");
        var owner = await LoginAsync(ownerUser, orgId);
        var clinicA = await CreateClinicAsync(owner, orgId, $"Rx Clinic A {tag}");
        var clinicB = await CreateClinicAsync(owner, orgId, $"Rx Clinic B {tag}");
        var userA = $"rxca{tag}";
        var (clinicAClient, portalAMembership) = await InvitePortalAsync(owner, orgId, clinicA, $"{userA}@clinic.test", userA, "Clinic Owner");
        var userB = $"rxcb{tag}";
        var (clinicBClient, _) = await InvitePortalAsync(owner, orgId, clinicB, $"{userB}@clinic.test", userB, "Clinic Owner");
        var productId = await CreateCatalogItemAsync(owner, orgId, $"ZIR-{tag}", "Zirconia Crown", "Crown");
        await CreateCatalogItemAsync(owner, orgId, $"BRG-{tag}", "Bridge Framework", "Bridge");
        var materialId = await CreateMaterialAsync(owner, orgId, $"ZR-{tag}", "Zirconia Block");
        var templateId = await CreateTemplateAsync(owner, orgId, $"ZIRCR-{tag}"[..Math.Min(40, $"ZIRCR-{tag}".Length)],
            schemaOverride ?? SchemaPayload(includeScan: includeScan, maxTeeth: 4));
        var versionId = publish ? await PublishTemplateAsync(owner, orgId, templateId) : Guid.Empty;
        return new Setup(owner, clinicAClient, clinicBClient, portalAMembership, Guid.Empty,
            orgId, clinicA, clinicB, productId, materialId, templateId, versionId, ownerUser, userA, userB);
    }

    [Fact]
    public async Task Template_Lifecycle_Validate_Preview_Publish_Versions_Compare_And_Archive()
    {
        var s = await SetupAsync("life", publish: false);
        var baseUrl = $"/api/v1/orgs/{s.OrgId}/prescriptions";

        // Draft starts at v1 with a validated schema.
        var details = await s.Owner.GetFromJsonAsync<JsonElement>($"{baseUrl}/templates/{s.TemplateId}");
        Assert.Equal("Draft", details.GetProperty("template").GetProperty("status").GetString());
        Assert.Equal(1, details.GetProperty("draft").GetProperty("versionNumber").GetInt32());
        Assert.Equal(JsonValueKind.Null, details.GetProperty("published").ValueKind);

        var validate = await s.Owner.PostAsync($"{baseUrl}/templates/{s.TemplateId}/validate", null);
        Assert.Equal(HttpStatusCode.OK, validate.StatusCode);
        var validateBody = await validate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(validateBody.GetProperty("valid").GetBoolean());
        Assert.Contains("patientRef", validateBody.GetProperty("bindings").EnumerateArray().Select(x => x.GetString()));

        // Preview evaluates conditional dependencies without creating cases.
        var previewReq = await s.Owner.PostAsJsonAsync($"{baseUrl}/templates/{s.TemplateId}/preview", new
        {
            values = new Dictionary<string, object?>
            {
                ["patient_ref"] = "PREVIEW-1",
                ["product"] = s.ProductId.ToString(),
                ["teeth"] = new[] { "16" },
                ["shade_system"] = "VITA_CLASSICAL",
                ["shade"] = "VITA_CLASSICAL:A2",
                ["priority"] = "Rush",
                ["implant"] = "STALE-HIDDEN"
            }
        });
        Assert.Equal(HttpStatusCode.OK, previewReq.StatusCode);
        var preview = await previewReq.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(preview.GetProperty("valid").GetBoolean()); // notes required by rule, scan missing
        Assert.Equal(1, preview.GetProperty("hiddenFieldCount").GetInt32());
        Assert.DoesNotContain("implant", preview.GetProperty("normalizedValues").EnumerateObject().Select(x => x.Name));

        // Publishing v1; published version becomes immutable.
        var v1 = await PublishTemplateAsync(s.Owner, s.OrgId, s.TemplateId, "First release");
        var v1DetailBefore = await s.Owner.GetFromJsonAsync<JsonElement>($"{baseUrl}/templates/{s.TemplateId}/versions/{v1}");
        Assert.Equal("Published", v1DetailBefore.GetProperty("status").GetString());
        Assert.Equal("Zirconia Crown", v1DetailBefore.GetProperty("schema").GetProperty("name").GetString());
        var v1SchemaJson = v1DetailBefore.GetProperty("schema").GetRawText();

        // Editing after publication creates a new draft v2 and leaves v1 untouched.
        var changedSchema = SchemaPayload(maxTeeth: 6, includeOptionalConditional: false);
        var updateDraft = await s.Owner.PutAsJsonAsync($"{baseUrl}/templates/{s.TemplateId}/draft", new { schema = changedSchema });
        Assert.Equal(HttpStatusCode.OK, updateDraft.StatusCode);
        var updated = await updateDraft.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, updated.GetProperty("draft").GetProperty("versionNumber").GetInt32());
        Assert.Equal(1, updated.GetProperty("published").GetProperty("versionNumber").GetInt32());
        var v1Again = await s.Owner.GetFromJsonAsync<JsonElement>($"{baseUrl}/templates/{s.TemplateId}/versions/{v1}");
        Assert.Equal(v1SchemaJson, v1Again.GetProperty("schema").GetRawText());

        var v2 = await PublishTemplateAsync(s.Owner, s.OrgId, s.TemplateId, "Second release");
        Assert.NotEqual(v1, v2);
        var versions = await s.Owner.GetFromJsonAsync<JsonElement>($"{baseUrl}/templates/{s.TemplateId}/versions");
        Assert.Equal(2, versions.GetArrayLength());
        Assert.Equal("Published", versions.EnumerateArray().Single(v => v.GetProperty("versionNumber").GetInt32() == 2).GetProperty("status").GetString());
        Assert.Equal("Archived", versions.EnumerateArray().Single(v => v.GetProperty("versionNumber").GetInt32() == 1).GetProperty("status").GetString());

        var compare = await s.Owner.GetFromJsonAsync<JsonElement>($"{baseUrl}/templates/{s.TemplateId}/compare?from={v1}&to={v2}");
        var diff = compare.GetProperty("diff");
        Assert.Contains(diff.GetProperty("removedFields").EnumerateArray().Select(x => x.GetString()), x => x == "implant");
        Assert.Contains(diff.GetProperty("changedFields").EnumerateArray(),
            c => c.GetProperty("fieldKey").GetString() == "teeth" && c.GetProperty("kind").GetString() == "validation_changed");
        Assert.Contains(diff.GetProperty("compatibility").EnumerateArray(),
            c => c.GetProperty("code").GetString() == "historical_values_unmapped");

        // Duplicate creates a new draft template without copying prescriptions/cases.
        var duplicate = await s.Owner.PostAsJsonAsync($"{baseUrl}/templates/{s.TemplateId}/duplicate",
            new { code = $"ZIRCOPY-{s.OrgId:N}"[..24], name = "Zirconia Crown Copy" });
        Assert.Equal(HttpStatusCode.Created, duplicate.StatusCode);
        var dup = await duplicate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(s.TemplateId, dup.GetProperty("template").GetProperty("templateId").GetGuid());
        Assert.Equal("Draft", dup.GetProperty("template").GetProperty("status").GetString());
        Assert.Equal("Zirconia Crown Copy", dup.GetProperty("draft").GetProperty("schema").GetProperty("name").GetString());

        // Archive hides from clinic discovery while keeping version history readable.
        var archive = await s.Owner.PostAsync($"{baseUrl}/templates/{s.TemplateId}/archive", null);
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        Assert.Equal("Archived", (await archive.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("template").GetProperty("status").GetString());
        var portalList = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/prescriptions/templates?lang=en");
        Assert.DoesNotContain(portalList.EnumerateArray(), t => t.GetProperty("templateId").GetGuid() == s.TemplateId);
        Assert.Equal(HttpStatusCode.OK,
            (await s.Owner.GetAsync($"{baseUrl}/templates/{s.TemplateId}/versions/{v1}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await s.Owner.PutAsJsonAsync($"{baseUrl}/templates/{s.TemplateId}/draft", new { schema = changedSchema })).StatusCode);
    }

    [Fact]
    public async Task Clinic_Draft_Upload_Submit_Creates_Case_With_Snapshot_And_Attachment()
    {
        var s = await SetupAsync("flow");
        // Clinic discovery + localized template + lookups
        var list = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/prescriptions/templates?lang=fa");
        var item = Assert.Single(list.EnumerateArray());
        Assert.Equal("روکش زیرکونیا", item.GetProperty("name").GetString());
        var template = await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/prescriptions/templates/{s.TemplateId}?lang=en");
        Assert.Equal("Zirconia Crown", template.GetProperty("name").GetString());
        var lookups = template.GetProperty("lookups");
        Assert.Equal(52, lookups.GetProperty("teeth").GetArrayLength());
        Assert.Contains(lookups.GetProperty("catalogItems").EnumerateArray(),
            c => c.GetProperty("itemId").GetGuid() == s.ProductId && !c.TryGetProperty("basePrice", out _));
        Assert.Contains(lookups.GetProperty("materials").EnumerateArray(),
            m => m.GetProperty("itemId").GetGuid() == s.MaterialId && m.GetProperty("manufacturer").GetString() == "Amann");
        Assert.True(lookups.GetProperty("shadeSystems").GetArrayLength() >= 3);
        Assert.Contains(lookups.GetProperty("shadeValues").EnumerateArray(),
            x => x.GetProperty("code").GetString() == "VITA_CLASSICAL:A2");

        // Upload a private attachment (not yet linked to a case).
        var upload = await UploadAsync(s.ClinicA, PngBytes, "scan16.png", "image/png");
        var assetId = upload.GetProperty("assetId").GetGuid();
        Assert.Equal(1, upload.GetProperty("version").GetInt32());
        var ownDownload = await s.ClinicA.GetAsync($"/api/v1/portal/prescriptions/uploads/{assetId}/content");
        Assert.Equal(HttpStatusCode.OK, ownDownload.StatusCode);
        Assert.Equal(PngBytes, await ownDownload.Content.ReadAsByteArrayAsync());

        // Create draft with idempotency, duplicate create returns same draft.
        var partial = new Dictionary<string, object?>
        {
            ["patient_ref"] = "PAT-RX-001",
            ["product"] = s.ProductId.ToString(),
            ["teeth"] = new[] { "16", "21" }
        };
        var create1 = await PostWithKeyAsync(s.ClinicA, "/api/v1/portal/prescriptions/drafts",
            new { templateId = s.TemplateId, values = partial }, "rx-draft-1");
        Assert.Equal(HttpStatusCode.Created, create1.StatusCode);
        var draft = await create1.Content.ReadFromJsonAsync<JsonElement>();
        var draftId = draft.GetProperty("draftId").GetGuid();
        Assert.Equal(s.TemplateVersionId, draft.GetProperty("templateVersionId").GetGuid());
        Assert.False(draft.GetProperty("templateStale").GetBoolean());
        var replay = await PostWithKeyAsync(s.ClinicA, "/api/v1/portal/prescriptions/drafts",
            new { templateId = s.TemplateId, values = partial }, "rx-draft-1");
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(draftId, (await replay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("draftId").GetGuid());

        // Draft save rejects field-key injection.
        var injection = await s.ClinicA.PutAsJsonAsync($"/api/v1/portal/prescriptions/drafts/{draftId}", new
        {
            values = new Dictionary<string, object?>(partial) { ["evil_field"] = "boom" }
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, injection.StatusCode);

        // Save full values and reload (draft restoration).
        var full = ValidValues(s.ProductId, s.MaterialId, assetId);
        var save = await s.ClinicA.PutAsJsonAsync($"/api/v1/portal/prescriptions/drafts/{draftId}",
            new { values = full, expectedRowVersion = draft.GetProperty("rowVersion").GetString() });
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        var saved = await save.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("PAT-RX-001", saved.GetProperty("patientRef").GetString());
        Assert.Contains(saved.GetProperty("attachments").EnumerateArray(),
            a => a.GetProperty("assetId").GetGuid() == assetId && a.GetProperty("fileName").GetString() == "scan16.png");
        var drafts = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/prescriptions/drafts");
        Assert.Contains(drafts.GetProperty("items").EnumerateArray(), d => d.GetProperty("draftId").GetGuid() == draftId);
        var reloaded = await s.ClinicA.GetFromJsonAsync<JsonElement>($"/api/v1/portal/prescriptions/drafts/{draftId}");
        Assert.Equal("PAT-RX-001", reloaded.GetProperty("values").GetProperty("patient_ref").GetString());

        var validate = await s.ClinicA.PostAsJsonAsync($"/api/v1/portal/prescriptions/drafts/{draftId}/validate",
            new { values = full });
        Assert.Equal(HttpStatusCode.OK, validate.StatusCode);
        var validateBody = await validate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(validateBody.GetProperty("valid").GetBoolean());

        // Submit creates a real Submitted Case, links the file, snapshots v1.
        var submit = await PostWithKeyAsync(s.ClinicA, $"/api/v1/portal/prescriptions/drafts/{draftId}/submit",
            new { }, "rx-submit-1");
        Assert.Equal(HttpStatusCode.Created, submit.StatusCode);
        var submission = await submit.Content.ReadFromJsonAsync<JsonElement>();
        var submissionId = submission.GetProperty("submissionId").GetGuid();
        var caseId = submission.GetProperty("caseId").GetGuid();
        Assert.True(submission.GetProperty("caseNumber").GetString()!.StartsWith("C-"));
        Assert.Equal("Submitted", submission.GetProperty("caseStatus").GetString());
        Assert.Equal(1, submission.GetProperty("revisionNumber").GetInt32());
        Assert.Equal(1, submission.GetProperty("templateVersionNumber").GetInt32());
        Assert.Equal("Published", submission.GetProperty("templateVersionStatus").GetString());
        Assert.Equal("PAT-RX-001", submission.GetProperty("patientRef").GetString());
        Assert.True(submission.GetProperty("isCurrent").GetBoolean());
        Assert.Equal("VITA_CLASSICAL:A2", submission.GetProperty("values").GetProperty("shade").GetString());
        Assert.Equal("16", submission.GetProperty("values").GetProperty("teeth").EnumerateArray().First().GetString());
        Assert.Contains(submission.GetProperty("fields").EnumerateArray(),
            f => f.GetProperty("fieldKey").GetString() == "teeth" && f.GetProperty("label").GetString() == "Teeth");
        var att = Assert.Single(submission.GetProperty("attachments").EnumerateArray());
        Assert.Equal(assetId, att.GetProperty("assetId").GetGuid());
        Assert.Equal("scan16.png", att.GetProperty("fileName").GetString());

        // Real case lines/header are produced through CaseService.
        var caseDetail = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{caseId}");
        Assert.Equal("Submitted", caseDetail.GetProperty("status").GetString());
        Assert.Equal("PAT-RX-001", caseDetail.GetProperty("patientRef").GetString());
        var lines = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{caseId}/lines");
        var lineItems = lines.ValueKind == JsonValueKind.Array ? lines.EnumerateArray().ToList()
            : lines.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, lineItems.Count);
        Assert.Equal(new[] { "16", "21" }, lineItems.Select(l => l.GetProperty("tooth").GetString()).OrderBy(x => x).ToArray());
        Assert.All(lineItems, l =>
        {
            Assert.Equal(s.ProductId, l.GetProperty("catalogItemId").GetGuid());
            Assert.Equal("VITA_CLASSICAL:A2", l.GetProperty("shade").GetString());
            Assert.Equal("VITA_CLASSICAL", l.GetProperty("shadeSystem").GetString());
            Assert.Equal("Zirconia Block", l.GetProperty("material").GetString());
            Assert.Equal(1, l.GetProperty("quantity").GetInt32());
        });

        // Attachment is linked to the case and downloadable via the existing safe portal file route.
        var caseFile = await s.ClinicA.GetAsync($"/api/v1/portal/cases/{caseId}/files/{assetId}/content");
        Assert.Equal(HttpStatusCode.OK, caseFile.StatusCode);
        Assert.Equal(PngBytes, await caseFile.Content.ReadAsByteArrayAsync());

        // Replay submit returns the same persisted submission without creating another case.
        var submitAgain = await PostWithKeyAsync(s.ClinicA, $"/api/v1/portal/prescriptions/drafts/{draftId}/submit",
            new { }, "rx-submit-1");
        Assert.Equal(HttpStatusCode.Created, submitAgain.StatusCode);
        Assert.Equal(submissionId, (await submitAgain.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("submissionId").GetGuid());

        // Portal submissions list/detail and history remain readable.
        var submissions = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/prescriptions/submissions?lang=en");
        Assert.Contains(submissions.GetProperty("items").EnumerateArray(), x => x.GetProperty("submissionId").GetGuid() == submissionId);
        var detail = await s.ClinicA.GetFromJsonAsync<JsonElement>($"/api/v1/portal/prescriptions/submissions/{submissionId}?lang=fa");
        Assert.Equal("روکش زیرکونیا", detail.GetProperty("templateName").GetString());
        Assert.Contains(detail.GetProperty("fields").EnumerateArray(),
            f => f.GetProperty("label").GetString() == "دندان‌ها");

        // Lab staff submission view + permissioned lab notification.
        var staffView = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/cases/{caseId}/prescriptions?lang=en");
        Assert.Single(staffView.GetProperty("submissions").EnumerateArray());
        var labNotifs = await s.Owner.GetFromJsonAsync<JsonElement>("/api/v1/notifications/?pageSize=50");
        Assert.Contains(labNotifs.GetProperty("items").EnumerateArray(), n =>
            n.GetProperty("eventType").GetString() == "prescription-submitted"
            && n.GetProperty("caseId").GetGuid() == caseId);
    }

    [Fact]
    public async Task Validation_Rejects_Invalid_Data_Attachments_And_Stale_Template()
    {
        var s = await SetupAsync("val");
        var caseCountBefore = (await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{s.OrgId}/cases?pageSize=1")).GetProperty("total").GetInt32();

        // Upload validation reuses hardened file pipeline: spoofed bytes and disallowed types rejected.
        using (var form = new MultipartFormDataContent())
        {
            var fake = new ByteArrayContent(Encoding.UTF8.GetBytes("not a png"));
            fake.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(fake, "file", "fake.png");
            var bad = await s.ClinicA.PostAsync("/api/v1/portal/prescriptions/uploads", form);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
        }
        var textUpload = await UploadAsync(s.ClinicA, Encoding.UTF8.GetBytes("hello text"), "notes.txt", "text/plain");
        var textAsset = textUpload.GetProperty("assetId").GetGuid();
        var pngAsset = (await UploadAsync(s.ClinicA, PngBytes, "valid.png", "image/png")).GetProperty("assetId").GetGuid();

        // Draft creation against published template; validate incomplete/invalid payloads.
        var create = await s.ClinicA.PostAsJsonAsync("/api/v1/portal/prescriptions/drafts",
            new { templateId = s.TemplateId, values = new Dictionary<string, object?>() });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var draft = await create.Content.ReadFromJsonAsync<JsonElement>();
        var draftId = draft.GetProperty("draftId").GetGuid();

        var emptyValidate = await s.ClinicA.PostAsJsonAsync(
            $"/api/v1/portal/prescriptions/drafts/{draftId}/validate", new { values = new Dictionary<string, object?>() });
        Assert.Equal(HttpStatusCode.OK, emptyValidate.StatusCode);
        var emptyBody = await emptyValidate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(emptyBody.GetProperty("valid").GetBoolean());
        Assert.Contains(emptyBody.GetProperty("errors").EnumerateArray(), e => e.GetProperty("code").GetString() == "field_required");

        // Invalid types / options / catalog / tooth / shade-system mismatch / wrong attachment format / rule.
        var shadeValues = await s.ClinicA.GetFromJsonAsync<JsonElement>($"/api/v1/portal/prescriptions/lookups");
        var otherSystemShade = shadeValues.GetProperty("shadeValues").EnumerateArray()
            .First(x => x.GetProperty("systemCode").GetString() != "VITA_CLASSICAL").GetProperty("code").GetString()!;
        var invalidValues = new Dictionary<string, object?>
        {
            ["patient_ref"] = "PAT-BAD",
            ["product"] = Guid.NewGuid().ToString(),
            ["teeth"] = new[] { "99" },
            ["shade_system"] = "VITA_CLASSICAL",
            ["shade"] = otherSystemShade,
            ["quantity"] = "abc",
            ["priority"] = "VIP",
            ["notes"] = "",
            ["scan"] = new[] { textAsset.ToString() }
        };
        var invalid = await s.ClinicA.PostAsJsonAsync(
            $"/api/v1/portal/prescriptions/drafts/{draftId}/validate", new { values = invalidValues });
        var invalidBody = await invalid.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(invalidBody.GetProperty("valid").GetBoolean());
        var errorCodes = invalidBody.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("code").GetString()).ToHashSet();
        Assert.Contains("option_invalid", errorCodes);
        Assert.Contains("tooth_invalid", errorCodes);
        Assert.Contains("field_type", errorCodes);
        Assert.Contains("attachment_format", errorCodes);

        // Conditional rule and hidden field semantics: Rush requires notes; hidden implant is dropped.
        var conditionalValues = new Dictionary<string, object?>
        {
            ["patient_ref"] = "PAT-COND",
            ["product"] = s.ProductId.ToString(),
            ["teeth"] = new[] { "16" },
            ["shade_system"] = "VITA_CLASSICAL",
            ["shade"] = "VITA_CLASSICAL:A2",
            ["priority"] = "Rush",
            ["notes"] = "",
            ["implant"] = "STALE-HIDDEN",
            ["scan"] = new[] { pngAsset.ToString() }
        };
        var conditional = await s.ClinicA.PostAsJsonAsync(
            $"/api/v1/portal/prescriptions/drafts/{draftId}/validate", new { values = conditionalValues });
        var conditionalBody = await conditional.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(conditionalBody.GetProperty("valid").GetBoolean());
        Assert.Contains(conditionalBody.GetProperty("errors").EnumerateArray(),
            e => e.GetProperty("code").GetString() == "rule_required" && e.GetProperty("fieldKey").GetString() == "notes");
        Assert.DoesNotContain(conditionalBody.GetProperty("errors").EnumerateArray(),
            e => e.GetProperty("fieldKey").GetString() == "implant");
        // Save conditional values (missing notes allowed in draft), submit must fail 422 and create no case.
        Assert.Equal(HttpStatusCode.OK, (await s.ClinicA.PutAsJsonAsync(
            $"/api/v1/portal/prescriptions/drafts/{draftId}", new { values = conditionalValues })).StatusCode);
        var badSubmit = await PostWithKeyAsync(s.ClinicA,
            $"/api/v1/portal/prescriptions/drafts/{draftId}/submit", new { }, "bad-submit");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badSubmit.StatusCode);
        var caseCountAfter = (await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{s.OrgId}/cases?pageSize=1")).GetProperty("total").GetInt32();
        Assert.Equal(caseCountBefore, caseCountAfter);

        // Stale template: draft bound to v1 cannot update/submit after v2 is published.
        var createStale = await s.ClinicA.PostAsJsonAsync("/api/v1/portal/prescriptions/drafts",
            new { templateId = s.TemplateId, values = ValidValues(s.ProductId, s.MaterialId, pngAsset) });
        Assert.Equal(HttpStatusCode.Created, createStale.StatusCode);
        var staleDraftId = (await createStale.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("draftId").GetGuid();
        var newDraftSchema = SchemaPayload(maxTeeth: 5);
        var saveV2 = await s.Owner.PutAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/templates/{s.TemplateId}/draft", new { schema = newDraftSchema });
        Assert.Equal(HttpStatusCode.OK, saveV2.StatusCode);
        await PublishTemplateAsync(s.Owner, s.OrgId, s.TemplateId, "v2");
        var staleUpdate = await s.ClinicA.PutAsJsonAsync($"/api/v1/portal/prescriptions/drafts/{staleDraftId}",
            new { values = ValidValues(s.ProductId, s.MaterialId, pngAsset) });
        Assert.Equal(HttpStatusCode.Conflict, staleUpdate.StatusCode);
        var staleSubmit = await PostWithKeyAsync(s.ClinicA,
            $"/api/v1/portal/prescriptions/drafts/{staleDraftId}/submit", new { }, "stale-submit");
        Assert.Equal(HttpStatusCode.Conflict, staleSubmit.StatusCode);
    }

    [Fact]
    public async Task Template_Update_History_Revision_Request_And_Amendment_Rework()
    {
        var s = await SetupAsync("amd");
        var png1 = (await UploadAsync(s.ClinicA, PngBytes, "scan-v1.png", "image/png")).GetProperty("assetId").GetGuid();
        var create = await s.ClinicA.PostAsJsonAsync("/api/v1/portal/prescriptions/drafts",
            new { templateId = s.TemplateId, values = ValidValues(s.ProductId, s.MaterialId, png1, "16") });
        var draftId = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("draftId").GetGuid();
        var submit = await PostWithKeyAsync(s.ClinicA, $"/api/v1/portal/prescriptions/drafts/{draftId}/submit",
            new { }, "amd-sub-1");
        Assert.Equal(HttpStatusCode.Created, submit.StatusCode);
        var sub1 = await submit.Content.ReadFromJsonAsync<JsonElement>();
        var submission1Id = sub1.GetProperty("submissionId").GetGuid();
        var caseId = sub1.GetProperty("caseId").GetGuid();
        var originalValuesJson = sub1.GetProperty("values").GetRawText();

        // Lab accepts the case, then template v2 changes schema/labels.
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        var v2Schema = SchemaPayload(name: "Zirconia Crown v2", faName: "روکش زیرکونیا نسخه ۲", maxTeeth: 6, includeMaterial: false, includeOptionalConditional: false);
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.PutAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/templates/{s.TemplateId}/draft", new { schema = v2Schema })).StatusCode);
        var v2Id = await PublishTemplateAsync(s.Owner, s.OrgId, s.TemplateId, "v2 removes material");

        // Historical submission still renders with v1 schema and values.
        var historical = await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/prescriptions/submissions/{submission1Id}?lang=en");
        Assert.Equal(1, historical.GetProperty("templateVersionNumber").GetInt32());
        Assert.Equal("Archived", historical.GetProperty("templateVersionStatus").GetString());
        Assert.Equal(originalValuesJson, historical.GetProperty("values").GetRawText());
        Assert.Contains(historical.GetProperty("fields").EnumerateArray(), f => f.GetProperty("fieldKey").GetString() == "material");
        var portalTemplates = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/prescriptions/templates?lang=en");
        Assert.Equal(2, portalTemplates.EnumerateArray().Single().GetProperty("versionNumber").GetInt32());

        // Unauthorized amendment request (portal user / read-only lab) rejected.
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ClinicA.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/submissions/{submission1Id}/amendment-requests",
            new { reason = "Clinic cannot request" })).StatusCode);

        // Lab staff with cases.update requests a revision.
        var labUser = $"rxlab{s.OrgId:N}"[..18];
        var (labStaff, _) = await InviteLabAsync(s.Owner, s.OrgId, $"{labUser}@lab.test", labUser,
            ["cases.read", "cases.update", "notifications.read"]);
        var req = await labStaff.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/submissions/{submission1Id}/amendment-requests",
            new { reason = "Please correct shade and include tooth 21." });
        Assert.Equal(HttpStatusCode.Created, req.StatusCode);
        var amendment = await req.Content.ReadFromJsonAsync<JsonElement>();
        var amendmentId = amendment.GetProperty("amendmentRequestId").GetGuid();
        Assert.Equal("Open", amendment.GetProperty("status").GetString());
        // Only one open request per submission.
        Assert.Equal(HttpStatusCode.Conflict, (await labStaff.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/submissions/{submission1Id}/amendment-requests",
            new { reason = "Duplicate open request" })).StatusCode);

        // Portal sees the open request (and update notice) with reason, without leaking lab actor membership.
        var openView = await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/prescriptions/submissions/{submission1Id}?lang=en");
        var open = openView.GetProperty("openAmendment");
        Assert.Equal(amendmentId, open.GetProperty("amendmentRequestId").GetGuid());
        Assert.Equal("Please correct shade and include tooth 21.", open.GetProperty("reason").GetString());
        Assert.Equal(JsonValueKind.Null, open.GetProperty("requestedByMembershipId").ValueKind);
        var updates = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/updates?take=20");
        Assert.Contains(updates.GetProperty("items").EnumerateArray(), u =>
            u.GetProperty("eventType").GetString() == "prescription-amendment-requested"
            && u.GetProperty("caseId").GetGuid() == caseId);

        // Clinic uploads a new attachment and submits amendment against original v1 schema.
        var png2 = (await UploadAsync(s.ClinicA, PngBytes, "scan-amended.png", "image/png")).GetProperty("assetId").GetGuid();
        var amendedValues = ValidValues(s.ProductId, s.MaterialId, png2, "16", "21");
        amendedValues["shade"] = "VITA_CLASSICAL:A3";
        amendedValues["notes"] = "Amended shade and added tooth 21.";
        amendedValues["scan"] = new[] { png1.ToString(), png2.ToString() };
        var amendSubmit = await PostWithKeyAsync(s.ClinicA,
            $"/api/v1/portal/prescriptions/amendments/{amendmentId}/submit", new { values = amendedValues }, "amd-submit-1");
        Assert.Equal(HttpStatusCode.Created, amendSubmit.StatusCode);
        var sub2 = await amendSubmit.Content.ReadFromJsonAsync<JsonElement>();
        var submission2Id = sub2.GetProperty("submissionId").GetGuid();
        Assert.NotEqual(submission1Id, submission2Id);
        Assert.Equal(2, sub2.GetProperty("revisionNumber").GetInt32());
        Assert.Equal(submission1Id, sub2.GetProperty("parentSubmissionId").GetGuid());
        Assert.Equal(caseId, sub2.GetProperty("caseId").GetGuid());
        Assert.Equal("Submitted", sub2.GetProperty("caseStatus").GetString()); // accepted case returned to Submitted
        var amendedOriginal = await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/prescriptions/submissions/{submission1Id}?lang=en");
        var resolvedAmendment = amendedOriginal.GetProperty("amendments").EnumerateArray()
            .Single(a => a.GetProperty("amendmentRequestId").GetGuid() == amendmentId);
        Assert.Equal("Submitted", resolvedAmendment.GetProperty("status").GetString());
        Assert.Equal(submission2Id, resolvedAmendment.GetProperty("amendmentSubmissionId").GetGuid());
        Assert.Equal(2, sub2.GetProperty("attachments").GetArrayLength());

        // Original snapshot untouched; case lines amended; revision history recorded.
        var oldAgain = await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/prescriptions/submissions/{submission1Id}?lang=en");
        Assert.Equal(originalValuesJson, oldAgain.GetProperty("values").GetRawText());
        Assert.False(oldAgain.GetProperty("isCurrent").GetBoolean());
        var lines = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{caseId}/lines");
        var lineItems = lines.ValueKind == JsonValueKind.Array ? lines.EnumerateArray().ToList()
            : lines.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, lineItems.Count);
        Assert.All(lineItems, l => Assert.Equal("VITA_CLASSICAL:A3", l.GetProperty("shade").GetString()));
        var revisions = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{caseId}/revisions");
        Assert.True(revisions.GetArrayLength() >= 1);

        // Replay amendment submit returns same submission; stale submission cannot be amended again.
        var amendReplay = await s.ClinicA.PostAsJsonAsync(
            $"/api/v1/portal/prescriptions/amendments/{amendmentId}/submit", new { values = amendedValues });
        Assert.Equal(HttpStatusCode.Created, amendReplay.StatusCode);
        Assert.Equal(submission2Id, (await amendReplay.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("submissionId").GetGuid());
        var oldRequest = await labStaff.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/submissions/{submission1Id}/amendment-requests",
            new { reason = "Should target latest revision" });
        Assert.Equal(HttpStatusCode.Conflict, oldRequest.StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await s.Owner.GetAsync($"/api/v1/orgs/{s.OrgId}/prescriptions/templates/{s.TemplateId}/versions/{v2Id}")).StatusCode);
    }

    [Fact]
    public async Task Security_CrossTenant_Authorization_Attachment_And_Snapshot_Isolation()
    {
        var s = await SetupAsync("sec");
        var assetId = (await UploadAsync(s.ClinicA, PngBytes, "private-scan.png", "image/png")).GetProperty("assetId").GetGuid();
        var create = await s.ClinicA.PostAsJsonAsync("/api/v1/portal/prescriptions/drafts",
            new { templateId = s.TemplateId, values = ValidValues(s.ProductId, s.MaterialId, assetId) });
        var draft = await create.Content.ReadFromJsonAsync<JsonElement>();
        var draftId = draft.GetProperty("draftId").GetGuid();

        // Cross-clinic draft/asset isolation (same org, other clinic).
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicB.GetAsync($"/api/v1/portal/prescriptions/drafts/{draftId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicB.GetAsync($"/api/v1/portal/prescriptions/uploads/{assetId}/content")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicB.PutAsJsonAsync($"/api/v1/portal/prescriptions/drafts/{draftId}",
            new { values = ValidValues(s.ProductId, s.MaterialId, assetId) })).StatusCode);

        // Same clinic, different member cannot read another creator's private draft.
        var userA2 = $"rxca2{s.OrgId:N}"[..18];
        var (coordA, _) = await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicAId, $"{userA2}@clinic.test", userA2, "Clinic Coordinator");
        Assert.Equal(HttpStatusCode.NotFound, (await coordA.GetAsync($"/api/v1/portal/prescriptions/drafts/{draftId}")).StatusCode);

        // Read-only clinic role cannot upload/create/submit drafts.
        var ro = $"rxro{s.OrgId:N}"[..18];
        var (roClient, _) = await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicAId, $"{ro}@clinic.test", ro, "Clinic Read-only");
        Assert.Equal(HttpStatusCode.OK, (await roClient.GetAsync("/api/v1/portal/prescriptions/templates")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await roClient.PostAsJsonAsync("/api/v1/portal/prescriptions/drafts",
            new { templateId = s.TemplateId })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await roClient.PostAsJsonAsync(
            $"/api/v1/portal/prescriptions/drafts/{draftId}/submit", new { })).StatusCode);
        using (var form = new MultipartFormDataContent())
        {
            var content = new ByteArrayContent(PngBytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(content, "file", "x.png");
            Assert.Equal(HttpStatusCode.Forbidden, (await roClient.PostAsync("/api/v1/portal/prescriptions/uploads", form)).StatusCode);
        }

        // Portal user / non-template lab role cannot edit templates or call staff admin routes.
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ClinicA.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/templates", new { code = "HACK", schema = SchemaPayload() })).StatusCode);
        var readOnlyLab = $"rxlabro{s.OrgId:N}"[..18];
        var (labRo, _) = await InviteLabAsync(s.Owner, s.OrgId, $"{readOnlyLab}@lab.test", readOnlyLab, ["cases.read"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await labRo.PutAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/templates/{s.TemplateId}/draft", new { schema = SchemaPayload() })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ClinicA.GetAsync(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/templates")).StatusCode);

        // Unsafe/forged schema definitions are rejected (no code evaluation).
        var unsafeSchema = SchemaPayload();
        var unsafeField = Field("evil", "text", "Evil", "شر", 99,
            extra: new() { ["visibility"] = new Dictionary<string, object?> { ["field"] = "patient_ref", ["operator"] = "eval", ["value"] = "1" } });
        unsafeSchema["sections"] = new object[]
        {
            new Dictionary<string, object?>
            {
                ["key"] = "x", ["labels"] = Labels("X", "ایکس"), ["order"] = 1,
                ["fields"] = new object[] { unsafeField }
            }
        };
        var unsafeResp = await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/prescriptions/templates",
            new { code = "UNSAFE", schema = unsafeSchema });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unsafeResp.StatusCode);

        // Cross-tenant isolation: another org cannot read or mutate org A templates/submissions.
        var otherUser = $"rxother{s.OrgId:N}"[..18];
        await RegisterConfirmAsync(Anonymous, otherUser, $"{otherUser}@lab.test");
        var otherMemberless = await LoginAsync(otherUser);
        var otherOrg = await CreateOrgAsync(otherMemberless, $"Other Rx Lab {s.OrgId:N}"[..40]);
        var otherOwner = await LoginAsync(otherUser, otherOrg);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherOwner.GetAsync(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/templates/{s.TemplateId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherOwner.GetAsync(
            $"/api/v1/orgs/{otherOrg}/prescriptions/templates/{s.TemplateId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherOwner.GetAsync(
            $"/api/v1/orgs/{otherOrg}/prescriptions/submissions/{Guid.NewGuid()}")).StatusCode);

        // Submit then verify submission/file IDOR across clinics.
        var submit = await PostWithKeyAsync(s.ClinicA, $"/api/v1/portal/prescriptions/drafts/{draftId}/submit",
            new { }, "sec-submit");
        Assert.Equal(HttpStatusCode.Created, submit.StatusCode);
        var sub = await submit.Content.ReadFromJsonAsync<JsonElement>();
        var subId = sub.GetProperty("submissionId").GetGuid();
        var caseId = sub.GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicB.GetAsync($"/api/v1/portal/prescriptions/submissions/{subId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicB.GetAsync($"/api/v1/portal/cases/{caseId}/files/{assetId}/content")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicB.GetAsync($"/api/v1/portal/prescriptions/uploads/{assetId}/content")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicB.PostAsJsonAsync(
            $"/api/v1/portal/prescriptions/amendments/{Guid.NewGuid()}/submit", new { values = new Dictionary<string, object?>() })).StatusCode);

        // Submitted asset cannot be reused in a new draft (consumed by case link).
        var reuseDraft = await s.ClinicA.PostAsJsonAsync("/api/v1/portal/prescriptions/drafts",
            new { templateId = s.TemplateId, values = ValidValues(s.ProductId, s.MaterialId, assetId) });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, reuseDraft.StatusCode);

        // Audit outbox records lifecycle without patient reference or values.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var payloads = await db.OutboxMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.TenantId == s.OrgId && m.EventName == "audit.recorded")
            .Select(m => m.PayloadJson).ToListAsync();
        Assert.Contains(payloads, p => p.Contains("prescription.template-created", StringComparison.Ordinal));
        Assert.Contains(payloads, p => p.Contains("prescription.template-published", StringComparison.Ordinal));
        Assert.Contains(payloads, p => p.Contains("prescription.draft-created", StringComparison.Ordinal));
        Assert.Contains(payloads, p => p.Contains("prescription.submitted", StringComparison.Ordinal));
        Assert.DoesNotContain(payloads, p => p.Contains("PAT-RX-001", StringComparison.Ordinal));
    }
}

