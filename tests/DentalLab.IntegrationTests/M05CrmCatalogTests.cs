// M05 service-level acceptance: CRM lifecycle, catalog retire-not-delete, pricing windows +
// effective-price basis, service-level tenant isolation, audit. Every test starts reset.
// HTTP particle behavior (401/403/404-blind/409/422) is covered in M05ApiTests.

using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M05CrmCatalogTests : IClassFixture<TestDatabase>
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

    private static async Task RunRelayAsync(ServiceProvider root)
    {
        using var scope = root.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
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
    public async Task Clinic_Lifecycle_With_Duplicate_And_Reason_Guards()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "crmowner", "crmowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "CRM Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid clinicId;
        using (var scope = root.CreateScope())
        {
            var crm = scope.ServiceProvider.GetRequiredService<CrmService>();
            var created = await crm.CreateClinicAsync(ctx, "Smile Craft", "Ali", "smile@clinic.test",
                "+1", "Main St", "prefers email", true, "email");
            Assert.True(created.IsSuccess);
            clinicId = created.Value;

            var dup = await crm.CreateClinicAsync(ctx, "Smile Craft", null, null, null, null, null, true, null);
            FailCode(dup, "conflict");
            var badEmail = await crm.CreateClinicAsync(ctx, "Other", null, "not-an-email", null, null, null, true, null);
            FailCode(badEmail, "validation");

            var fetched = await crm.GetClinicAsync(ctx, clinicId);
            Assert.True(fetched.IsSuccess);
            Assert.Equal("Smile Craft", fetched.Value.Name);
            Assert.Equal(0, fetched.Value.DentistCount);

            FailCode(await crm.DeactivateClinicAsync(ctx, clinicId, "  "), "validation");
            Ok(await crm.DeactivateClinicAsync(ctx, clinicId, "contract ended"));
            var inactive = await crm.GetClinicAsync(ctx, clinicId);
            Assert.False(inactive.Value.IsActive);
            // Dentists cannot join a deactivated clinic.
            var dentistBlocked = await crm.CreateDentistAsync(ctx, clinicId, "Dr. X", null, null, null);
            FailCode(dentistBlocked, "validation");
            Ok(await crm.ReactivateClinicAsync(ctx, clinicId));
        }

        await RunRelayAsync(root);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var actions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.ResourceKind == "clinic" && a.TenantId == orgId)
                .Select(a => a.Action).ToListAsync();
            Assert.Contains("clinic.created", actions);
            Assert.Contains("clinic.deactivated", actions);
            Assert.Contains("clinic.reactivated", actions);
        }
    }

    [Fact]
    public async Task Dentist_Roster_Scoped_To_Own_Clinic()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "dentowner", "dentowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Dentist Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        using (var scope = root.CreateScope())
        {
            var crm = scope.ServiceProvider.GetRequiredService<CrmService>();
            var clinic = await crm.CreateClinicAsync(ctx, "Clinic A", null, null, null, null, null, true, null);
            var dentist = await crm.CreateDentistAsync(ctx, clinic.Value, "Dr. Mehra", "mehra@d.test", null, "Prostho");
            Assert.True(dentist.IsSuccess);
            var roster = await crm.ListDentistsAsync(ctx, clinic.Value, false);
            Assert.True(roster.IsSuccess);
            Assert.Single(roster.Value);
            // Foreign clinic id → not found (never a leak).
            FailCode(await crm.ListDentistsAsync(ctx, Guid.NewGuid(), false), "not-found");
            var missing = await crm.CreateDentistAsync(ctx, Guid.NewGuid(), "Dr. Ghost", null, null, null);
            FailCode(missing, "not-found");
        }
    }

    [Fact]
    public async Task CrossOrg_Crm_Reads_Are_NotFound()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "orga5", "orga5@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Org A5");
        var userB = await SignupAsync(root, mail, "orgb5", "orgb5@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Org B5");
        var ctxA = await CtxAsync(root, userA, orgA);
        var ctxB = await CtxAsync(root, userB, orgB);

        Guid clinicId;
        using (var scope = root.CreateScope())
            clinicId = (await scope.ServiceProvider.GetRequiredService<CrmService>()
                .CreateClinicAsync(ctxA, "Secret Clinic", null, null, null, null, null, true, null)).Value;

        using (var scope = root.CreateScope())
        {
            var crm = scope.ServiceProvider.GetRequiredService<CrmService>();
            FailCode(await crm.GetClinicAsync(ctxB, clinicId), "not-found");
            FailCode(await crm.UpdateClinicAsync(ctxB, clinicId, "Hijack", null, null, null, null, null, true, null), "not-found");
            FailCode(await crm.DeactivateClinicAsync(ctxB, clinicId, "evil"), "not-found");
        }
    }

    [Fact]
    public async Task Catalog_Retire_Never_Deletes()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "catowner", "catowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Catalog Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid itemId;
        using (var scope = root.CreateScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
            var created = await catalog.CreateItemAsync(ctx, "zir-crwn", "Zirconia Crown",
                "Crown", "unit", 120.50m, "USD", "Anterior/posterior");
            Assert.True(created.IsSuccess);
            itemId = created.Value;
            // Code is normalized + unique.
            var dup = await catalog.CreateItemAsync(ctx, "ZIR-CRWN", "Copy", "Crown", "unit", 1, "USD", null);
            FailCode(dup, "conflict");

            FailCode(await catalog.RetireItemAsync(ctx, itemId, "x"), "validation");
            Ok(await catalog.RetireItemAsync(ctx, itemId, "replaced by v2"));
            // History intact: row still present, flagged inactive.
            var fetched = await catalog.GetItemAsync(ctx, itemId);
            Assert.True(fetched.IsSuccess);
            Assert.False(fetched.Value.IsActive);
            var activeOnly = await catalog.SearchItemsAsync(ctx, null, null, false, 1, 50);
            Assert.Empty(activeOnly.Value.Items);
            var withInactive = await catalog.SearchItemsAsync(ctx, null, null, true, 1, 50);
            Assert.Single(withInactive.Value.Items);
            Ok(await catalog.ReactivateItemAsync(ctx, itemId));
        }

        await RunRelayAsync(root);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            Assert.True(await db.AuditEvents.IgnoreQueryFilters().AnyAsync(
                a => a.Action == "catalog.item.retired" && a.TenantId == orgId));
        }
    }

    [Fact]
    public async Task Pricing_Windows_Overlap_And_Effective_Price_Basis()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "priceowner", "priceowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Pricing Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var catalog = sp.GetRequiredService<CatalogService>();
            var pricing = sp.GetRequiredService<PricingService>();
            var crm = sp.GetRequiredService<CrmService>();

            var item = (await catalog.CreateItemAsync(ctx, "EMAX-VEN", "E.max Veneer",
                "Veneer", "unit", 200m, "USD", null)).Value;
            var clinic = (await crm.CreateClinicAsync(ctx, "Shade Clinic", null, null, null, null, null, true, null)).Value;

            // No list yet → base price with basis.
            var basePrice = await pricing.GetEffectivePriceAsync(ctx, item, clinic,
                new DateOnly(2026, 3, 15));
            Assert.True(basePrice.IsSuccess);
            Assert.Equal(200m, basePrice.Value.UnitPrice);
            Assert.Equal("base price", basePrice.Value.Basis);
            Assert.False(basePrice.Value.FromOverride);

            var list = (await pricing.CreateListAsync(ctx, "2026 Standard", "USD",
                new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31))).Value;
            var overlap = await pricing.CreateListAsync(ctx, "Overlap", "USD",
                new DateOnly(2026, 6, 1), new DateOnly(2027, 1, 31));
            FailCode(overlap, "conflict");
            var badWindow = await pricing.CreateListAsync(ctx, "Bad", "USD",
                new DateOnly(2027, 5, 1), new DateOnly(2027, 1, 1));
            FailCode(badWindow, "validation");

            Ok(await pricing.SetListPriceAsync(ctx, list, item, 180m));
            var listed = await pricing.GetEffectivePriceAsync(ctx, item, clinic, new DateOnly(2026, 3, 15));
            Assert.Equal(180m, listed.Value.UnitPrice);
            Assert.StartsWith("list ", listed.Value.Basis);

            Ok(await pricing.SetClinicOverrideAsync(ctx, clinic, item, 160m, "volume deal"));
            var over = await pricing.GetEffectivePriceAsync(ctx, item, clinic, new DateOnly(2026, 3, 15));
            Assert.Equal(160m, over.Value.UnitPrice);
            Assert.True(over.Value.FromOverride);

            // Outside the window → base price again (no silent leakage across periods).
            var outside = await pricing.GetEffectivePriceAsync(ctx, item, null, new DateOnly(2027, 6, 1));
            Assert.Equal(200m, outside.Value.UnitPrice);

            // Currency mismatch is rejected at set time.
            var eurItem = (await catalog.CreateItemAsync(ctx, "EUR-ITEM", "Euro thing",
                "Misc", "unit", 10m, "EUR", null)).Value;
            FailCode(await pricing.SetListPriceAsync(ctx, list, eurItem, 9m), "validation");
        }
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Crm_Writes()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "suspowner", "suspowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Suspended Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var org = await db.Organizations.IgnoreQueryFilters().SingleAsync(o => o.OrgId == orgId);
            org.Status = OrgStatus.Suspended;
            await db.SaveChangesAsync();
        }

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var crm = sp.GetRequiredService<CrmService>();
            var catalog = sp.GetRequiredService<CatalogService>();
            var pricing = sp.GetRequiredService<PricingService>();
            FailCode(await crm.CreateClinicAsync(ctx, "Blocked", null, null, null, null, null, true, null), "forbidden");
            FailCode(await catalog.CreateItemAsync(ctx, "X", "Blocked", "Crown", "unit", 1, "USD", null), "forbidden");
            FailCode(await pricing.CreateListAsync(ctx, "Blocked", "USD",
                new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1)), "forbidden");
            // Reads still work on suspended orgs.
            Assert.True((await crm.SearchClinicsAsync(ctx, null, true, 1, 10)).IsSuccess);
        }
    }

    [Fact]
    public async Task Clinic_Intelligence_Aggregates_Real_Records_With_Permission_Gates()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "relowner", "relowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Rel Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        Guid clinicId, itemId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var clinic = await sp.GetRequiredService<CrmService>().CreateClinicAsync(
                ctx, "Rel Clinic", null, null, null, null, null, true, null);
            Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
            clinicId = clinic.Value;
            var item = await sp.GetRequiredService<CatalogService>().CreateItemAsync(
                ctx, "REL-1", "Rel Crown", "Crown", "unit", 100m, "USD", null);
            Assert.True(item.IsSuccess, item.Error?.ToString());
            itemId = item.Value;
        }

        async Task<Guid> AcceptedCaseAsync(string patient)
        {
            using var scope = root.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Cases.CaseService>();
            var created = await svc.CreateAsync(ctx, clinicId, null, patient, "Normal",
                today.AddDays(7), null,
                [new DentalLab.Application.Cases.CaseLineInput(itemId, "11", "A2", "Zirconia", 1, null)]);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            Assert.True((await svc.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
            Assert.True((await svc.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
            return created.Value.CaseId;
        }
        async Task CompleteCaseAsync(Guid caseId)
        {
            using var scope = root.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Cases.CaseService>();
            Assert.True((await svc.CompleteAsync(ctx, caseId)).IsSuccess);
        }
        static T Need<T>(DentalLab.Domain.Common.Result<T> r)
        {
            Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
            return r.Value!;
        }
        // Open accepted case + completed case with on-time delivery and 5-star feedback.
        var openId = await AcceptedCaseAsync("REL-PAT-1");
        var doneId = await AcceptedCaseAsync("REL-PAT-2");
        await CompleteCaseAsync(doneId);
        await QualityReleaseFixture.SeedApprovedAsync(root, ctx.OrgId, doneId);
        Guid doneShipment;
        using (var scope = root.CreateScope())
        {
            var ship = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Dispatch.ShipmentService>();
            var draft = Need(await ship.CreateDraftAsync(ctx, doneId));
            Need(await ship.MarkReadyAsync(ctx, draft.ShipmentId));
            Need(await ship.HandOverAsync(ctx, draft.ShipmentId, "Pickup", null));
            Need(await ship.DeliverAsync(ctx, draft.ShipmentId, "Front Desk", null));
            doneShipment = draft.ShipmentId;
        }
        using (var scope = root.CreateScope())
        {
            var fb = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Feedback.FeedbackService>();
            Need(await fb.SubmitAsync(ctx, doneId, doneShipment, 5, "Perfect fit"));
            Need(await fb.SubmitAsync(ctx, openId, null, 2, "Shade slightly off"));
        }

        // Overdue open case: due today at intake (past dues rejected), then time passes.
        var lateId = await AcceptedCaseAsync("REL-PAT-3");
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var kase = await db.Cases.IgnoreQueryFilters().SingleAsync(c => c.CaseId == lateId);
            kase.DueDate = today.AddDays(-3);
            await db.SaveChangesAsync();
        }

        // Failed delivery on another completed case.
        var failId = await AcceptedCaseAsync("REL-PAT-4");
        await CompleteCaseAsync(failId);
        await QualityReleaseFixture.SeedApprovedAsync(root, ctx.OrgId, failId);
        using (var scope = root.CreateScope())
        {
            var ship = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Dispatch.ShipmentService>();
            var draft = Need(await ship.CreateDraftAsync(ctx, failId));
            Need(await ship.MarkReadyAsync(ctx, draft.ShipmentId));
            Need(await ship.HandOverAsync(ctx, draft.ShipmentId, "CourierManual", null));
            Need(await ship.FailAsync(ctx, draft.ShipmentId, "Nobody answered the door"));
        }

        // Overdue balance: issued invoice due -5d, 100 owed.
        using (var scope = root.CreateScope())
        {
            var fin = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Finance.FinanceService>();
            var invoice = Need(await fin.CreateInvoiceAsync(ctx, doneId, today.AddDays(-5), 0m));
            Need(await fin.IssueInvoiceAsync(ctx, invoice.Details.InvoiceId));
        }

        ClinicIntelligence Intel(MembershipContext c)
        {
            using var scope = root.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<ClinicRelationshipService>();
            var outcome = svc.IntelligenceAsync(c, clinicId).GetAwaiter().GetResult();
            Assert.True(outcome.IsSuccess, outcome.Error?.ToString() ?? outcome.Error?.Code);
            return outcome.Value!;
        }

        var intel = Intel(ctx);
        Assert.Equal(4, intel.Cases.Total);
        Assert.Equal(2, intel.Cases.Open);
        Assert.Equal(2, intel.Cases.Completed);
        Assert.Equal(1, intel.Cases.OverdueOpen);
        Assert.NotNull(intel.Deliveries);
        Assert.Equal(1, intel.Deliveries!.Delivered);
        Assert.Equal(1, intel.Deliveries.OnTime);
        Assert.Equal(1, intel.Deliveries.Failed);
        Assert.Equal(2, intel.Feedback.Count);
        Assert.Equal(3.5, intel.Feedback.AverageScore);
        Assert.Equal(1, intel.Feedback.UnhappyCount);
        Assert.NotNull(intel.Financial);
        var balance = Assert.Single(intel.Financial!);
        Assert.Equal("USD", balance.Currency);
        Assert.Equal(100m, balance.Outstanding);
        Assert.Equal(100m, balance.Overdue);
        Assert.Equal(4, intel.Warnings.Count);
        Assert.Contains(intel.Warnings, w => w.Key == "overdue-cases" && w.Count == 1);
        Assert.Contains(intel.Warnings, w => w.Key == "failed-deliveries" && w.Count == 1);
        Assert.Contains(intel.Warnings, w => w.Key == "unhappy-feedback" && w.Count == 1);
        Assert.Contains(intel.Warnings, w => w.Key == "overdue-balance" && w.Count == 1);
        Assert.Equal(4, intel.RecentCases.Count);
        Assert.Equal(2, intel.RecentFeedback.Count);
        Assert.False(intel.Truncated);

        // Permission gates: no cases.read → forbidden; no shipping/finance → sections absent.
        var noCases = ctx with { IsOwner = false, Permissions = ["crm.read", "users.read"] };
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ClinicRelationshipService>();
            var denied = svc.IntelligenceAsync(noCases, clinicId).GetAwaiter().GetResult();
            Assert.True(denied.IsFailure);
            Assert.Equal("forbidden", denied.Error!.Code);
        }
        var limited = ctx with { IsOwner = false, Permissions = ["crm.read", "cases.read"] };
        var gated = Intel(limited);
        Assert.Null(gated.Deliveries);
        Assert.Null(gated.Financial);
        Assert.Equal(2, gated.Warnings.Count);

        // Cross-org blindness.
        var userB = await SignupAsync(root, mail, "relownerb", "relownerb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Rel Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ClinicRelationshipService>();
            var blind = svc.IntelligenceAsync(ctxB, clinicId).GetAwaiter().GetResult();
            Assert.True(blind.IsFailure);
            Assert.Equal("not-found", blind.Error!.Code);
        }
    }
}
