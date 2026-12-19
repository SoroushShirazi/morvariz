// Module 10 API surface checks: authentication, permissions, validation,
// tenant isolation, traceability/valuation protection and end-to-end HTTP flow.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AdvancedInventoryApiTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public AdvancedInventoryApiTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private async Task<(HttpClient Client, Guid OrgId, Guid UserId)> OwnerAsync(string label = "invapi")
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"{label}{suffix}@inventory.test";
        var user = $"{label}{suffix}";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register", new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) })).StatusCode);
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { userOrEmail = user, password = Pw });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("tokens").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var org = await client.PostAsJsonAsync("/api/v1/orgs", new { legalName = $"Inventory API Lab {suffix}", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, org.StatusCode);
        var orgId = (await org.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        client.DefaultRequestHeaders.Authorization = null;
        var loginOrg = await client.PostAsJsonAsync("/api/v1/auth/login", new { userOrEmail = user, password = Pw, organizationId = orgId });
        Assert.Equal(HttpStatusCode.OK, loginOrg.StatusCode);
        var orgToken = (await loginOrg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("tokens").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", orgToken);
        return (client, orgId, userId);
    }

    private async Task<HttpClient> InviteAsync(Guid orgId, Guid ownerUserId, string suffix, params string[] permissions)
    {
        var email = $"{suffix}-{Guid.NewGuid():N}@inventory.test";
        var user = $"i{suffix}{Guid.NewGuid():N}"[..16];
        Guid roleId;
        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ms = sp.GetRequiredService<IMembershipStore>();
            var m = await ms.FindActiveAsync(ownerUserId, orgId);
            Assert.NotNull(m);
            var owner = new MembershipContext(m!.UserId, m.MembershipId, orgId, m.BranchId,
                await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
            var role = await sp.GetRequiredService<RoleService>().CreateAsync(owner, $"Inv API {suffix} {Guid.NewGuid():N}"[..28], permissions);
            Assert.True(role.IsSuccess, role.Error?.Message ?? role.Error?.Code);
            roleId = role.Value;
            var invited = await sp.GetRequiredService<MembershipService>().InviteAsync(owner, email, [roleId]);
            Assert.True(invited.IsSuccess, invited.Error?.Message ?? invited.Error?.Code);
        }
        var client = _factory.CreateClient();
        var accept = await client.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.True(accept.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created, await accept.Content.ReadAsStringAsync());
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { userOrEmail = user, password = Pw, organizationId = orgId });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("tokens").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<Guid> AcceptedCaseAsync(Guid orgId, Guid userId, string suffix)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var ms = sp.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        var owner = new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var clinic = await sp.GetRequiredService<CrmService>().CreateClinicAsync(owner, $"API Inv Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.Message);
        var item = await sp.GetRequiredService<CatalogService>().CreateItemAsync(owner, $"CR-{suffix}", "Crown", "Crown", "unit", 150m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.Message);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(owner, clinic.Value, null, $"API-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null, [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.Message);
        Assert.True((await cases.SubmitAsync(owner, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(owner, created.Value.CaseId)).IsSuccess);
        var task = await sp.GetRequiredService<ProductionService>().CreateTaskAsync(owner, created.Value.CaseId,
            new TaskInput("API crown task", null, owner.MembershipId, null));
        Assert.True(task.IsSuccess, task.Error?.Message);
        return created.Value.CaseId;
    }

    [Fact]
    public async Task Inventory_ops_routes_require_authentication()
    {
        await TestDatabaseSetup.ResetAsync();
        var anon = _factory.CreateClient();
        var org = Guid.NewGuid();
        var id = Guid.NewGuid();
        var paths = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/settings"),
            (HttpMethod.Put, $"/api/v1/orgs/{org}/inventory-ops/settings"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/warehouses"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/warehouses"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/locations"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/profiles"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/units"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/receipts"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/receipts"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/receipts/{id}"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/batches"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/batches/{id}"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/batches/{id}/open"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/batches/{id}/split"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/quarantines"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/quarantines"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/reservations"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/reservations"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/availability/evaluate"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/transfers"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/transfers"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/adjustments"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/adjustments"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/storage-readings"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/storage-readings"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/storage-deviations"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/recalls"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/recalls"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/traceability/batches/{id}"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/traceability/cases/{id}"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/traceability/export.csv?lotId={id}"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/overview"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/valuation"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/replenishment"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/analytics"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/inventory-ops/reconciliation"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/reconciliation/run"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/inventory-ops/maintenance/scan")
        };
        foreach (var (method, url) in paths)
        {
            using var request = new HttpRequestMessage(method, url);
            using var response = await anon.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Inventory_ops_owner_flow_permissions_validation_and_tenant_isolation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (client, orgId, userId) = await OwnerAsync();
        var settings = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/inventory-ops/settings");
        Assert.Equal("USD", settings.GetProperty("valuationCurrency").GetString());
        var units = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/inventory-ops/units");
        Assert.True(units.GetArrayLength() >= 19);
        var warehouses = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/inventory-ops/warehouses");
        Assert.Contains(warehouses.EnumerateArray(), w => w.GetProperty("code").GetString() == "MAIN");
        var whCreate = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/warehouses",
            new { code = "API-WH", name = "API Warehouse", description = "Test", locationReference = (string?)null, status = "Active", timeZone = "UTC", defaultStoragePolicy = (string?)null, managerMembershipId = (Guid?)null, branchId = (Guid?)null, expectedRowVersion = (string?)null });
        Assert.True(whCreate.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK, await whCreate.Content.ReadAsStringAsync());

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var itemResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory/items", new
        {
            sku = "ZR-API", name = "API Zirconia", description = "API item", category = "Ceramic", unit = "g",
            supplier = (string?)null, reorderThreshold = 5m, manufacturer = "MFG-API", manufacturerProductCode = "ZR-100",
            barcode = (string?)null, trackingMode = "Lot", requiresExpiry = true, requiresInspection = true, itemStatus = "Active"
        });
        Assert.Equal(HttpStatusCode.Created, itemResp.StatusCode);
        var itemId = (await itemResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var locResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory/locations", new { name = "API Shelf" });
        Assert.Equal(HttpStatusCode.Created, locResp.StatusCode);
        var locId = (await locResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("locationId").GetGuid();
        var profileResp = await client.PutAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/items/{itemId}/profile", new
        {
            classification = "StockItem", purchaseUnit = "g", issueUnit = "g", minStock = 5m, maxStock = 500m,
            reorderPoint = 10m, safetyStock = 2m, leadTimeDays = 7, preferredWarehouseId = (Guid?)null,
            preferredLocationId = (Guid?)null, tempMinC = 2m, tempMaxC = 30m, humidityMinPct = (decimal?)null,
            humidityMaxPct = (decimal?)null, lightSensitive = false, moistureProtected = false,
            containerRequirement = (string?)null, specialHandling = (string?)null,
            manufacturerStorageInstructions = "Store dry", storageSourceDocument = "IFU-API",
            returnPolicy = "ReturnToStock", reservationPolicy = "Fefo", openedShelfLifeDays = 30,
            requiresOpenedExpiry = false, isActive = true, notes = (string?)null, expectedRowVersion = (string?)null
        });
        Assert.Equal(HttpStatusCode.OK, profileResp.StatusCode);

        // Expired lot is rejected with 422 validation.
        var expiredResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/receipts", new
        {
            reference = (string?)null, sourceType = "Manual", sourceReference = "PO-EXP", supplierId = (Guid?)null,
            supplierReference = "SUP-EXP", deliveryReference = (string?)null, warehouseId = (Guid?)null,
            locationId = locId, receiptDate = today, notes = "expired check", opKey = (string?)null,
            lines = new[] { new { itemId, variantId = (Guid?)null, quantity = 5m, unit = "g", lotNumber = "LOT-EXP",
                supplierLot = "S-EXP", manufacturerLot = "M-EXP", manufactureDate = (DateOnly?)null,
                expiryDate = today.AddDays(-1), unitCost = 2m, currency = "USD", destinationLocationId = (Guid?)null,
                incomingInspectionRequired = true, notes = (string?)null } }
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, expiredResp.StatusCode);

        var createResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/receipts", new
        {
            reference = (string?)null, sourceType = "Manual", sourceReference = "PO-API-1", supplierId = (Guid?)null,
            supplierReference = "SUP-API-1", deliveryReference = "DEL-API-1", warehouseId = (Guid?)null,
            locationId = locId, receiptDate = today, notes = "API receipt", opKey = "api-receipt-1",
            lines = new[] { new { itemId, variantId = (Guid?)null, quantity = 100m, unit = "g", lotNumber = "LOT-API",
                supplierLot = "SUP-LOT-API", manufacturerLot = "MFG-LOT-API", manufactureDate = today.AddDays(-5),
                expiryDate = today.AddDays(90), unitCost = 2.5m, currency = "USD", destinationLocationId = (Guid?)null,
                incomingInspectionRequired = true, notes = "API line" } }
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var receipt = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        var receiptId = receipt.GetProperty("receiptId").GetGuid();
        var lineId = receipt.GetProperty("lines")[0].GetProperty("lineId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/v1/orgs/{orgId}/inventory-ops/receipts/{receiptId}/submit", null)).StatusCode);
        var receiveResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/receipts/{receiptId}/receive", new { lines = (object?)null });
        Assert.Equal(HttpStatusCode.OK, receiveResp.StatusCode);
        var received = await receiveResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AwaitingInspection", received.GetProperty("status").GetString());
        var lotId = received.GetProperty("lines")[0].GetProperty("lotId").GetGuid();
        var pendingAvail = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/inventory-ops/availability?itemId={itemId}&quantity=10&unit=g&policy=Fefo");
        Assert.False(pendingAvail.GetProperty("canFulfil").GetBoolean());
        var acceptResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/receipts/{receiptId}/lines/{lineId}/accept",
            new { note = "Certificate verified", inspectionReference = "CERT-API-1" });
        Assert.Equal(HttpStatusCode.OK, acceptResp.StatusCode);
        Assert.Equal("Accepted", (await acceptResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        var batchResp = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/inventory-ops/batches/{lotId}");
        Assert.Equal("Accepted", batchResp.GetProperty("status").GetString());
        Assert.Equal("Complete", batchResp.GetProperty("traceabilityStatus").GetString());

        var caseId = await AcceptedCaseAsync(orgId, userId, Guid.NewGuid().ToString("N")[..6]);
        Guid taskId;
        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ms = sp.GetRequiredService<IMembershipStore>();
            var m = await ms.FindActiveAsync(userId, orgId);
            var owner = new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
                await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
            var task = await sp.GetRequiredService<ProductionService>().CreateTaskAsync(owner, caseId, new TaskInput("API issue task", null, owner.MembershipId, null));
            Assert.True(task.IsSuccess);
            taskId = task.Value.TaskId;
        }
        var resResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/reservations", new
        {
            reference = "RES-API-1", itemId, quantity = 10m, unit = "g", caseId, taskId, warehouseId = (Guid?)null,
            requiredAtUtc = (DateTimeOffset?)null, policy = "Fefo", specificLotId = (Guid?)null, specificReason = (string?)null,
            note = "API reservation", opKey = "res-api-1", allocateNow = true
        });
        Assert.Equal(HttpStatusCode.Created, resResp.StatusCode);
        var reservation = await resResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Allocated", reservation.GetProperty("status").GetString());
        var allocation = reservation.GetProperty("allocations")[0];
        var reservationRowId = allocation.GetProperty("reservationId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/inventory-ops/reservations/{reservation.GetProperty("reservationRequestId").GetGuid()}")).StatusCode);
        var issueResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-center/issues", new
        {
            itemId, locationId = locId, quantity = 10m, unit = "g", lotId, caseId, taskId,
            reservationId = reservationRowId, reference = "ISSUE-API-1", notes = "API issue", opKey = "issue-api-1"
        });
        Assert.Equal(HttpStatusCode.Created, issueResp.StatusCode);
        var issueId = (await issueResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("issueId").GetGuid();
        var consumeResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-center/issues/{issueId}/consumption",
            new { quantity = 8m, unit = "g", reason = "API consumption 8g", note = "API consumption", opKey = "consume-api-1" });
        Assert.Equal(HttpStatusCode.OK, consumeResp.StatusCode);
        Assert.Equal(8m, (await consumeResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("consumedQuantity").GetDecimal());

        var caseTrace = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/inventory-ops/traceability/cases/{caseId}");
        Assert.Equal("Complete", caseTrace.GetProperty("traceabilityStatus").GetString());
        Assert.Equal("LOT-API", caseTrace.GetProperty("materials")[0].GetProperty("lotNumber").GetString());
        Assert.Equal(8m, caseTrace.GetProperty("materials")[0].GetProperty("consumedQuantity").GetDecimal());
        var batchTrace = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/inventory-ops/traceability/batches/{lotId}");
        Assert.Equal("Complete", batchTrace.GetProperty("traceabilityStatus").GetString());
        Assert.Equal("Confirmed", batchTrace.GetProperty("cases")[0].GetProperty("confidence").GetString());
        var csvResp = await client.GetAsync($"/api/v1/orgs/{orgId}/inventory-ops/traceability/export.csv?lotId={lotId}");
        Assert.Equal(HttpStatusCode.OK, csvResp.StatusCode);
        Assert.Contains("LOT-API", await csvResp.Content.ReadAsStringAsync());

        var valuation = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/inventory-ops/valuation");
        Assert.Equal("Complete", valuation.GetProperty("status").GetString());
        Assert.Equal(225m, valuation.GetProperty("totalValue").GetDecimal());
        var overview = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/inventory-ops/overview");
        Assert.Equal(225m, overview.GetProperty("totalInventoryValue").GetDecimal());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/inventory-ops/replenishment")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/inventory-ops/analytics")).StatusCode);
        var recon = await client.PostAsync($"/api/v1/orgs/{orgId}/inventory-ops/reconciliation/run", null);
        Assert.Equal(HttpStatusCode.OK, recon.StatusCode);
        Assert.Equal("Passed", (await recon.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("overallStatus").GetString());
        var scan = await client.PostAsync($"/api/v1/orgs/{orgId}/inventory-ops/maintenance/scan", null);
        Assert.Equal(HttpStatusCode.OK, scan.StatusCode);

        // Recall lifecycle over HTTP.
        var recallResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/recalls", new
        {
            reference = "RCL-API-1", lotId, actionType = "Recall", sourceType = "Manual", sourceReference = "API-CASE",
            reason = "API recall test", severity = "High", requiredContainment = "Quarantine stock", linkedCapaActionId = (Guid?)null,
            linkedNonconformanceId = (Guid?)null, containImmediately = false
        });
        Assert.Equal(HttpStatusCode.Created, recallResp.StatusCode);
        var recall = await recallResp.Content.ReadFromJsonAsync<JsonElement>();
        var recallId = recall.GetProperty("recallId").GetGuid();
        var impactResp = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/inventory-ops/recalls/{recallId}/impact");
        Assert.Equal("Confirmed", impactResp.GetProperty("confirmedCases")[0].GetProperty("confidence").GetString());
        var containResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/recalls/{recallId}/contain",
            new { note = "Contain API", expectedRowVersion = recall.GetProperty("rowVersion").GetString() });
        Assert.Equal(HttpStatusCode.OK, containResp.StatusCode);
        var contained = await containResp.Content.ReadFromJsonAsync<JsonElement>();
        var reviewedResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/recalls/{recallId}/review",
            new { note = "Reviewed API", expectedRowVersion = contained.GetProperty("rowVersion").GetString() });
        Assert.Equal(HttpStatusCode.OK, reviewedResp.StatusCode);
        var reviewed = await reviewedResp.Content.ReadFromJsonAsync<JsonElement>();
        var closedResp = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/recalls/{recallId}/close",
            new { note = "Closed API", expectedRowVersion = reviewed.GetProperty("rowVersion").GetString() });
        Assert.Equal(HttpStatusCode.OK, closedResp.StatusCode);
        Assert.Equal("Closed", (await closedResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        // Read-only member is scoped by permission; valuation, traceability and export are protected.
        var reader = await InviteAsync(orgId, userId, "read", "inventory.read");
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync($"/api/v1/orgs/{orgId}/inventory-ops/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync($"/api/v1/orgs/{orgId}/inventory-ops/batches/{lotId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync($"/api/v1/orgs/{orgId}/inventory-ops/valuation")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync($"/api/v1/orgs/{orgId}/inventory-ops/traceability/cases/{caseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync($"/api/v1/orgs/{orgId}/inventory-ops/traceability/export.csv?lotId={lotId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/receipts", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync($"/api/v1/orgs/{orgId}/inventory-ops/reservations", new { })).StatusCode);

        // Cross-tenant access is blocked; blind 404 when a foreign id is resolved inside own tenant path.
        var (otherClient, otherOrg, _) = await OwnerAsync("invapiother");
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/v1/orgs/{orgId}/inventory-ops/receipts/{receiptId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.GetAsync($"/api/v1/orgs/{otherOrg}/inventory-ops/receipts/{receiptId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.GetAsync($"/api/v1/orgs/{otherOrg}/inventory-ops/batches/{lotId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/orgs/{orgId}/inventory-ops/receipts/{Guid.NewGuid()}")).StatusCode);
    }
}
