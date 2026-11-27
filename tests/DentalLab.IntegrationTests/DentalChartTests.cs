// Dental chart acceptance: the FDI projection is derived from persisted case lines.
// Proves: 52-tooth catalog (32 permanent + 20 deciduous) · lines map to the right tooth with real
// catalog data · deciduous and unmapped codes are handled honestly · tenant isolation · permission.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Files;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class DentalChartTests : IClassFixture<TestDatabase>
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
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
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

    private static async Task<Guid> CreateCaseAsync(
        ServiceProvider root, MembershipContext ctx, string suffix, params (string Tooth, string Shade)[] lines)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Chart Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
            .CreateItemAsync(ctx, $"CHT-{suffix}", "Zirconia Crown", "Crown", "unit", 120m, "USD", null);
        var inputs = lines.Length == 0
            ? new[] { new CaseLineInput(item.Value, "11", "A2", null, 1, null) }
            : lines.Select(l => new CaseLineInput(item.Value, l.Tooth, l.Shade, null, 1, null)).ToArray();
        var created = await sp.GetRequiredService<CaseService>()
            .CreateAsync(ctx, clinic.Value, null, "P-1", "Normal", null, null, inputs);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return created.Value.CaseId;
    }

    [Fact]
    public async Task Catalog_Has_All_Fdi_Teeth()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ch1", "ch1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Chart Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "a");

        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<CaseChartService>().GetAsync(ctx, caseId);
        Assert.True(result.IsSuccess, result.Error?.ToString());

        var chart = result.Value;
        Assert.Equal("FDI", chart.NumberingSystem);
        Assert.Equal(52, chart.Teeth.Count);
        Assert.Equal(32, chart.PermanentToothCount);
        Assert.Equal(20, chart.DeciduousToothCount);
        Assert.Equal(20, chart.Teeth.Count(t => t.Dentition == "deciduous"));

        // Quadrant/arch/position are correct for representative teeth.
        var t11 = chart.Teeth.Single(t => t.Code == "11");
        Assert.Equal("maxilla", t11.Arch);
        Assert.Equal(1, t11.Quadrant);
        Assert.Equal("incisor", t11.Kind);
        Assert.Equal("8", t11.Universal);
        Assert.Equal("1┘", t11.Palmer);
        var t36 = chart.Teeth.Single(t => t.Code == "36");
        Assert.Equal("mandible", t36.Arch);
        Assert.Equal("molar", t36.Kind);
        Assert.Equal("19", t36.Universal);
        Assert.Equal("┌6", t36.Palmer);
        var t85 = chart.Teeth.Single(t => t.Code == "85");
        Assert.Equal("deciduous", t85.Dentition);
        Assert.Equal("mandible", t85.Arch);
        Assert.Equal("T", t85.Universal);
        Assert.Equal("E┐", t85.Palmer);
        Assert.Empty(chart.Assets);
    }

    [Fact]
    public async Task Lines_Map_To_Their_Tooth_With_Catalog_Data()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ch2", "ch2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Chart Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "b", ("11", "A2"), ("21", "A3"), ("36", "B1"));

        using var scope = root.CreateScope();
        var chart = (await scope.ServiceProvider.GetRequiredService<CaseChartService>().GetAsync(ctx, caseId)).Value;

        Assert.Equal(3, chart.LineCount);
        Assert.Equal(3, chart.TeethWithLines);
        var tooth11 = chart.Teeth.Single(t => t.Code == "11");
        var line = Assert.Single(tooth11.Lines);
        Assert.StartsWith("CHT-", line.CatalogCode);
        Assert.Equal("Zirconia Crown", line.CatalogName);
        Assert.Equal("A2", line.Shade);
        Assert.Equal(1, line.Quantity);
        Assert.Equal("Active", line.Status);

        // Teeth without lines are empty, not "healthy" or fabricated.
        Assert.Empty(chart.Teeth.Single(t => t.Code == "12").Lines);
        Assert.False(chart.Teeth.Single(t => t.Code == "12").HasLines);
    }

    [Fact]
    public async Task Deciduous_And_Unmapped_Codes_Are_Reported_Honestly()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ch3", "ch3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Chart Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "c", ("51", "A2"));

        // A legacy/imported line whose tooth code is outside the FDI catalog must not disappear.
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var lineStore = sp.GetRequiredService<ICaseLineStore>();
            var line = (await lineStore.ListByCaseAsync(orgId, caseId)).Single();
            line.Tooth = "XX";
            await lineStore.UpdateAsync(line);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using var scope2 = root.CreateScope();
        var chart = (await scope2.ServiceProvider.GetRequiredService<CaseChartService>().GetAsync(ctx, caseId)).Value;
        Assert.Single(chart.UnmappedLines);
        Assert.Equal(0, chart.TeethWithLines);
    }

    [Fact]
    public async Task Chart_Reports_Line_Metadata_And_Case_Level_Assets_Honestly()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "chm", "chm@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Chart Lab Metadata");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "m", ("11", "A2"));
        var groupId = Guid.NewGuid();
        Guid assetId;

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var store = sp.GetRequiredService<ICaseLineStore>();
            var line = (await store.ListByCaseAsync(orgId, caseId)).Single();
            line.Notes = "Margin verified on die.";
            line.ProsthesisGroupId = groupId;
            line.UnitRole = "abutment";
            await store.UpdateAsync(line);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

            var files = sp.GetRequiredService<DigitalAssetService>();
            var stl = System.Text.Encoding.ASCII.GetBytes(
                "solid upper\nfacet normal 0 0 1\nouter loop\nvertex 0 0 0\nvertex 1 0 0\nvertex 0 1 0\nendloop\nendfacet\nendsolid upper\n");
            using var stream = new MemoryStream(stl);
            var uploaded = await files.UploadAsync(
                ctx, "upper.stl", "model/stl", stream.Length, stream, caseId);
            Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
            assetId = uploaded.Value.AssetId;
            var role = await files.SetLinkRoleAsync(ctx, caseId, assetId, AssetScanRole.UpperArch);
            Assert.True(role.IsSuccess, role.Error?.ToString());
        }

        using (var scope = root.CreateScope())
        {
            var chart = (await scope.ServiceProvider.GetRequiredService<CaseChartService>()
                .GetAsync(ctx, caseId)).Value;

            var line = Assert.Single(chart.Teeth.Single(t => t.Code == "11").Lines);
            Assert.Equal("Crown", line.CatalogCategory);
            Assert.True(line.CatalogIsActive);
            Assert.Equal("Margin verified on die.", line.Notes);
            Assert.Equal(groupId, line.ProsthesisGroupId);
            Assert.Equal("abutment", line.UnitRole);

            // A file belongs to the whole case; the chart never attributes it to a tooth.
            var asset = Assert.Single(chart.Assets);
            Assert.Equal(assetId, asset.AssetId);
            Assert.Equal("upper.stl", asset.FileName);
            Assert.Equal(AssetScanRole.UpperArch, asset.Role);
            Assert.Equal(1, asset.Version);
            Assert.Single(chart.Teeth.Single(t => t.Code == "11").Lines);
        }
    }

    [Fact]
    public async Task Add_Line_Persists_And_Updates_The_Chart()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ch4", "ch4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Chart Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "e", ("11", "A2"));

        Guid itemId;
        using (var scope = root.CreateScope())
        {
            itemId = (await scope.ServiceProvider.GetRequiredService<ICaseLineStore>()
                .ListByCaseAsync(orgId, caseId)).Single().CatalogItemId;

            var added = await scope.ServiceProvider.GetRequiredService<CaseService>()
                .AddLineAsync(ctx, caseId, new CaseLineInput(itemId, "21", "A3", "Zirconia", 1, "added from chart"));
            Assert.True(added.IsSuccess, added.Error?.ToString());
            Assert.Equal("21", added.Value.Tooth);
        }

        using (var scope = root.CreateScope())
        {
            var chart = (await scope.ServiceProvider.GetRequiredService<CaseChartService>().GetAsync(ctx, caseId)).Value;
            Assert.Equal(2, chart.ActiveLines);
            Assert.Equal(2, chart.TeethWithLines);
            Assert.Equal("Draft", chart.CaseStatus);
            Assert.True(chart.CanAddItems);
            var tooth21 = chart.Teeth.Single(t => t.Code == "21");
            Assert.Equal("A3", Assert.Single(tooth21.Lines).Shade);
        }

        // Adding items is a write action: a read-only membership sees the chart but no add affordance.
        using (var scope = root.CreateScope())
        {
            var readOnlyCtx = ctx with { IsOwner = false, Permissions = ["cases.read"] };
            var chart = (await scope.ServiceProvider.GetRequiredService<CaseChartService>()
                .GetAsync(readOnlyCtx, caseId)).Value;
            Assert.False(chart.CanAddItems);
        }
    }

    [Fact]
    public async Task Duplicate_Tooth_And_Item_Is_A_Conflict()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ch5", "ch5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Chart Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "f", ("11", "A2"));

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var itemId = (await sp.GetRequiredService<ICaseLineStore>().ListByCaseAsync(orgId, caseId)).Single().CatalogItemId;
        var duplicate = await sp.GetRequiredService<CaseService>()
            .AddLineAsync(ctx, caseId, new CaseLineInput(itemId, "11", "A3", null, 1, null));

        Assert.True(duplicate.IsFailure);
        Assert.Equal("conflict", duplicate.Error!.Code);
    }

    [Fact]
    public async Task Non_Draft_Case_Rejects_New_Lines()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ch6", "ch6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Chart Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "g", ("11", "A2"));

        using (var scope = root.CreateScope())
        {
            var submitted = await scope.ServiceProvider.GetRequiredService<CaseService>().SubmitAsync(ctx, caseId);
            Assert.True(submitted.IsSuccess, submitted.Error?.ToString());
        }

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var itemId = (await sp.GetRequiredService<ICaseLineStore>().ListByCaseAsync(orgId, caseId)).Single().CatalogItemId;
            var rejected = await sp.GetRequiredService<CaseService>()
                .AddLineAsync(ctx, caseId, new CaseLineInput(itemId, "12", "A2", null, 1, null));
            Assert.True(rejected.IsFailure);
            Assert.Equal("conflict", rejected.Error!.Code);
        }
    }

    [Fact]
    public async Task Parallel_Duplicate_Race_Yields_One_Line_And_Conflict()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ch7", "ch7@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Chart Lab 7");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "h", ("11", "A2"));

        Guid itemId;
        using (var scope = root.CreateScope())
        {
            itemId = (await scope.ServiceProvider.GetRequiredService<ICaseLineStore>()
                .ListByCaseAsync(orgId, caseId)).Single().CatalogItemId;
        }

        // N parallel attempts at the same tooth + item: the filtered unique index decides the
        // winner at the database, every loser surfaces the same 409 as the sequential pre-check.
        async Task<string> Attempt()
        {
            using var scope = root.CreateScope();
            var outcome = await scope.ServiceProvider.GetRequiredService<CaseService>()
                .AddLineAsync(ctx, caseId, new CaseLineInput(itemId, "12", "A2", null, 1, null));
            return outcome.IsSuccess ? "ok" : outcome.Error!.Code;
        }
        var results = await Task.WhenAll(Enumerable.Range(1, 6).Select(_ => Attempt()));
        Assert.Equal(1, results.Count(r => r == "ok"));
        Assert.All(results.Where(r => r != "ok"), code => Assert.Equal("conflict", code));

        using (var scope = root.CreateScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<ICaseLineStore>()
                .ListByCaseAsync(orgId, caseId);
            Assert.Equal(2, stored.Count); // the original 11 + exactly one 12
            Assert.Single(stored, l => l.Tooth == "12" && l.Status == DentalLab.Domain.Cases.CaseLineStatus.Active);
        }
    }

    [Fact]
    public async Task Queue_Filters_By_Assignee_And_Due_Date()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "q1", "q1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Queue Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid mine, unassigned, overdue;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var crm = sp.GetRequiredService<CrmService>();
            var catalog = sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>();
            var cases = sp.GetRequiredService<CaseService>();
            var clinic = await crm.CreateClinicAsync(ctx, "Queue Clinic", null, null, null, null, null, true, null);
            var item = await catalog.CreateItemAsync(ctx, "Q-1", "Crown", "Crown", "unit", 10m, "USD", null);
            async Task<Guid> Make(string patient, DateOnly? due)
            {
                var created = await cases.CreateAsync(ctx, clinic.Value, null, patient, "Normal", due, null,
                    [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
                Assert.True(created.IsSuccess, created.Error?.ToString());
                return created.Value.CaseId;
            }
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            mine = await Make("Q-MINE", today.AddDays(2));
            unassigned = await Make("Q-FREE", today.AddDays(2));
            overdue = await Make("Q-DUE", today.AddDays(9));

            var assigned = await cases.AssignAsync(ctx, mine, ctx.MembershipId);
            Assert.True(assigned.IsSuccess, assigned.Error?.ToString());

            // Backdate one case past due (intake forbids past dues at create).
            var store = sp.GetRequiredService<ICaseStore>();
            var late = await store.GetAsync(overdue);
            Assert.NotNull(late);
            late!.DueDate = today.AddDays(-2);
            late.CreatedAtUtc = DateTimeOffset.UtcNow.AddDays(-9);
            await store.UpdateAsync(late);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using var verify = root.CreateScope();
        var svc = verify.ServiceProvider.GetRequiredService<CaseService>();

        var mineOnly = await svc.SearchAsync(ctx, null, null, null, null, true, "due", 1, 50, "me", null);
        Assert.True(mineOnly.IsSuccess);
        Assert.Single(mineOnly.Value.Items);
        Assert.Equal(mine, mineOnly.Value.Items.Single().CaseId);

        var free = await svc.SearchAsync(ctx, null, null, null, null, true, "due", 1, 50, "unassigned", null);
        Assert.True(free.IsSuccess);
        Assert.Equal(2, free.Value.Total);
        Assert.DoesNotContain(free.Value.Items, c => c.CaseId == mine);

        var lateOnly = await svc.SearchAsync(ctx, null, null, null, null, true, "due", 1, 50, null, "overdue");
        Assert.True(lateOnly.IsSuccess);
        Assert.Single(lateOnly.Value.Items);
        Assert.Equal(overdue, lateOnly.Value.Items.Single().CaseId);

        var todayCases = await svc.SearchAsync(ctx, null, null, null, null, true, "due", 1, 50, null, "today");
        Assert.True(todayCases.IsSuccess);
        Assert.Empty(todayCases.Value.Items);

        // Foreign membership filters to nothing; garbage is a validation error.
        var foreign = await svc.SearchAsync(ctx, null, null, null, null, true, "due", 1, 50, Guid.NewGuid().ToString(), null);
        Assert.True(foreign.IsSuccess);
        Assert.Equal(0, foreign.Value.Total);
        var bad = await svc.SearchAsync(ctx, null, null, null, null, true, "due", 1, 50, null, "someday");
        Assert.True(bad.IsFailure);
    }

    [Fact]
    public async Task Notes_Append_List_Validate_And_Isolate()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "nt1", "nt1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Notes Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "n1");

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var added = await svc.AddNoteAsync(ctx, caseId, "Crown seated, margins verified under loupe.");
            Assert.True(added.IsSuccess, added.Error?.ToString());
            Assert.Equal(ctx.MembershipId, added.Value.AuthorMembershipId);

            var empty = await svc.AddNoteAsync(ctx, caseId, "   ");
            Assert.True(empty.IsFailure);
            Assert.Equal("validation", empty.Error!.Code);

            var oversize = await svc.AddNoteAsync(ctx, caseId, new string('x', 2001));
            Assert.True(oversize.IsFailure);
            Assert.Equal("validation", oversize.Error!.Code);
        }

        using (var scope = root.CreateScope())
        {
            var listed = await scope.ServiceProvider.GetRequiredService<CaseService>().ListNotesAsync(ctx, caseId);
            Assert.True(listed.IsSuccess);
            var note = Assert.Single(listed.Value);
            Assert.Equal("Crown seated, margins verified under loupe.", note.Body);
        }

        // Another org sees a blind 404 on both list and add.
        var userB = await SignupAsync(root, mail, "ntb", "ntb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Notes Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            Assert.Equal("not-found", (await svc.ListNotesAsync(ctxB, caseId)).Error!.Code);
            Assert.Equal("not-found", (await svc.AddNoteAsync(ctxB, caseId, "snoop")).Error!.Code);
        }
    }

    [Fact]
    public async Task Timeline_Kinds_Replies_And_Attachments()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "tl1", "tl1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Timeline Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "t1");

        // Plain old clients post Messages (explicit and defaulted).
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var msg = await svc.AddNoteAsync(ctx, caseId, "Coping milled, fits die.", "Message", null, null);
            Assert.True(msg.IsSuccess, msg.Error?.ToString());
            Assert.Equal("Message", msg.Value.Kind);
            var def = await svc.AddNoteAsync(ctx, caseId, "Shade tab sent with case.");
            Assert.True(def.IsSuccess, def.Error?.ToString());
            Assert.Equal("Message", def.Value.Kind);

            var decision = await svc.AddNoteAsync(ctx, caseId, "Approved distal margin design.", "Decision", null, null);
            Assert.True(decision.IsSuccess, decision.Error?.ToString());
            var approval = await svc.AddNoteAsync(ctx, caseId, "Dentist approved final shade A2.", "Approval", null, null);
            Assert.True(approval.IsSuccess, approval.Error?.ToString());

            var badKind = await svc.AddNoteAsync(ctx, caseId, "Nope.", "Pinned", null, null);
            Assert.True(badKind.IsFailure);
            Assert.Equal("validation", badKind.Error!.Code);

            // Threaded follow-up on the decision.
            var reply = await svc.AddNoteAsync(ctx, caseId, "Margin closed and repolished.", "Message", decision.Value.CaseNoteId, null);
            Assert.True(reply.IsSuccess, reply.Error?.ToString());
            Assert.Equal(decision.Value.CaseNoteId, reply.Value.ReplyToNoteId);

            // Reply targets must live in the same case (blind otherwise).
            var otherCase = await CreateCaseAsync(root, ctx, "t1b");
            var crossReply = await svc.AddNoteAsync(ctx, otherCase, "Wrong thread.", "Message", decision.Value.CaseNoteId, null);
            Assert.True(crossReply.IsFailure);
            Assert.Equal("not-found", crossReply.Error!.Code);
            var ghostReply = await svc.AddNoteAsync(ctx, caseId, "Ghost thread.", "Message", Guid.NewGuid(), null);
            Assert.True(ghostReply.IsFailure);
            Assert.Equal("not-found", ghostReply.Error!.Code);
        }

        // File references must be assets already linked to this case.
        Guid linkedId, looseId;
        using (var scope = root.CreateScope())
        {
            var files = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            using var a = new System.IO.MemoryStream(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
            var linked = await files.UploadAsync(ctx, "margin.png", "image/png", 8, a, caseId);
            Assert.True(linked.IsSuccess, linked.Error?.ToString());
            linkedId = linked.Value.AssetId;
            using var b = new System.IO.MemoryStream(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
            var loose = await files.UploadAsync(ctx, "loose.png", "image/png", 8, b, null);
            Assert.True(loose.IsSuccess, loose.Error?.ToString());
            looseId = loose.Value.AssetId;
        }
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var withFile = await svc.AddNoteAsync(ctx, caseId, "See margin photo.", "Message", null, linkedId);
            Assert.True(withFile.IsSuccess, withFile.Error?.ToString());
            Assert.Equal(linkedId, withFile.Value.AttachmentAssetId);

            var unlinked = await svc.AddNoteAsync(ctx, caseId, "Wrong file.", "Message", null, looseId);
            Assert.True(unlinked.IsFailure);
            Assert.Equal("validation", unlinked.Error!.Code);
            var ghostFile = await svc.AddNoteAsync(ctx, caseId, "Ghost file.", "Message", null, Guid.NewGuid());
            Assert.True(ghostFile.IsFailure);
            Assert.Equal("not-found", ghostFile.Error!.Code);
        }

        // List carries kinds, threads, and attachments in timeline order.
        using (var scope = root.CreateScope())
        {
            var listed = await scope.ServiceProvider.GetRequiredService<CaseService>().ListNotesAsync(ctx, caseId);
            Assert.True(listed.IsSuccess);
            Assert.Equal(6, listed.Value.Count);
            Assert.Contains(listed.Value, n => n.Kind == "Decision");
            Assert.Contains(listed.Value, n => n.Kind == "Approval");
            Assert.Contains(listed.Value, n => n.ReplyToNoteId.HasValue && n.AttachmentAssetId == null);
            Assert.Contains(listed.Value, n => n.AttachmentAssetId == linkedId);
        }
    }

    [Fact]
    public async Task Foreign_Case_Is_A_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "cha", "cha@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Chart Lab A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var caseA = await CreateCaseAsync(root, ctxA, "d");

        var userB = await SignupAsync(root, mail, "chb", "chb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Chart Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);

        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<CaseChartService>().GetAsync(ctxB, caseA);
        Assert.True(result.IsFailure);
        Assert.Equal("not-found", result.Error!.Code);
    }
}
