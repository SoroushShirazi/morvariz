// Module 04: Case 360 workspace integration tests. Real API host + SQL Server
// test DB. Covers composition over existing modules, role/permission and
// clinic isolation, partial section availability, exact-version grounding,
// server-side timeline visibility/pagination and real prescription amendments.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Tenancy;
using DentalLab.Domain.Dispatch;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CaseWorkspaceTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private static readonly byte[] PngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/p9sAAAAASUVORK5CYII=");
    private static readonly byte[] PngBytes2 = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
    private readonly ApiFactory _factory;

    public CaseWorkspaceTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();

    // ------------------------------------------------------------------
    // Account / organization helpers
    // ------------------------------------------------------------------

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

    private async Task<Guid> RegisterConfirmAsync(HttpClient client, string user, string email)
    {
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        return userId;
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

    private async Task<Guid> CreateRoleAsync(HttpClient owner, Guid orgId, string name, string[] permissions)
    {
        var roleName = $"{name} {Guid.NewGuid():N}"[..Math.Min(30, name.Length + 25)];
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/roles", new { name = roleName });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var roleId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roleId").GetGuid();
        var put = await owner.PutAsJsonAsync($"/api/v1/roles/{roleId}/permissions", new { permissions });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        return roleId;
    }

    private async Task<Guid> RoleIdByNameAsync(HttpClient owner, Guid orgId, string name)
    {
        var roles = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        return roles.EnumerateArray().Single(r => r.GetProperty("name").GetString() == name)
            .GetProperty("roleId").GetGuid();
    }

    private async Task<(HttpClient Client, Guid MembershipId)> InvitePortalAsync(
        HttpClient owner, Guid orgId, Guid clinicId, string email, string user,
        string[]? permissions = null)
    {
        var dentist = await owner.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Dr Portal", email, phone = (string?)null, specialty = (string?)null });
        Assert.Equal(HttpStatusCode.Created, dentist.StatusCode);
        var roleId = permissions is null
            ? await RoleIdByNameAsync(owner, orgId, "Clinic Owner")
            : await CreateRoleAsync(owner, orgId, "Portal Custom", permissions);
        return await AcceptInviteAsync(owner, roleId, orgId, email, user, clinicId);
    }

    private async Task<(HttpClient Client, Guid MembershipId)> InviteLabAsync(
        HttpClient owner, Guid orgId, string email, string user, string[] permissions)
    {
        var roleId = await CreateRoleAsync(owner, orgId, "WS Lab", permissions);
        return await AcceptInviteAsync(owner, roleId, orgId, email, user);
    }

    private async Task<(HttpClient Client, Guid MembershipId)> AcceptInviteAsync(
        HttpClient owner, Guid roleId, Guid orgId, string email, string user, Guid? clinicId = null)
    {
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roleId }, clinicId });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var membershipId = (await accept.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("membershipId").GetGuid();
        return (await LoginAsync(user, orgId), membershipId);
    }

    private async Task<Guid> MembershipIdAsync(Guid orgId, Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        return await db.Memberships.IgnoreQueryFilters()
            .Where(m => m.OrgId == orgId && m.UserId == userId)
            .Select(m => m.MembershipId).FirstAsync();
    }

    private async Task<Guid> CreateBranchAsync(HttpClient owner, Guid orgId, string name)
    {
        var response = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/branches", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("branchId").GetGuid();
    }

    // ------------------------------------------------------------------
    // Prescription → real Case fixture helpers (same API path as Module 03)
    // ------------------------------------------------------------------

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

    private static Dictionary<string, string> Labels(string en, string fa) => new() { ["en"] = en, ["fa"] = fa };

    private static Dictionary<string, object?> Field(
        string key, string type, string en, string fa, int order,
        bool required = false, string? binding = null, string? optionsSource = null,
        Dictionary<string, object?>? extra = null)
    {
        var field = new Dictionary<string, object?>
        {
            ["key"] = key, ["type"] = type, ["labels"] = Labels(en, fa),
            ["helpTexts"] = new Dictionary<string, string>(),
            ["placeholders"] = new Dictionary<string, string>(),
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

    private static Dictionary<string, object?> SchemaPayload()
    {
        var fields = new List<Dictionary<string, object?>>
        {
            Field("patient_ref", "text", "Patient reference", "Patient reference FA", 1, required: true, binding: "patientRef"),
            Field("product", "catalogItem", "Product", "Product FA", 2, required: true, binding: "catalogItem",
                optionsSource: "catalogItems", extra: new() { ["optionsFilter"] = "Crown" }),
            Field("teeth", "toothSelector", "Teeth", "Teeth FA", 3, required: true, binding: "tooth",
                extra: new() { ["validation"] = new Dictionary<string, object?> { ["minItems"] = 1, ["maxItems"] = 4 } }),
            Field("shade_system", "select", "Shade system", "Shade system FA", 4, required: true, binding: "shadeSystem",
                optionsSource: "shadeSystems"),
            Field("shade", "shadeSelector", "Shade", "Shade FA", 5, required: true, binding: "shade",
                optionsSource: "shadeValues", extra: new() { ["shadeSystemFieldKey"] = "shade_system" }),
            Field("quantity", "integer", "Quantity", "Quantity FA", 6, binding: "quantity",
                extra: new() { ["validation"] = new Dictionary<string, object?> { ["min"] = 1, ["max"] = 5 } }),
            Field("material", "materialSelector", "Material", "Material FA", 7, binding: "material",
                optionsSource: "materials"),
            Field("priority", "select", "Priority", "Priority FA", 8, required: true, binding: "priority",
                optionsSource: "static", extra: new()
                {
                    ["options"] = new object[]
                    {
                        new Dictionary<string, object?> { ["value"] = "Normal", ["labels"] = Labels("Normal", "Normal FA"), ["isActive"] = true },
                        new Dictionary<string, object?> { ["value"] = "Rush", ["labels"] = Labels("Rush", "Rush FA"), ["isActive"] = true }
                    }
                }),
            Field("due_date", "date", "Due date", "Due date FA", 9, binding: "dueDate"),
            Field("notes", "textarea", "Notes", "Notes FA", 10, binding: "notes"),
            Field("scan", "attachment", "Scan file", "Scan file FA", 11, required: true, extra: new()
            {
                ["attachment"] = new Dictionary<string, object?>
                {
                    ["category"] = "Scan",
                    ["allowedContentTypes"] = new[] { "image/png", "application/pdf", "model/stl" },
                    ["maxFiles"] = 2,
                    ["maxFileSizeBytes"] = 5_000_000
                }
            })
        };
        return new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["name"] = "Zirconia Crown",
            ["description"] = "Configurable dental prescription",
            ["nameTranslations"] = Labels("Zirconia Crown", "Zirconia Crown FA"),
            ["descriptionTranslations"] = Labels("Configurable dental prescription", "Configurable dental prescription FA"),
            ["defaultLanguage"] = "en",
            ["supportedLanguages"] = new[] { "en", "fa" },
            ["productCategory"] = "Crown",
            ["sections"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["key"] = "order",
                    ["labels"] = Labels("Order information", "Order information FA"),
                    ["helpTexts"] = new Dictionary<string, string>(),
                    ["order"] = 1,
                    ["fields"] = fields
                }
            },
            ["rules"] = Array.Empty<object>()
        };
    }

    private async Task<Guid> CreatePublishedTemplateAsync(HttpClient owner, Guid orgId, string code)
    {
        var create = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/prescriptions/templates",
            new { code, schema = SchemaPayload() });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var templateId = (await create.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("template").GetProperty("templateId").GetGuid();
        var publish = await owner.PostAsJsonAsync(
            $"/api/v1/orgs/{orgId}/prescriptions/templates/{templateId}/publish",
            new { versionNotes = "Published in workspace tests" });
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
        return templateId;
    }

    private static Dictionary<string, object?> ValidValues(
        Guid productId, Guid materialId, Guid assetId, params string[] teeth) => new()
    {
        ["patient_ref"] = "PAT-WS-001",
        ["product"] = productId.ToString(),
        ["teeth"] = teeth.Length == 0 ? new[] { "16", "21" } : teeth,
        ["shade_system"] = "VITA_CLASSICAL",
        ["shade"] = "VITA_CLASSICAL:A2",
        ["material"] = materialId.ToString(),
        ["quantity"] = 1,
        ["priority"] = "Normal",
        ["notes"] = "Workspace fixture prescription.",
        ["scan"] = new[] { assetId.ToString() }
    };

    private async Task<JsonElement> UploadPortalPrescriptionAsync(HttpClient client, byte[] bytes, string fileName)
    {
        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(content, "file", fileName);
        var response = await client.PostAsync("/api/v1/portal/prescriptions/uploads", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<HttpResponseMessage> PostWithKeyAsync(HttpClient client, string path, object body, string key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    private sealed record Setup(
        HttpClient Owner, HttpClient ClinicA, HttpClient ClinicB,
        Guid OrgId, Guid OwnerUserId, Guid OwnerMembershipId,
        Guid ClinicAId, Guid ClinicBId, Guid PortalAMembershipId, Guid PortalBMembershipId,
        Guid ProductId, Guid MaterialId, Guid TemplateId,
        Guid CaseId, Guid SubmissionId, Guid ScanAssetId, string CaseNumber,
        string OwnerUser, DateTimeOffset Now);

    private async Task<Setup> SetupAsync(string tag, bool accept = true)
    {
        await TestDatabaseSetup.ResetAsync();
        var ownerUser = $"wsowner{tag}";
        var ownerUserId = await RegisterConfirmAsync(Anonymous, ownerUser, $"{ownerUser}@lab.test");
        var memberless = await LoginAsync(ownerUser);
        var orgId = await CreateOrgAsync(memberless, $"WS Lab {tag}");
        var owner = await LoginAsync(ownerUser, orgId);
        var ownerMembershipId = await MembershipIdAsync(orgId, ownerUserId);
        var clinicA = await CreateClinicAsync(owner, orgId, $"WS Clinic A {tag}");
        var clinicB = await CreateClinicAsync(owner, orgId, $"WS Clinic B {tag}");
        var userA = $"wsca{tag}";
        var (clinicAClient, portalAMembership) = await InvitePortalAsync(owner, orgId, clinicA, $"{userA}@clinic.test", userA);
        var userB = $"wscb{tag}";
        var (clinicBClient, portalBMembership) = await InvitePortalAsync(owner, orgId, clinicB, $"{userB}@clinic.test", userB);
        var productId = await CreateCatalogItemAsync(owner, orgId, $"ZIR-{tag}", "Zirconia Crown", "Crown");
        var materialId = await CreateMaterialAsync(owner, orgId, $"ZR-{tag}", "Zirconia Block");
        var templateId = await CreatePublishedTemplateAsync(owner, orgId, $"ZIRCR-{tag}"[..Math.Min(40, $"ZIRCR-{tag}".Length)]);

        var upload = await UploadPortalPrescriptionAsync(clinicAClient, PngBytes, "scan16.png");
        var scanAssetId = upload.GetProperty("assetId").GetGuid();
        var values = ValidValues(productId, materialId, scanAssetId);
        var createDraft = await clinicAClient.PostAsJsonAsync("/api/v1/portal/prescriptions/drafts",
            new { templateId, values });
        Assert.Equal(HttpStatusCode.Created, createDraft.StatusCode);
        var draftId = (await createDraft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("draftId").GetGuid();
        var submit = await PostWithKeyAsync(clinicAClient,
            $"/api/v1/portal/prescriptions/drafts/{draftId}/submit", new { }, $"ws-submit-{tag}");
        Assert.Equal(HttpStatusCode.Created, submit.StatusCode);
        var submission = await submit.Content.ReadFromJsonAsync<JsonElement>();
        var submissionId = submission.GetProperty("submissionId").GetGuid();
        var caseId = submission.GetProperty("caseId").GetGuid();
        var caseNumber = submission.GetProperty("caseNumber").GetString()!;
        if (accept)
        {
            var acceptResp = await owner.PostAsync($"/api/v1/cases/{caseId}/accept", null);
            Assert.Equal(HttpStatusCode.OK, acceptResp.StatusCode);
            var assign = await owner.PostAsJsonAsync($"/api/v1/cases/{caseId}/assign",
                new { membershipId = ownerMembershipId });
            Assert.Equal(HttpStatusCode.OK, assign.StatusCode);
        }
        return new Setup(owner, clinicAClient, clinicBClient, orgId, ownerUserId, ownerMembershipId,
            clinicA, clinicB, portalAMembership, portalBMembership, productId, materialId, templateId,
            caseId, submissionId, scanAssetId, caseNumber, ownerUser, DateTimeOffset.UtcNow);
    }

    // ------------------------------------------------------------------
    // Rich cross-module fixture data
    // ------------------------------------------------------------------

    private sealed record RichData(
        Guid DesignV1, Guid DesignV2, Guid InternalAsset,
        Guid ApprovalId, Guid RevisionRequestId,
        Guid InternalConversationId, Guid ClinicConversationId,
        Guid BlockedTaskId, Guid ReworkTaskId,
        Guid InspectionId, Guid NcrId, Guid HoldId,
        Guid ShipmentId, Guid ReleaseId, Guid InvoiceId,
        string InvoiceNumber, string InternalTaskTitle);

    private async Task<JsonElement> UploadStaffFileAsync(
        HttpClient client, Guid orgId, byte[] bytes, string fileName, Guid caseId, Guid? supersedesAssetId = null)
    {
        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(content, "file", fileName);
        var url = $"/api/v1/orgs/{orgId}/files?caseId={caseId}"
            + (supersedesAssetId.HasValue ? $"&supersedesAssetId={supersedesAssetId}" : "");
        var response = await client.PostAsync(url, form);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created,
            $"staff upload {fileName} failed: {(int)response.StatusCode} {body}");
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    private async Task SharePortalAsync(HttpClient owner, Guid orgId, Guid caseId, Guid assetId)
    {
        var response = await owner.PutAsJsonAsync(
            $"/api/v1/orgs/{orgId}/cases/{caseId}/assets/{assetId}/portal-visibility",
            new { visible = true });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<Guid> CreateInvoiceAsync(HttpClient owner, Guid orgId, Guid caseId, DateOnly dueDate)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/orgs/{orgId}/invoices")
        {
            Content = JsonContent.Create(new { caseId, dueDate, discountAmount = 0m })
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", $"inv-{Guid.NewGuid():N}");
        var response = await owner.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("invoiceId").GetGuid();
    }

    private async Task SetCaseDueDateAsync(Guid caseId, DateOnly dueDate)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var entity = await db.Cases.IgnoreQueryFilters().FirstAsync(c => c.CaseId == caseId);
        entity.DueDate = dueDate;
        await db.SaveChangesAsync();
    }

    private async Task<RichData> SeedRichDataAsync(Setup s, bool issueInvoice)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        // Case due date in the past -> explainable overdue attention for both sides.
        await SetCaseDueDateAsync(s.CaseId, today.AddDays(-1));

        // Files + version chain + explicit portal visibility.
        var v1 = await UploadStaffFileAsync(s.Owner, s.OrgId, PngBytes, "design-v1.png", s.CaseId);
        var designV1 = v1.GetProperty("assetId").GetGuid();
        Assert.Equal(1, v1.GetProperty("version").GetInt32());
        var v2 = await UploadStaffFileAsync(s.Owner, s.OrgId, PngBytes2, "design-v2.png", s.CaseId, designV1);
        var designV2 = v2.GetProperty("assetId").GetGuid();
        Assert.Equal(2, v2.GetProperty("version").GetInt32());
        var internalUpload = await UploadStaffFileAsync(s.Owner, s.OrgId, PngBytes, "internal-lab-plan.png", s.CaseId);
        var internalAsset = internalUpload.GetProperty("assetId").GetGuid();
        await SharePortalAsync(s.Owner, s.OrgId, s.CaseId, designV1);
        await SharePortalAsync(s.Owner, s.OrgId, s.CaseId, designV2);

        // Approvals tied to exact asset version + pinned approval + open revision request.
        var approveResp = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseId}/approvals",
            new { assetId = designV1, decision = "Approved", reason = "Margins and contacts verified" });
        Assert.Equal(HttpStatusCode.Created, approveResp.StatusCode);
        var approval = await approveResp.Content.ReadFromJsonAsync<JsonElement>();
        var approvalId = approval.GetProperty("approvalId").GetGuid();
        Assert.Equal(1, approval.GetProperty("assetVersion").GetInt32());
        var pinResp = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseId}/approvals/pin",
            new { approvalId });
        Assert.Equal(HttpStatusCode.OK, pinResp.StatusCode);
        var revResp = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseId}/revision-requests",
            new { assetId = designV2, body = "INTERNAL-REVISION-SECRET adjust contact tooth 16", tooth = "16" });
        Assert.Equal(HttpStatusCode.Created, revResp.StatusCode);
        var revisionRequestId = (await revResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("requestId").GetGuid();

        // Notes: portal-visible Message kind vs internal Decision kind.
        var noteMsg = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseId}/notes",
            new { body = "Clinic update: design ready for review", kind = "Message" });
        Assert.Equal(HttpStatusCode.Created, noteMsg.StatusCode);
        var noteInternal = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseId}/notes",
            new { body = "INTERNAL-NOTE-SECRET margin check plan", kind = "Decision" });
        Assert.Equal(HttpStatusCode.Created, noteInternal.StatusCode);

        // Collaboration: one internal thread (never clinic-visible), one clinic-visible thread.
        var internalConvResp = await s.Owner.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/cases/{s.CaseId}/collaboration/conversations",
            new { title = "INTERNAL-CONV-TITLE margin review", category = "Production", visibility = "Internal" });
        Assert.Equal(HttpStatusCode.Created, internalConvResp.StatusCode);
        var internalConvId = (await internalConvResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("conversationId").GetGuid();
        var internalMsg = await s.Owner.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/cases/{s.CaseId}/collaboration/conversations/{internalConvId}/messages",
            new { body = "INTERNAL-MSG-SECRET adjust margin on die" });
        Assert.Equal(HttpStatusCode.Created, internalMsg.StatusCode);

        var clinicConvResp = await s.Owner.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/cases/{s.CaseId}/collaboration/conversations",
            new { title = "Clinic coordination", category = "DesignFeedback", visibility = "ClinicVisible" });
        Assert.Equal(HttpStatusCode.Created, clinicConvResp.StatusCode);
        var clinicConvId = (await clinicConvResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("conversationId").GetGuid();
        var clinicMsg = await s.Owner.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/cases/{s.CaseId}/collaboration/conversations/{clinicConvId}/messages",
            new { body = "Clinic visible: design preview shared" });
        Assert.Equal(HttpStatusCode.Created, clinicMsg.StatusCode);
        var portalMsg = await s.ClinicA.PostAsJsonAsync(
            $"/api/v1/portal/cases/{s.CaseId}/collaboration/conversations/{clinicConvId}/messages",
            new { body = "Portal question: is shade A2 final?" });
        Assert.Equal(HttpStatusCode.Created, portalMsg.StatusCode);

        // Production: blocked + overdue task.
        var taskResp = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseId}/tasks", new
        {
            title = "INTERNAL-TASK-TITLE mill unit",
            notes = "INTERNAL-TASK-NOTE",
            assignedMembershipId = s.OwnerMembershipId,
            dueDate = today.AddDays(-2),
            requiredSkillId = (Guid?)null,
            priority = "High"
        });
        Assert.Equal(HttpStatusCode.Created, taskResp.StatusCode);
        var taskId = (await taskResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("taskId").GetGuid();
        var start = await s.Owner.PostAsync($"/api/v1/tasks/{taskId}/start", null);
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        var block = await s.Owner.PostAsJsonAsync($"/api/v1/tasks/{taskId}/block",
            new { reason = "Waiting for zirconia blank" });
        Assert.Equal(HttpStatusCode.OK, block.StatusCode);

        // Quality: failed inspection, open NCR, rework task, active hold; seeded pending release.
        var inspectResp = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseId}/inspections",
            new { taskId, verdict = "Fail", reason = "Margin discrepancy detected" });
        Assert.Equal(HttpStatusCode.Created, inspectResp.StatusCode);
        var inspectionId = (await inspectResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("inspectionId").GetGuid();
        var ncrResp = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseId}/ncrs", new
        {
            inspectionId, category = "Finish", title = "Open margin discrepancy",
            description = "Margin open by 0.2mm", evidenceAssetId = (Guid?)null, taskId = (Guid?)null,
            operationId = (Guid?)null, equipmentId = (Guid?)null, materialMovementId = (Guid?)null, opKey = (string?)null
        });
        Assert.Equal(HttpStatusCode.Created, ncrResp.StatusCode);
        var ncrId = (await ncrResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ncrId").GetGuid();
        var reworkResp = await s.Owner.PostAsJsonAsync(
            $"/api/v1/cases/{s.CaseId}/inspections/{inspectionId}/rework",
            new { title = "Rework margin", notes = "Internal rework note", dueDate = today.AddDays(2), priority = "High" });
        Assert.Equal(HttpStatusCode.Created, reworkResp.StatusCode);
        var reworkTaskId = (await reworkResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("taskId").GetGuid();
        var holdResp = await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/quality/holds",
            new { scopeKind = "Case", scopeId = s.CaseId, reason = "Awaiting shade confirmation" });
        Assert.Equal(HttpStatusCode.Created, holdResp.StatusCode);
        var holdId = (await holdResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("holdId").GetGuid();

        // Delivery + quality release facts (persisted directly; owning-module
        // transitions are covered by their own suites).
        var shipmentId = Guid.NewGuid();
        var releaseId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var now = DateTimeOffset.UtcNow;
            db.Shipments.Add(new Shipment
            {
                ShipmentId = shipmentId, OrgId = s.OrgId, ShipmentNumber = "SHP-2026-9001",
                CaseId = s.CaseId, ClinicId = s.ClinicAId, AddressSnapshot = "Clinic A address",
                Status = ShipmentStatus.Failed, Method = ShipmentMethod.CourierManual,
                TrackingRef = "TRK-9001", FailureReason = "Clinic closed at delivery time",
                CreatedByMembershipId = s.OwnerMembershipId, CreatedAtUtc = now.AddHours(-3),
                HandedOverAtUtc = now.AddHours(-2), UpdatedAtUtc = now.AddHours(-1)
            });
            db.QualityReleases.Add(new QualityRelease
            {
                ReleaseId = releaseId, OrgId = s.OrgId, CaseId = s.CaseId, BranchId = null,
                Status = QualityReleaseStatus.Pending, FinalInspectionId = inspectionId,
                RequestedByMembershipId = s.OwnerMembershipId, RequestedAtUtc = now.AddMinutes(-30),
                RequestNote = "Final release review"
            });
            await db.SaveChangesAsync();
        }

        // Finance: invoice issued (or draft when requested) + partial payment.
        var invoiceId = await CreateInvoiceAsync(s.Owner, s.OrgId, s.CaseId, today.AddDays(-1));
        var beforeIssue = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/invoices/{invoiceId}");
        var invoiceNumber = beforeIssue.GetProperty("invoiceNumber").GetString()!;
        if (issueInvoice)
        {
            var issue = await s.Owner.PostAsync($"/api/v1/invoices/{invoiceId}/issue", null);
            Assert.Equal(HttpStatusCode.OK, issue.StatusCode);
            var pay = await PostWithKeyAsync(s.Owner, $"/api/v1/invoices/{invoiceId}/payments",
                new { amount = 30m, method = "Cash", reference = "RCPT-WS-001" }, $"pay-{Guid.NewGuid():N}");
            Assert.Equal(HttpStatusCode.Created, pay.StatusCode);
        }

        return new RichData(designV1, designV2, internalAsset, approvalId, revisionRequestId,
            internalConvId, clinicConvId, taskId, reworkTaskId, inspectionId, ncrId, holdId,
            shipmentId, releaseId, invoiceId, invoiceNumber, "INTERNAL-TASK-TITLE mill unit");
    }

    private async Task WalkTimelineAsync(HttpClient client, string basePath, int limit, int maxPages = 40)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? cursor = null;
        var pages = 0;
        DateTimeOffset? last = null;
        while (pages < maxPages)
        {
            pages++;
            var url = $"{basePath}?limit={limit}" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
            var resp = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var page = await resp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(limit, page.GetProperty("pageSize").GetInt32());
            var items = page.GetProperty("items").EnumerateArray().ToList();
            Assert.True(items.Count <= limit);
            foreach (var item in items)
            {
                var id = item.GetProperty("id").GetString()!;
                Assert.True(seen.Add(id), $"Duplicate timeline id {id} on page {pages}");
                var occurred = item.GetProperty("occurredAtUtc").GetDateTimeOffset();
                if (last.HasValue) Assert.True(occurred <= last.Value, "Timeline is not ordered newest-first");
                last = occurred;
            }
            var hasMore = page.GetProperty("hasMore").GetBoolean();
            cursor = page.GetProperty("nextCursor").ValueKind == JsonValueKind.Null
                ? null : page.GetProperty("nextCursor").GetString();
            if (!hasMore)
            {
                Assert.Null(cursor);
                break;
            }
            Assert.False(string.IsNullOrWhiteSpace(cursor));
        }
        Assert.True(pages < maxPages, "Timeline pagination did not terminate");
        _ = seen;
    }

    // ------------------------------------------------------------------
    // Scenario A: staff composition across every owning module
    // ------------------------------------------------------------------

    [Fact]
    public async Task Staff_workspace_composes_all_modules_with_attention_actions_and_timeline()
    {
        var s = await SetupAsync("staffa", accept: true);
        var rich = await SeedRichDataAsync(s, issueInvoice: true);

        var resp = await s.Owner.GetAsync($"/api/v1/cases/{s.CaseId}/workspace?lang=en");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var ws = await resp.Content.ReadFromJsonAsync<JsonElement>();

        // Header is grounded in the real Case + assignment/branch/categories.
        var header = ws.GetProperty("header");
        Assert.Equal(s.CaseId, header.GetProperty("caseId").GetGuid());
        Assert.Equal(s.CaseNumber, header.GetProperty("caseNumber").GetString());
        Assert.Contains("Zirconia Crown", header.GetProperty("displayTitle").GetString());
        Assert.Equal("Accepted", header.GetProperty("status").GetString());
        Assert.Equal(s.OwnerMembershipId, header.GetProperty("assignedMembershipId").GetGuid());
        Assert.False(string.IsNullOrWhiteSpace(header.GetProperty("assignedName").GetString()));
        Assert.Contains("Crown", header.GetProperty("categories").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(1, header.GetProperty("currentPrescriptionVersion").GetInt32());
        Assert.Equal(1, header.GetProperty("currentPrescriptionRevision").GetInt32());
        Assert.Contains("ZIRCR-", header.GetProperty("currentPrescriptionReference").GetString());
        Assert.Equal(2, header.GetProperty("lineCount").GetInt32());

        // Overview derives stage/due state from persisted module facts (no score).
        var overview = ws.GetProperty("overview");
        Assert.Equal("Overdue", overview.GetProperty("dueState").GetString());
        Assert.Equal("ProductionBlocked", overview.GetProperty("stage").GetString());
        Assert.True(overview.GetProperty("attentionCount").GetInt32() >= 5);

        // All sections are Available with real data.
        foreach (var section in new[] { "prescription", "files", "collaboration", "production", "quality",
                     "approvals", "delivery", "financial", "timeline" })
        {
            Assert.Equal("Available", ws.GetProperty(section).GetProperty("status").GetString());
        }

        // Prescription summary carries snapshot values + revision list.
        var prescription = ws.GetProperty("prescription").GetProperty("data");
        Assert.Equal(s.SubmissionId, prescription.GetProperty("latestSubmissionId").GetGuid());
        Assert.Equal(1, prescription.GetProperty("revisionNumber").GetInt32());
        Assert.Equal("Zirconia Crown", prescription.GetProperty("templateName").GetString());
        Assert.Equal(new[] { "16", "21" }, prescription.GetProperty("teeth").EnumerateArray()
            .Select(t => t.GetString()).OrderBy(x => x).ToArray());
        Assert.Contains(prescription.GetProperty("highlights").EnumerateArray(),
            h => h.GetProperty("binding").GetString() == "shade"
                && h.GetProperty("displayValue").GetString()!.Contains("A2", StringComparison.Ordinal));
        Assert.Equal(1, prescription.GetProperty("revisions").GetArrayLength());

        // Files summary: version chain + portal visibility flag (staff-only fields).
        var files = ws.GetProperty("files").GetProperty("data");
        Assert.Equal(4, files.GetProperty("totalAssets").GetInt32());
        Assert.Equal(2, files.GetProperty("latestVersion").GetInt32());
        Assert.Equal(3, files.GetProperty("portalVisibleCount").GetInt32());
        var recentFiles = files.GetProperty("recent").EnumerateArray().ToList();
        var v1Row = recentFiles.Single(f => f.GetProperty("assetId").GetGuid() == rich.DesignV1);
        var v2Row = recentFiles.Single(f => f.GetProperty("assetId").GetGuid() == rich.DesignV2);
        Assert.False(v1Row.GetProperty("isLatestVersion").GetBoolean());
        Assert.True(v2Row.GetProperty("isLatestVersion").GetBoolean());
        Assert.Equal(2, v2Row.GetProperty("version").GetInt32());
        Assert.Equal(rich.DesignV1, v2Row.GetProperty("supersedesAssetId").GetGuid());
        Assert.NotNull(v1Row.GetProperty("uploadedByName").GetString());

        // Collaboration: internal + clinic-visible both present for staff, with unread.
        var collab = ws.GetProperty("collaboration").GetProperty("data");
        Assert.Equal(2, collab.GetProperty("totalConversations").GetInt32());
        Assert.Equal(1, collab.GetProperty("clinicVisibleCount").GetInt32());
        Assert.Equal(1, collab.GetProperty("internalCount").GetInt32());
        Assert.True(collab.GetProperty("unreadCount").GetInt32() >= 1);
        Assert.Contains(collab.GetProperty("recent").EnumerateArray(),
            c => c.GetProperty("conversationId").GetGuid() == rich.InternalConversationId
                && c.GetProperty("visibility").GetString() == "Internal");
        Assert.Contains(collab.GetProperty("recent").EnumerateArray(),
            c => c.GetProperty("conversationId").GetGuid() == rich.ClinicConversationId
                && c.GetProperty("visibility").GetString() == "ClinicVisible"
                && c.GetProperty("lastMessageIsMine").GetBoolean() == false
                && c.GetProperty("lastMessagePreview").GetString()!.Contains("Portal question"));

        // Production: blocked + overdue task, operations/list bounded.
        var production = ws.GetProperty("production").GetProperty("data");
        Assert.Equal(1, production.GetProperty("blocked").GetInt32());
        Assert.Equal(1, production.GetProperty("overdueOpen").GetInt32());
        var blockedTask = production.GetProperty("tasks").EnumerateArray()
            .Single(t => t.GetProperty("taskId").GetGuid() == rich.BlockedTaskId);
        Assert.Equal("Blocked", blockedTask.GetProperty("status").GetString());
        Assert.Equal("Waiting for zirconia blank", blockedTask.GetProperty("statusNote").GetString());
        Assert.True(blockedTask.GetProperty("isOverdue").GetBoolean());
        Assert.Contains(production.GetProperty("tasks").EnumerateArray(),
            t => t.GetProperty("taskId").GetGuid() == rich.ReworkTaskId && t.GetProperty("kind").GetString() == "Rework");

        // Quality: failed inspection + observations shape + NCR + active hold + pending release.
        var quality = ws.GetProperty("quality").GetProperty("data");
        Assert.Equal(1, quality.GetProperty("totalInspections").GetInt32());
        Assert.Equal(1, quality.GetProperty("failed").GetInt32());
        Assert.Equal(1, quality.GetProperty("openNonconformances").GetInt32());
        var inspection = quality.GetProperty("inspections").EnumerateArray().Single();
        Assert.Equal(rich.InspectionId, inspection.GetProperty("inspectionId").GetGuid());
        Assert.Equal("Margin discrepancy detected", inspection.GetProperty("reason").GetString());
        Assert.Contains(quality.GetProperty("nonconformances").EnumerateArray(),
            n => n.GetProperty("ncrId").GetGuid() == rich.NcrId && n.GetProperty("status").GetString() == "Open");
        Assert.Contains(quality.GetProperty("releases").EnumerateArray(),
            r => r.GetProperty("releaseId").GetGuid() == rich.ReleaseId && r.GetProperty("status").GetString() == "Pending");
        Assert.Contains(quality.GetProperty("activeHolds").EnumerateArray(),
            h => h.GetProperty("holdId").GetGuid() == rich.HoldId
                && h.GetProperty("reason").GetString() == "Awaiting shade confirmation");

        // Approvals are bound to the exact asset version; pin + open revision request.
        var approvals = ws.GetProperty("approvals").GetProperty("data");
        Assert.Equal(1, approvals.GetProperty("approvedCount").GetInt32());
        Assert.Equal(1, approvals.GetProperty("pendingRevisionCount").GetInt32());
        Assert.Equal(rich.ApprovalId, approvals.GetProperty("pinnedApprovalId").GetGuid());
        var approvalRow = approvals.GetProperty("approvals").EnumerateArray().Single();
        Assert.Equal(rich.ApprovalId, approvalRow.GetProperty("approvalId").GetGuid());
        Assert.Equal(rich.DesignV1, approvalRow.GetProperty("assetId").GetGuid());
        Assert.Equal(1, approvalRow.GetProperty("assetVersion").GetInt32());
        Assert.True(approvalRow.GetProperty("isPinned").GetBoolean());
        var revRow = approvals.GetProperty("revisionRequests").EnumerateArray().Single();
        Assert.Equal(rich.RevisionRequestId, revRow.GetProperty("requestId").GetGuid());
        Assert.Equal(rich.DesignV2, revRow.GetProperty("assetId").GetGuid());
        Assert.Equal("Open", revRow.GetProperty("status").GetString());
        Assert.Equal("16", revRow.GetProperty("tooth").GetString());

        // Delivery: persisted failed shipment with clinic-safe details.
        var delivery = ws.GetProperty("delivery").GetProperty("data");
        Assert.Equal("Failed", delivery.GetProperty("latestStatus").GetString());
        Assert.Equal(1, delivery.GetProperty("totalShipments").GetInt32());
        var shipment = delivery.GetProperty("shipments").EnumerateArray().Single();
        Assert.Equal(rich.ShipmentId, shipment.GetProperty("shipmentId").GetGuid());
        Assert.Equal("Clinic closed at delivery time", shipment.GetProperty("failureReason").GetString());

        // Finance: issued + partially paid invoice with overdue count and totals.
        var financial = ws.GetProperty("financial").GetProperty("data");
        Assert.Equal(1, financial.GetProperty("overdueInvoiceCount").GetInt32());
        var invoice = financial.GetProperty("invoices").EnumerateArray().Single();
        Assert.Equal(rich.InvoiceId, invoice.GetProperty("invoiceId").GetGuid());
        Assert.Equal("PartiallyPaid", invoice.GetProperty("status").GetString());
        Assert.Equal(30m, invoice.GetProperty("paidAmount").GetDecimal());
        Assert.True(invoice.GetProperty("balance").GetDecimal() > 0);
        Assert.Equal(1, invoice.GetProperty("payments").GetArrayLength());
        var totals = financial.GetProperty("totals").EnumerateArray().Single();
        Assert.Equal("USD", totals.GetProperty("currency").GetString());
        Assert.Equal(invoice.GetProperty("total").GetDecimal(), totals.GetProperty("invoiced").GetDecimal());
        Assert.Equal(30m, totals.GetProperty("paid").GetDecimal());

        // Server-computed attention is ordered and factual.
        var attention = ws.GetProperty("attention").EnumerateArray().ToList();
        var codes = attention.Select(a => a.GetProperty("code").GetString()!).ToList();
        Assert.Contains("case.due-overdue", codes);
        Assert.Contains("production.task-blocked", codes);
        Assert.Contains("production.task-overdue", codes);
        Assert.Contains("quality.hold-active", codes);
        Assert.Contains("quality.inspection-failed", codes);
        Assert.Contains("quality.ncr-open", codes);
        Assert.Contains("quality.release-pending", codes);
        Assert.Contains("approval.revision-pending", codes);
        Assert.Contains("delivery.failed", codes);
        Assert.Contains("finance.invoice-overdue", codes);
        Assert.Contains("collaboration.unread", codes);
        Assert.DoesNotContain("quality.rework-missing", codes);
        Assert.DoesNotContain("case.unassigned", codes);
        Assert.DoesNotContain("case.awaiting-acceptance", codes);
        var priorities = attention.Select(a => a.GetProperty("priority").GetString()).ToList();
        var order = priorities.Select(p => p == "High" ? 3 : p == "Medium" ? 2 : p == "Low" ? 1 : 0).ToList();
        Assert.Equal(order.OrderByDescending(x => x).ToList(), order);
        var blocked = attention.Single(a => a.GetProperty("code").GetString() == "production.task-blocked");
        Assert.Equal(rich.BlockedTaskId, blocked.GetProperty("relatedId").GetGuid());
        Assert.Contains("Waiting for zirconia blank", blocked.GetProperty("reason").GetString());
        Assert.Equal("#workspace-production", blocked.GetProperty("href").GetString());

        // Actions are allowed-only and point at existing owning workflows.
        var actions = ws.GetProperty("actions").EnumerateArray().ToList();
        var actionKeys = actions.Select(a => a.GetProperty("key").GetString()!).ToList();
        Assert.Contains("open-case-desk", actionKeys);
        Assert.Contains("open-prescription", actionKeys);
        Assert.Contains("upload-file", actionKeys);
        Assert.Contains("open-production", actionKeys);
        Assert.Contains("open-quality", actionKeys);
        Assert.Contains("open-approvals", actionKeys);
        Assert.Contains("open-delivery", actionKeys);
        Assert.Contains("open-financial", actionKeys);
        Assert.Contains("request-prescription-revision", actionKeys);
        // Assignment remains an allowed staff action while the case is accepted.
        Assert.Contains("assign-case", actionKeys);
        var officeAction = actions.Single(a => a.GetProperty("key").GetString() == "open-case-desk");
        Assert.Equal($"/org/{s.OrgId}/cases/{s.CaseId}", officeAction.GetProperty("href").GetString());

        // Timeline preview is bounded and includes grounded rows across modules.
        var timeline = ws.GetProperty("timeline").GetProperty("data");
        Assert.Equal(10, timeline.GetProperty("pageSize").GetInt32());
        Assert.True(timeline.GetProperty("hasMore").GetBoolean());
        var previewItems = timeline.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(10, previewItems.Count);
        Assert.All(previewItems, i => Assert.NotNull(i.GetProperty("occurredAtUtc").GetString()));
        // Preview never includes synthesized-from-same-fact duplicates for approvals.
        var fullTimeline = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/cases/{s.CaseId}/workspace/timeline?limit=50");
        Assert.True(fullTimeline.GetProperty("items").GetArrayLength() > 10);
        var allItems = fullTimeline.GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(allItems, i => i.GetProperty("sourceType").GetString() == "prescription");
        Assert.Contains(allItems, i => i.GetProperty("sourceType").GetString() == "collaboration"
            && i.GetProperty("eventType").GetString() == "collab.message");
        Assert.Contains(allItems, i => i.GetProperty("sourceType").GetString() == "note");
        Assert.Contains(allItems, i => i.GetProperty("sourceType").GetString() == "file"
            && i.GetProperty("relatedId").GetGuid() == rich.DesignV1 && i.GetProperty("versionLabel").GetString() == "v1");
        Assert.Contains(allItems, i => i.GetProperty("sourceType").GetString() == "approval"
            && i.GetProperty("eventType").GetString() == "approval.decided"
            && i.GetProperty("versionLabel").GetString() == "v1"
            && i.GetProperty("visibility").GetString() == "CLINIC_VISIBLE");
        Assert.Contains(allItems, i => i.GetProperty("sourceType").GetString() == "delivery"
            && i.GetProperty("eventType").GetString() == "shipment.failed");
        Assert.Contains(allItems, i => i.GetProperty("sourceType").GetString() == "finance"
            && i.GetProperty("eventType").GetString() == "finance.payment-recorded");
        Assert.DoesNotContain(allItems, i => i.GetProperty("eventType").GetString() == "case.asset-attached");
        Assert.DoesNotContain(allItems, i => i.GetProperty("eventType").GetString() == "case.design-approved");

        // Staff timeline pagination: cursor walking returns each row once.
        await WalkTimelineAsync(s.Owner, $"/api/v1/cases/{s.CaseId}/workspace/timeline", 3);

        // Dedicated attention endpoint mirrors the composed attention.
        var attentionResp = await s.Owner.GetAsync($"/api/v1/cases/{s.CaseId}/workspace/attention");
        Assert.Equal(HttpStatusCode.OK, attentionResp.StatusCode);
        var attentionBody = await attentionResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(codes, attentionBody.GetProperty("items").EnumerateArray()
            .Select(a => a.GetProperty("code").GetString()).ToList());

        // Invalid cursor / unknown case are truthful errors.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await s.Owner.GetAsync(
            $"/api/v1/cases/{s.CaseId}/workspace/timeline?cursor=not-base64!!")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Owner.GetAsync(
            $"/api/v1/cases/{Guid.NewGuid()}/workspace")).StatusCode);
    }

    // ------------------------------------------------------------------
    // Scenario B: clinic portal isolation, clinic safety, denied vs empty
    // ------------------------------------------------------------------

    [Fact]
    public async Task Portal_workspace_is_clinic_safe_and_isolated_from_other_clinics_and_internal_data()
    {
        var s = await SetupAsync("portalb", accept: true);
        var rich = await SeedRichDataAsync(s, issueInvoice: false);

        // Before the invoice is issued it is a draft: portal Financial is Available
        // with empty data, while internal draft does not leak. Staff sees the draft.
        var prePortalResp = await s.ClinicA.GetAsync($"/api/v1/portal/cases/{s.CaseId}/workspace?lang=en");
        Assert.Equal(HttpStatusCode.OK, prePortalResp.StatusCode);
        var prePortal = await prePortalResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Available", prePortal.GetProperty("financial").GetProperty("status").GetString());
        Assert.Empty(prePortal.GetProperty("financial").GetProperty("data").GetProperty("invoices").EnumerateArray());
        Assert.DoesNotContain(rich.InvoiceNumber, prePortal.GetRawText());
        var staffPre = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{s.CaseId}/workspace");
        Assert.Equal("Available", staffPre.GetProperty("financial").GetProperty("status").GetString());
        Assert.Equal("Draft", staffPre.GetProperty("financial").GetProperty("data")
            .GetProperty("invoices").EnumerateArray().Single().GetProperty("status").GetString());

        // Issue + partial payment, then verify portal Financial reflects its own invoice.
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.PostAsync($"/api/v1/invoices/{rich.InvoiceId}/issue", null)).StatusCode);
        var payResp = await PostWithKeyAsync(s.Owner, $"/api/v1/invoices/{rich.InvoiceId}/payments",
            new { amount = 30m, method = "Cash", reference = "RCPT-WS-002" }, $"pay-{Guid.NewGuid():N}");
        Assert.Equal(HttpStatusCode.Created, payResp.StatusCode);

        var portalResp = await s.ClinicA.GetAsync($"/api/v1/portal/cases/{s.CaseId}/workspace?lang=en");
        Assert.Equal(HttpStatusCode.OK, portalResp.StatusCode);
        var raw = await portalResp.Content.ReadAsStringAsync();
        var ws = JsonDocument.Parse(raw).RootElement;

        // Clinic-safe internal items never appear anywhere in the payload.
        foreach (var forbidden in new[]
        {
            "INTERNAL-REVISION-SECRET", "INTERNAL-NOTE-SECRET", "INTERNAL-CONV-TITLE",
            "INTERNAL-MSG-SECRET", "INTERNAL-TASK-TITLE", "INTERNAL-TASK-NOTE",
            "internal-lab-plan.png", "Waiting for zirconia blank", "Margin discrepancy detected",
            "Open margin discrepancy", "Awaiting shade confirmation",
            s.OwnerUser, "Rework margin"
        })
        {
            Assert.DoesNotContain(forbidden, raw);
        }

        var header = ws.GetProperty("header");
        Assert.Equal(s.CaseNumber, header.GetProperty("caseNumber").GetString());
        Assert.Equal("Accepted", header.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, header.GetProperty("assignedMembershipId").ValueKind);
        Assert.Equal(JsonValueKind.Null, header.GetProperty("assignedName").ValueKind);
        Assert.Equal(JsonValueKind.Null, header.GetProperty("branchId").ValueKind);
        Assert.Equal(JsonValueKind.Null, header.GetProperty("branchName").ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(header.GetProperty("clinicName").GetString()));
        Assert.Equal("PAT-WS-001", header.GetProperty("patientRef").GetString());

        // Portal overview uses clinic-safe tracking status, never internal stage codes.
        var overview = ws.GetProperty("overview");
        Assert.Equal("Overdue", overview.GetProperty("dueState").GetString());
        var safeStages = new[] { "Draft", "Received", "Preparing", "Scheduled", "InProduction", "Paused",
            "Rework", "Finishing", "QualityReview", "OnHold", "ReadyForDispatch", "Dispatched",
            "Delivered", "Rejected", "Cancelled", "Completed", "Unknown" };
        Assert.Contains(overview.GetProperty("stage").GetString(), safeStages);
        Assert.Contains(overview.GetProperty("milestones").EnumerateArray(),
            m => m.GetProperty("code").GetString() is not null and not "");

        // Prescription + Files + Collaboration + Approvals + Delivery + Financial available.
        Assert.Equal("Available", ws.GetProperty("prescription").GetProperty("status").GetString());
        Assert.Equal("Available", ws.GetProperty("files").GetProperty("status").GetString());
        Assert.Equal("Available", ws.GetProperty("collaboration").GetProperty("status").GetString());
        Assert.Equal("Available", ws.GetProperty("approvals").GetProperty("status").GetString());
        Assert.Equal("Available", ws.GetProperty("delivery").GetProperty("status").GetString());
        Assert.Equal("Available", ws.GetProperty("financial").GetProperty("status").GetString());
        Assert.Equal("Forbidden", ws.GetProperty("production").GetProperty("status").GetString());
        Assert.Equal("Forbidden", ws.GetProperty("quality").GetProperty("status").GetString());
        Assert.Equal("forbidden", ws.GetProperty("production").GetProperty("errorCode").GetString());
        Assert.Equal("forbidden", ws.GetProperty("quality").GetProperty("errorCode").GetString());

        // Clinic sees only portal-visible files and no staff identity fields.
        var files = ws.GetProperty("files").GetProperty("data");
        Assert.Equal(3, files.GetProperty("totalAssets").GetInt32()); // scan + design v1 + design v2
        var recentFiles = files.GetProperty("recent").EnumerateArray().ToList();
        Assert.Equal(3, recentFiles.Count);
        Assert.DoesNotContain(recentFiles, f => f.GetProperty("assetId").GetGuid() == rich.InternalAsset);
        Assert.All(recentFiles, f =>
        {
            Assert.Equal(JsonValueKind.Null, f.GetProperty("uploadedByMembershipId").ValueKind);
            Assert.Equal(JsonValueKind.Null, f.GetProperty("uploadedByName").ValueKind);
            Assert.Equal(JsonValueKind.Null, f.GetProperty("role").ValueKind);
        });

        // Collaboration shows only clinic-visible threads; no internal count leak.
        var collab = ws.GetProperty("collaboration").GetProperty("data");
        Assert.Equal(1, collab.GetProperty("totalConversations").GetInt32());
        Assert.Equal(1, collab.GetProperty("clinicVisibleCount").GetInt32());
        var conv = collab.GetProperty("recent").EnumerateArray().Single();
        Assert.Equal(rich.ClinicConversationId, conv.GetProperty("conversationId").GetGuid());
        Assert.Equal("ClinicVisible", conv.GetProperty("visibility").GetString());
        Assert.DoesNotContain(collab.GetProperty("recent").EnumerateArray(),
            c => c.GetProperty("conversationId").GetGuid() == rich.InternalConversationId);

        // Approvals: portal-visible only, no staff identity, no internal revision requests.
        var approvals = ws.GetProperty("approvals").GetProperty("data");
        var approval = approvals.GetProperty("approvals").EnumerateArray().Single();
        Assert.Equal(rich.DesignV1, approval.GetProperty("assetId").GetGuid());
        Assert.Equal(1, approval.GetProperty("assetVersion").GetInt32());
        Assert.Equal(JsonValueKind.Null, approval.GetProperty("createdByMembershipId").ValueKind);
        Assert.Equal(JsonValueKind.Null, approval.GetProperty("createdByName").ValueKind);
        Assert.Empty(approvals.GetProperty("revisionRequests").EnumerateArray());

        // Financial: portal sees its issued invoice; totals match that invoice.
        var financial = ws.GetProperty("financial").GetProperty("data");
        var invoice = financial.GetProperty("invoices").EnumerateArray().Single();
        Assert.Equal(rich.InvoiceId, invoice.GetProperty("invoiceId").GetGuid());
        Assert.Equal("PartiallyPaid", invoice.GetProperty("status").GetString());
        Assert.Equal(30m, invoice.GetProperty("paidAmount").GetDecimal());
        Assert.Equal(1, financial.GetProperty("overdueInvoiceCount").GetInt32());
        Assert.Equal(1, invoice.GetProperty("payments").GetArrayLength());
        Assert.Equal(1, financial.GetProperty("totals").GetArrayLength());

        // Delivery: own shipment only, clinic-safe fields.
        var delivery = ws.GetProperty("delivery").GetProperty("data");
        Assert.Equal("Failed", delivery.GetProperty("latestStatus").GetString());
        Assert.Equal(s.ClinicAId, delivery.GetProperty("shipments").EnumerateArray().Single()
            .GetProperty("clinicId").GetGuid());

        // Attention is clinic-safe: no internal production/quality/task/file attention.
        var portalAttentionCodes = ws.GetProperty("attention").EnumerateArray()
            .Select(a => a.GetProperty("code").GetString()!).ToList();
        Assert.Contains("case.due-overdue", portalAttentionCodes);
        Assert.Contains("delivery.failed", portalAttentionCodes);
        Assert.Contains("finance.invoice-overdue", portalAttentionCodes);
        Assert.DoesNotContain(portalAttentionCodes, c => c.StartsWith("production.", StringComparison.Ordinal)
            || c.StartsWith("quality.", StringComparison.Ordinal)
            || c is "case.unassigned" or "case.awaiting-acceptance" or "files.missing-source" or "approval.revision-pending");
        Assert.All(ws.GetProperty("attention").EnumerateArray(), a =>
            Assert.False((a.GetProperty("href").GetString() ?? "").Contains("/org/", StringComparison.Ordinal)));

        // Actions contain only allowed clinic-side actions.
        var portalActions = ws.GetProperty("actions").EnumerateArray().Select(a => a.GetProperty("key").GetString()!).ToList();
        Assert.Contains("open-case", portalActions);
        Assert.Contains("open-prescription", portalActions);
        Assert.Contains("upload-file", portalActions);
        Assert.Contains("open-collaboration", portalActions);
        Assert.Contains("open-delivery", portalActions);
        Assert.Contains("open-financial", portalActions);
        Assert.Contains("open-timeline", portalActions);
        Assert.DoesNotContain(portalActions, k => k is "assign-case" or "request-prescription-revision"
            or "open-production" or "open-quality" or "open-approvals" or "decide-case" or "submit-case");

        // Portal timeline preview + full pagination: clinic-visible rows only, no identities.
        var timeline = ws.GetProperty("timeline").GetProperty("data");
        Assert.Equal(10, timeline.GetProperty("pageSize").GetInt32());
        Assert.All(timeline.GetProperty("items").EnumerateArray(), item =>
        {
            Assert.Equal("CLINIC_VISIBLE", item.GetProperty("visibility").GetString());
            Assert.Equal(JsonValueKind.Null, item.GetProperty("actorMembershipId").ValueKind);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("actorName").ValueKind);
            Assert.Contains(item.GetProperty("actorSide").GetString(), new[] { "Clinic", "Lab", "System" });
        });
        await WalkTimelineAsync(s.ClinicA, $"/api/v1/portal/cases/{s.CaseId}/workspace/timeline", 3, 60);
        var portalTimeline = await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseId}/workspace/timeline?limit=50");
        var rows = portalTimeline.GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(rows, r => r.GetProperty("sourceType").GetString() == "prescription");
        Assert.Contains(rows, r => r.GetProperty("sourceType").GetString() == "collaboration"
            && r.GetProperty("detail").GetString() == "Clinic visible: design preview shared");
        Assert.Contains(rows, r => r.GetProperty("sourceType").GetString() == "collaboration"
            && r.GetProperty("detail").GetString() == "Portal question: is shade A2 final?");
        Assert.Contains(rows, r => r.GetProperty("sourceType").GetString() == "note"
            && r.GetProperty("detail").GetString() == "Clinic update: design ready for review");
        Assert.Contains(rows, r => r.GetProperty("sourceType").GetString() == "file"
            && r.GetProperty("relatedId").GetGuid() == rich.DesignV2);
        Assert.Contains(rows, r => r.GetProperty("sourceType").GetString() == "approval"
            && r.GetProperty("versionLabel").GetString() == "v1");
        Assert.Contains(rows, r => r.GetProperty("sourceType").GetString() == "delivery"
            && r.GetProperty("eventType").GetString() == "shipment.failed");
        Assert.Contains(rows, r => r.GetProperty("sourceType").GetString() == "finance"
            && r.GetProperty("eventType").GetString() == "finance.payment-recorded");
        foreach (var forbidden in new[]
        {
            "INTERNAL-REVISION-SECRET", "INTERNAL-NOTE-SECRET", "INTERNAL-CONV-TITLE",
            "INTERNAL-MSG-SECRET", "INTERNAL-TASK-TITLE", "INTERNAL-TASK-NOTE",
            "internal-lab-plan.png", "Waiting for zirconia blank"
        })
        {
            Assert.DoesNotContain(forbidden, portalTimeline.GetRawText());
        }
        Assert.All(rows, r =>
        {
            Assert.Equal("CLINIC_VISIBLE", r.GetProperty("visibility").GetString());
            Assert.Equal(JsonValueKind.Null, r.GetProperty("actorMembershipId").ValueKind);
            Assert.Equal(JsonValueKind.Null, r.GetProperty("actorName").ValueKind);
        });
        Assert.DoesNotContain(rows, r => r.GetProperty("eventType").GetString()!.StartsWith("case.task-", StringComparison.Ordinal));
        Assert.DoesNotContain(rows, r => r.GetProperty("eventType").GetString() == "case.asset-attached");
        Assert.DoesNotContain(rows, r => r.GetProperty("eventType").GetString() == "case.design-approved");
        // Case event rows never expose raw internal detail text.
        Assert.All(rows.Where(r => r.GetProperty("sourceType").GetString() == "case"), r =>
            Assert.Equal(JsonValueKind.Null, r.GetProperty("detail").ValueKind));

        // Other clinic (same org) and foreign tenant get blind 404s everywhere.
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.ClinicB.GetAsync($"/api/v1/portal/cases/{s.CaseId}/workspace")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.ClinicB.GetAsync($"/api/v1/portal/cases/{s.CaseId}/workspace/timeline")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.ClinicB.GetAsync($"/api/v1/portal/cases/{s.CaseId}/workspace/attention")).StatusCode);

        var otherUser = "wsotherorg";
        await RegisterConfirmAsync(Anonymous, otherUser, $"{otherUser}@lab.test");
        var otherMemberless = await LoginAsync(otherUser);
        var otherOrg = await CreateOrgAsync(otherMemberless, "Other Lab");
        var otherOwner = await LoginAsync(otherUser, otherOrg);
        Assert.Equal(HttpStatusCode.NotFound,
            (await otherOwner.GetAsync($"/api/v1/cases/{s.CaseId}/workspace")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await otherOwner.GetAsync($"/api/v1/cases/{s.CaseId}/workspace/timeline")).StatusCode);

        // Portal role without portal.invoices.read: workspace still loads, financial
        // is Forbidden (never empty success), no finance timeline, no finance action.
        var (limitedClient, _) = await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicAId,
            $"limited{s.OrgId:N}@clinic.test", $"wslimited{s.OrgId:N}"[..14],
            ["portal.read", "portal.orders.create", "portal.communicate"]);
        var limitedResp = await limitedClient.GetAsync($"/api/v1/portal/cases/{s.CaseId}/workspace?lang=en");
        Assert.Equal(HttpStatusCode.OK, limitedResp.StatusCode);
        var limited = await limitedResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Forbidden", limited.GetProperty("financial").GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, limited.GetProperty("financial").GetProperty("data").ValueKind);
        Assert.Equal("Available", limited.GetProperty("files").GetProperty("status").GetString());
        Assert.Equal("Available", limited.GetProperty("prescription").GetProperty("status").GetString());
        var limitedTimeline = await limitedClient.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseId}/workspace/timeline?limit=50");
        Assert.DoesNotContain(limitedTimeline.GetProperty("items").EnumerateArray(),
            i => i.GetProperty("sourceType").GetString() == "finance");
        Assert.DoesNotContain(limited.GetProperty("actions").EnumerateArray(),
            a => a.GetProperty("key").GetString() == "open-financial");
        Assert.DoesNotContain(limited.GetProperty("attention").EnumerateArray(),
            a => a.GetProperty("code").GetString() == "finance.invoice-overdue");
        Assert.Equal(HttpStatusCode.OK,
            (await limitedClient.GetAsync($"/api/v1/portal/cases/{s.CaseId}/workspace/attention")).StatusCode);
    }

    // ------------------------------------------------------------------
    // Scenario C: staff role permissions, actions, branch + tenant scope
    // ------------------------------------------------------------------

    [Fact]
    public async Task Staff_permissions_branch_scope_and_actions_are_enforced_server_side()
    {
        var s = await SetupAsync("rolesc", accept: true);
        var rich = await SeedRichDataAsync(s, issueInvoice: true);

        // Technician role: cases.read + tasks.read only.
        var (tech, _) = await InviteLabAsync(s.Owner, s.OrgId, $"tech{s.OrgId:N}@lab.test",
            $"wstech{s.OrgId:N}"[..14], ["cases.read", "tasks.read"]);
        var techResp = await tech.GetAsync($"/api/v1/cases/{s.CaseId}/workspace");
        Assert.Equal(HttpStatusCode.OK, techResp.StatusCode);
        var techWs = await techResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Available", techWs.GetProperty("prescription").GetProperty("status").GetString());
        Assert.Equal("Available", techWs.GetProperty("production").GetProperty("status").GetString());
        Assert.Equal("Available", techWs.GetProperty("approvals").GetProperty("status").GetString());
        Assert.Equal("Available", techWs.GetProperty("timeline").GetProperty("status").GetString());
        Assert.Equal("Forbidden", techWs.GetProperty("files").GetProperty("status").GetString());
        Assert.Equal("Forbidden", techWs.GetProperty("collaboration").GetProperty("status").GetString());
        Assert.Equal("Forbidden", techWs.GetProperty("quality").GetProperty("status").GetString());
        Assert.Equal("Forbidden", techWs.GetProperty("delivery").GetProperty("status").GetString());
        Assert.Equal("Forbidden", techWs.GetProperty("financial").GetProperty("status").GetString());
        Assert.All(new[] { "files", "collaboration", "quality", "delivery", "financial" }, section =>
        {
            Assert.Equal("forbidden", techWs.GetProperty(section).GetProperty("errorCode").GetString());
            Assert.Equal(JsonValueKind.Null, techWs.GetProperty(section).GetProperty("data").ValueKind);
        });
        var techActions = techWs.GetProperty("actions").EnumerateArray()
            .Select(a => a.GetProperty("key").GetString()!).ToList();
        Assert.DoesNotContain(techActions, k => k is "upload-file" or "request-prescription-revision"
            or "open-quality" or "open-delivery" or "open-financial" or "open-collaboration");
        Assert.Contains("open-production", techActions);
        Assert.Contains("open-approvals", techActions);
        Assert.Contains("open-prescription", techActions);
        var techAttention = techWs.GetProperty("attention").EnumerateArray()
            .Select(a => a.GetProperty("code").GetString()!).ToList();
        Assert.Contains("production.task-blocked", techAttention);
        Assert.Contains("production.task-overdue", techAttention);
        Assert.DoesNotContain(techAttention, c => c.StartsWith("quality.", StringComparison.Ordinal)
            || c.StartsWith("finance.", StringComparison.Ordinal)
            || c is "files.missing-source" or "case.awaiting-acceptance");
        var techTimeline = await tech.GetFromJsonAsync<JsonElement>(
            $"/api/v1/cases/{s.CaseId}/workspace/timeline?limit=50");
        Assert.DoesNotContain(techTimeline.GetProperty("items").EnumerateArray(),
            i => i.GetProperty("sourceType").GetString() is "file" or "finance" or "collaboration"
                || i.GetProperty("eventType").GetString()!.StartsWith("case.qc-", StringComparison.Ordinal)
                || i.GetProperty("eventType").GetString()!.StartsWith("case.quality-release-", StringComparison.Ordinal));

        // Role with cases.read only: production also Forbidden, workspace still 200.
        var (caseOnly, _) = await InviteLabAsync(s.Owner, s.OrgId, $"caseonly{s.OrgId:N}@lab.test",
            $"wscase{s.OrgId:N}"[..14], ["cases.read"]);
        var caseOnlyWs = await caseOnly.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{s.CaseId}/workspace");
        Assert.Equal("Forbidden", caseOnlyWs.GetProperty("production").GetProperty("status").GetString());
        Assert.Equal("Available", caseOnlyWs.GetProperty("prescription").GetProperty("status").GetString());
        Assert.Equal("Available", caseOnlyWs.GetProperty("approvals").GetProperty("status").GetString());
        var caseOnlyTimeline = await caseOnly.GetFromJsonAsync<JsonElement>(
            $"/api/v1/cases/{s.CaseId}/workspace/timeline?limit=50");
        Assert.DoesNotContain(caseOnlyTimeline.GetProperty("items").EnumerateArray(),
            i => i.GetProperty("sourceType").GetString() is "file" or "finance" or "collaboration"
                || i.GetProperty("eventType").GetString()!.StartsWith("case.task-", StringComparison.Ordinal));

        // Staff role without cases.read is forbidden on every workspace endpoint.
        var (shippingOnly, _) = await InviteLabAsync(s.Owner, s.OrgId, $"shiponly{s.OrgId:N}@lab.test",
            $"wsship{s.OrgId:N}"[..14], ["shipping.read"]);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await shippingOnly.GetAsync($"/api/v1/cases/{s.CaseId}/workspace")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await shippingOnly.GetAsync($"/api/v1/cases/{s.CaseId}/workspace/timeline")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await shippingOnly.GetAsync($"/api/v1/cases/{s.CaseId}/workspace/attention")).StatusCode);

        // Branch scope: case assigned to branch B; branch A member gets blind 404,
        // branch B member with the same role gets the workspace.
        var branchA = await CreateBranchAsync(s.Owner, s.OrgId, "Branch A");
        var branchB = await CreateBranchAsync(s.Owner, s.OrgId, "Branch B");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var entity = await db.Cases.IgnoreQueryFilters().FirstAsync(c => c.CaseId == s.CaseId);
            entity.BranchId = branchB;
            await db.SaveChangesAsync();
        }
        var branchAUser = $"wsbra{s.OrgId:N}"[..14];
        var branchBUser = $"wsbrb{s.OrgId:N}"[..14];
        var branchAEmail = $"bra{s.OrgId:N}@lab.test";
        var branchBEmail = $"brb{s.OrgId:N}@lab.test";
        var (branchAStaff, branchAMembership) = await InviteLabAsync(s.Owner, s.OrgId,
            branchAEmail, branchAUser, ["cases.read"]);
        var (branchBStaff, branchBMembership) = await InviteLabAsync(s.Owner, s.OrgId,
            branchBEmail, branchBUser, ["cases.read"]);
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.PatchAsJsonAsync(
            $"/api/v1/memberships/{branchAMembership}/branch", new { branchId = branchA })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.PatchAsJsonAsync(
            $"/api/v1/memberships/{branchBMembership}/branch", new { branchId = branchB })).StatusCode);
        // Re-login so the branch claim reflects the updated membership.
        var branchALogin = await LoginAsync(branchAUser, s.OrgId);
        var branchBLogin = await LoginAsync(branchBUser, s.OrgId);
        Assert.Equal(HttpStatusCode.NotFound, (await branchALogin.GetAsync(
            $"/api/v1/cases/{s.CaseId}/workspace")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await branchALogin.GetAsync(
            $"/api/v1/cases/{s.CaseId}/workspace/timeline")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await branchBLogin.GetAsync(
            $"/api/v1/cases/{s.CaseId}/workspace")).StatusCode);
        var branchBWs = await branchBLogin.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{s.CaseId}/workspace");
        Assert.Equal(branchB, branchBWs.GetProperty("header").GetProperty("branchId").GetGuid());
        Assert.Equal("Branch B", branchBWs.GetProperty("header").GetProperty("branchName").GetString());
        _ = branchAStaff; _ = branchBStaff; _ = rich;
    }

    // ------------------------------------------------------------------
    // Scenario D: partial availability (Unavailable != empty success)
    // ------------------------------------------------------------------

    [Fact]
    public async Task Section_failure_is_reported_unavailable_without_breaking_workspace()
    {
        var s = await SetupAsync("partiald", accept: true);
        _ = await SeedRichDataAsync(s, issueInvoice: true);

        // Baseline via real host is 200 and all sections available.
        var baseline = await s.Owner.GetAsync($"/api/v1/cases/{s.CaseId}/workspace");
        Assert.Equal(HttpStatusCode.OK, baseline.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var realStore = scope.ServiceProvider.GetRequiredService<ICaseWorkspaceStore>();
        var failingStore = new FailingSectionStore(realStore);
        var service = ActivatorUtilities.CreateInstance<CaseWorkspaceService>(scope.ServiceProvider, failingStore);
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var membership = await db.Memberships.IgnoreQueryFilters().FirstAsync(m => m.MembershipId == s.OwnerMembershipId);
        var ctx = new MembershipContext(membership.UserId, membership.MembershipId, membership.OrgId,
            membership.BranchId, true, [], membership.TokenVersion);

        using var tenant = scope.ServiceProvider.GetRequiredService<ITenantScope>().BeginScope(s.OrgId);
        var outcome = await service.GetStaffWorkspaceAsync(ctx, s.CaseId, "en");
        Assert.True(outcome.IsSuccess);
        var ws = outcome.Value;
        Assert.Equal(CaseWorkspaceSectionStatuses.Unavailable, ws.Files.Status);
        Assert.Equal("section_unavailable", ws.Files.ErrorCode);
        Assert.False(ws.Files.IsAvailable);
        Assert.Null(ws.Files.Data);
        Assert.Equal(CaseWorkspaceSectionStatuses.Unavailable, ws.Quality.Status);
        Assert.Null(ws.Quality.Data);
        // Other sections still compose truthfully.
        Assert.True(ws.Prescription.IsAvailable);
        Assert.NotNull(ws.Prescription.Data);
        Assert.True(ws.Production.IsAvailable);
        Assert.NotNull(ws.Production.Data);
        Assert.True(ws.Financial.IsAvailable);
        Assert.NotNull(ws.Financial.Data);
        Assert.True(ws.Timeline.IsAvailable);
        Assert.False(ws.Files.Status == CaseWorkspaceSectionStatuses.Available);
        // Unavailable sections never fabricate attention items.
        Assert.DoesNotContain(ws.Attention, a => a.Section is "files" or "quality");
        Assert.True(ws.Attention.Any(a => a.Code == "production.task-blocked"),
            $"Expected production.task-blocked; got [{string.Join(", ", ws.Attention.Select(a => a.Code))}] "
            + $"blocked={ws.Production.Data!.Blocked} tasks={ws.Production.Data.Tasks.Count}");

        // Permission denial is reported distinctly from both empty success and failure.
        var techMembershipId = Guid.NewGuid();
        var techCtx = new MembershipContext(Guid.NewGuid(), techMembershipId, membership.OrgId,
            null, false, ["cases.read", "tasks.read"], membership.TokenVersion);
        var techOutcome = await service.GetStaffWorkspaceAsync(techCtx, s.CaseId, "en");
        Assert.True(techOutcome.IsSuccess);
        Assert.Equal(CaseWorkspaceSectionStatuses.Forbidden, techOutcome.Value.Financial.Status);
        Assert.Equal(CaseWorkspaceSectionStatuses.Forbidden, techOutcome.Value.Quality.Status);
        // Files is denied by permission before the store is touched.
        Assert.Equal(CaseWorkspaceSectionStatuses.Forbidden, techOutcome.Value.Files.Status);
        // With assets.read granted, the same failing store surfaces Unavailable.
        var assetsCtx = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), membership.OrgId,
            null, false, ["cases.read", "assets.read"], membership.TokenVersion);
        var assetsOutcome = await service.GetStaffWorkspaceAsync(assetsCtx, s.CaseId, "en");
        Assert.True(assetsOutcome.IsSuccess);
        Assert.Equal(CaseWorkspaceSectionStatuses.Unavailable, assetsOutcome.Value.Files.Status);
        Assert.Null(assetsOutcome.Value.Files.Data);
    }

    // ------------------------------------------------------------------
    // Scenario E: prescription amendment versions, open amendment attention
    // ------------------------------------------------------------------

    [Fact]
    public async Task Prescription_amendment_flow_updates_workspace_versions_attention_and_timeline()
    {
        var s = await SetupAsync("amende", accept: true);
        // Staff requests a revision (Module 03 owning workflow).
        var amendReq = await s.Owner.PostAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/prescriptions/submissions/{s.SubmissionId}/amendment-requests",
            new { reason = "Please correct shade on tooth 16." });
        Assert.Equal(HttpStatusCode.Created, amendReq.StatusCode);
        var amendmentId = (await amendReq.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("amendmentRequestId").GetGuid();

        // Portal workspace reflects the open amendment, its attention + action.
        var portalOpen = await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseId}/workspace?lang=en");
        var pPresc = portalOpen.GetProperty("prescription").GetProperty("data");
        Assert.Equal(amendmentId, pPresc.GetProperty("openAmendmentRequestId").GetGuid());
        Assert.Equal(s.SubmissionId, pPresc.GetProperty("openAmendmentSubmissionId").GetGuid());
        Assert.Equal("Please correct shade on tooth 16.", pPresc.GetProperty("openAmendmentReason").GetString());
        Assert.Contains(portalOpen.GetProperty("attention").EnumerateArray(),
            a => a.GetProperty("code").GetString() == "prescription.amendment-open"
                && a.GetProperty("priority").GetString() == "High"
                && (a.GetProperty("href").GetString() ?? "").Contains($"/portal/prescriptions/submissions/{s.SubmissionId}/amend"));
        Assert.Contains(portalOpen.GetProperty("actions").EnumerateArray(),
            a => a.GetProperty("key").GetString() == "amend-prescription");
        var portalTimelineOpen = await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseId}/workspace/timeline?limit=50");
        Assert.Contains(portalTimelineOpen.GetProperty("items").EnumerateArray(),
            i => i.GetProperty("eventType").GetString() == "prescription.amendment-requested"
                && i.GetProperty("category").GetString() == "prescription");
        // Portal never receives the staff actor's membership id on amendment rows.
        Assert.All(portalTimelineOpen.GetProperty("items").EnumerateArray().Where(i =>
            i.GetProperty("eventType").GetString()!.StartsWith("prescription.", StringComparison.Ordinal)),
            i => Assert.Equal(JsonValueKind.Null, i.GetProperty("actorMembershipId").ValueKind));

        // Staff workspace shows open amendment + its action.
        var staffOpen = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{s.CaseId}/workspace");
        Assert.Equal(amendmentId, staffOpen.GetProperty("prescription").GetProperty("data")
            .GetProperty("openAmendmentRequestId").GetGuid());
        Assert.Contains(staffOpen.GetProperty("attention").EnumerateArray(),
            a => a.GetProperty("code").GetString() == "prescription.amendment-open"
                && a.GetProperty("priority").GetString() == "Medium");

        // Clinic submits the amended revision (rev 2) with a changed shade.
        var upload = await UploadPortalPrescriptionAsync(s.ClinicA, PngBytes, "scan-amended.png");
        var newAssetId = upload.GetProperty("assetId").GetGuid();
        var amendedValues = ValidValues(s.ProductId, s.MaterialId, s.ScanAssetId);
        amendedValues["shade"] = "VITA_CLASSICAL:A3";
        amendedValues["scan"] = new[] { s.ScanAssetId.ToString(), newAssetId.ToString() };
        var amendSubmit = await PostWithKeyAsync(s.ClinicA,
            $"/api/v1/portal/prescriptions/amendments/{amendmentId}/submit",
            new { values = amendedValues }, $"ws-amend-{Guid.NewGuid():N}");
        Assert.Equal(HttpStatusCode.Created, amendSubmit.StatusCode);
        var sub2 = await amendSubmit.Content.ReadFromJsonAsync<JsonElement>();
        var sub2Id = sub2.GetProperty("submissionId").GetGuid();
        Assert.Equal(2, sub2.GetProperty("revisionNumber").GetInt32());
        Assert.Equal("Submitted", sub2.GetProperty("caseStatus").GetString());

        // Staff workspace now shows both revisions, latest values and no open amendment.
        var staffAfter = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{s.CaseId}/workspace?lang=en");
        var presAfter = staffAfter.GetProperty("prescription").GetProperty("data");
        Assert.Equal(sub2Id, presAfter.GetProperty("latestSubmissionId").GetGuid());
        Assert.Equal(2, presAfter.GetProperty("revisionNumber").GetInt32());
        Assert.Equal(JsonValueKind.Null, presAfter.GetProperty("openAmendmentRequestId").ValueKind);
        var revisions = presAfter.GetProperty("revisions").EnumerateArray().ToList();
        Assert.Equal(2, revisions.Count);
        Assert.Equal(new[] { 1, 2 }, revisions.Select(r => r.GetProperty("revisionNumber").GetInt32()).ToArray());
        Assert.True(revisions.Single(r => r.GetProperty("revisionNumber").GetInt32() == 2)
            .GetProperty("isCurrent").GetBoolean());
        Assert.Contains(presAfter.GetProperty("highlights").EnumerateArray(),
            h => h.GetProperty("binding").GetString() == "shade"
                && h.GetProperty("displayValue").GetString()!.Contains("A3", StringComparison.Ordinal));
        Assert.DoesNotContain(staffAfter.GetProperty("attention").EnumerateArray(),
            a => a.GetProperty("code").GetString() == "prescription.amendment-open");
        Assert.Contains(staffAfter.GetProperty("attention").EnumerateArray(),
            a => a.GetProperty("code").GetString() == "case.awaiting-acceptance");
        Assert.Equal(2, staffAfter.GetProperty("header").GetProperty("currentPrescriptionRevision").GetInt32());

        // Portal workspace after amendment: rev 2 snapshot, no open amendment.
        var portalAfter = await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseId}/workspace?lang=en");
        var pAfter = portalAfter.GetProperty("prescription").GetProperty("data");
        Assert.Equal(sub2Id, pAfter.GetProperty("latestSubmissionId").GetGuid());
        Assert.Equal(2, pAfter.GetProperty("revisionNumber").GetInt32());
        Assert.Equal(JsonValueKind.Null, pAfter.GetProperty("openAmendmentRequestId").ValueKind);
        Assert.DoesNotContain(portalAfter.GetProperty("attention").EnumerateArray(),
            a => a.GetProperty("code").GetString() == "prescription.amendment-open");

        // Timeline history keeps both submission rows + the amendment request row.
        var staffTimeline = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/cases/{s.CaseId}/workspace/timeline?limit=50");
        var staffItems = staffTimeline.GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(staffItems, i => i.GetProperty("sourceType").GetString() == "prescription"
            && i.GetProperty("eventType").GetString() == "prescription.submitted"
            && i.GetProperty("relatedId").GetGuid() == s.SubmissionId);
        Assert.Contains(staffItems, i => i.GetProperty("sourceType").GetString() == "prescription"
            && i.GetProperty("eventType").GetString() == "prescription.amended"
            && i.GetProperty("relatedId").GetGuid() == sub2Id
            && (i.GetProperty("versionLabel").GetString() ?? "").StartsWith("r2", StringComparison.Ordinal)
            && (i.GetProperty("versionLabel").GetString() ?? "").Contains("v1", StringComparison.Ordinal));
        Assert.Contains(staffItems, i => i.GetProperty("eventType").GetString() == "prescription.amendment-requested");
        var portalItems = (await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseId}/workspace/timeline?limit=50"))
            .GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(portalItems, i => i.GetProperty("eventType").GetString() == "prescription.amended"
            && i.GetProperty("relatedId").GetGuid() == sub2Id);
        await WalkTimelineAsync(s.ClinicA, $"/api/v1/portal/cases/{s.CaseId}/workspace/timeline", 1, 80);
    }

    // Delegating store that simulates a real persistence outage for two
    // independent sections while leaving every other query healthy.
    private sealed class FailingSectionStore(ICaseWorkspaceStore inner) : ICaseWorkspaceStore
    {
        public Task<IReadOnlyDictionary<Guid, string>> GetMemberNamesAsync(
            Guid orgId, IReadOnlyCollection<Guid> membershipIds, CancellationToken ct = default) =>
            inner.GetMemberNamesAsync(orgId, membershipIds, ct);

        public Task<string?> GetBranchNameAsync(Guid orgId, Guid? branchId, CancellationToken ct = default) =>
            inner.GetBranchNameAsync(orgId, branchId, ct);

        public Task<IReadOnlyList<string>> GetLineCategoriesAsync(
            Guid orgId, Guid caseId, CancellationToken ct = default) =>
            inner.GetLineCategoriesAsync(orgId, caseId, ct);

        public Task<IReadOnlyList<CaseWorkspaceFileRow>> GetFilesAsync(
            Guid orgId, Guid caseId, bool portalOnly, CancellationToken ct = default) =>
            throw new InvalidOperationException("simulated file store outage");

        public Task<CaseWorkspaceProductionData> GetProductionAsync(
            Guid orgId, Guid caseId, CancellationToken ct = default) =>
            inner.GetProductionAsync(orgId, caseId, ct);

        public Task<CaseWorkspaceQualityData> GetQualityAsync(
            Guid orgId, Guid caseId, CancellationToken ct = default) =>
            throw new InvalidOperationException("simulated quality store outage");

        public Task<CaseWorkspaceApprovalData> GetApprovalsAsync(
            Guid orgId, Guid caseId, CancellationToken ct = default) =>
            inner.GetApprovalsAsync(orgId, caseId, ct);

        public Task<IReadOnlyList<CaseWorkspaceShipmentRow>> GetShipmentsAsync(
            Guid orgId, Guid caseId, CancellationToken ct = default) =>
            inner.GetShipmentsAsync(orgId, caseId, ct);

        public Task<IReadOnlyList<CaseWorkspaceTimelineRawRow>> GetTimelineRowsAsync(
            CaseWorkspaceTimelineQuery query, CancellationToken ct = default) =>
            inner.GetTimelineRowsAsync(query, ct);
    }
}
