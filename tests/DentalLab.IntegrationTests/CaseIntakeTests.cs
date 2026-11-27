// MP22: intake review over the existing Submitted Case lifecycle. Isolated
// Test DB; synthetic plain-text prescriptions only (no OCR/LLM claimed).

using System.Text;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Intake;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Intake;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CaseIntakeTests : IClassFixture<TestDatabase>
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
        Assert.True(created.IsSuccess, created.Error?.ToString());
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess, result.Error?.ToString());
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

    private sealed record Seed(
        MembershipContext Ctx, Guid ClinicId, Guid CaseId, string CaseNumber,
        Guid ItemId, Guid AssetId, Guid OtherAssetId);

    private static async Task<Seed> SeedAsync(
        ServiceProvider root, MembershipContext ctx, string tag,
        string? text = null, bool withPdf = false, bool duplicate = false)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Intake Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"IT-{tag}", "Zirconia Crown", "Crown", "unit", 10m, "USD", null);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"P-{tag}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)), "Structured note",
            [new CaseLineInput(item.Value, "16", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        var detail = await cases.GetAsync(ctx, created.Value.CaseId);

        if (duplicate)
        {
            var dup = await cases.CreateAsync(ctx, clinic.Value, null, $"P-{tag}", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(12)), null,
                [new CaseLineInput(item.Value, "21", "A2", "Zirconia", 1, null)]);
            Assert.True(dup.IsSuccess, dup.Error?.ToString());
            Assert.True((await cases.SubmitAsync(ctx, dup.Value.CaseId)).IsSuccess);
        }

        var files = sp.GetRequiredService<DigitalAssetService>();
        async Task<Guid> Upload(string name, string type, byte[] bytes) =>
            (await files.UploadAsync(ctx, name, type, bytes.Length, new MemoryStream(bytes),
                created.Value.CaseId)).Value.AssetId;

        var assetId = await Upload("prescription.txt", "text/plain",
            Encoding.UTF8.GetBytes(text ?? "patient_ref: P-REF-TXT\npriority: Rush\n"));
        var otherId = withPdf
            ? await Upload("scan.pdf", "application/pdf", Encoding.ASCII.GetBytes("%PDF-1.4\n%%EOF"))
            : Guid.Empty;
        return new Seed(ctx, clinic.Value, created.Value.CaseId, detail.Value.CaseNumber,
            item.Value, assetId, otherId);
    }

    private static IntakeReviewService Review(ServiceProvider root) =>
        root.CreateScope().ServiceProvider.GetRequiredService<IntakeReviewService>();

    [Fact]
    public async Task Analyze_Extracts_Text_And_Detects_Form_Document_Conflict()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it1", "it1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        // Structured priority Normal; doc 1 says Rush, doc 2 says Normal -> conflict.
        var seed = await SeedAsync(root, ctx, "A",
            text: "patient_ref: P-A\npriority: Rush\ndue_date: 2026-12-01\nnotes: Handle carefully\nunknown_code: ZX-9\n");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var files = sp.GetRequiredService<DigitalAssetService>();
        using (var stream = new MemoryStream(Encoding.UTF8.GetBytes("priority: Normal\n")))
        {
            var second = await files.UploadAsync(ctx, "second.txt", "text/plain",
                17, stream, seed.CaseId);
            Assert.True(second.IsSuccess, second.Error?.ToString());
        }
        var service = sp.GetRequiredService<IntakeReviewService>();
        var analyzed = await service.AnalyzeAsync(ctx, seed.CaseId, false);
        Assert.True(analyzed.IsSuccess, analyzed.Error?.ToString());

        var detail = await service.GetAsync(ctx, seed.CaseId);
        Assert.True(detail.IsSuccess, detail.Error?.ToString());
        var d = detail.Value;
        Assert.Equal(2, d.Documents.Count);
        Assert.All(d.Documents, doc => Assert.Equal(IntakeDocumentStatuses.TextExtracted, doc.ProcessingStatus));
        Assert.Contains(d.Candidates, c => c.FieldKey == "patientRef" && c.Status == IntakeCandidateStatuses.Match);
        Assert.Contains(d.Candidates, c => c.FieldKey == "priority" && c.Status == IntakeCandidateStatuses.Conflict);
        Assert.Contains(d.Candidates, c => c.FieldKey == "unmapped" && c.Status == IntakeCandidateStatuses.Unmapped);
        Assert.Contains(d.Findings, f => f.Code == "candidate-conflict" && f.NeedsReview);
        Assert.Equal(IntakeReviewStatuses.NeedsReview, d.ReviewStatus);
        var blocked = await service.AcceptAsync(ctx, seed.CaseId);
        Assert.False(blocked.IsSuccess);
        Assert.Equal("conflict", blocked.Error!.Code);
    }

    [Fact]
    public async Task Review_Confirm_Apply_Updates_Submitted_Case_With_Revision()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it2", "it2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAsync(root, ctx, "B",
            text: "patient_ref: P-REF-TXT\npriority: Rush\ndue_date: 2026-12-01\nnotes: Handle carefully\n");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var service = sp.GetRequiredService<IntakeReviewService>();
        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, false)).IsSuccess);
        var detail = (await service.GetAsync(ctx, seed.CaseId)).Value;
        var originalLineIds = detail.Lines.Select(l => l.CaseLineId).ToList();
        var priority = detail.Candidates.Single(c => c.FieldKey == "priority");
        Assert.True((await service.ReviewCandidateAsync(ctx, seed.CaseId, priority.CandidateId,
            new IntakeCandidateDecision("confirm", null, "Clinic confirmed Rush by phone."))).IsSuccess);
        var notes = detail.Candidates.Single(c => c.FieldKey == "notes");
        Assert.True((await service.ReviewCandidateAsync(ctx, seed.CaseId, notes.CandidateId,
            new IntakeCandidateDecision("correct", "Reviewed note", "Human correction."))).IsSuccess);
        var afterReview = (await service.GetAsync(ctx, seed.CaseId)).Value;
        var reviewedNotes = afterReview.Candidates.Single(c => c.CandidateId == notes.CandidateId);
        Assert.Equal("Handle carefully", reviewedNotes.NormalizedValue);
        Assert.Equal("Reviewed note", reviewedNotes.ProposedValue);
        Assert.Equal("Structured note", reviewedNotes.OriginalValue);
        var lines = detail.Lines.Select(l => new CaseLineInput(
            l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity, l.Notes,
            l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef,
            l.ProsthesisGroupId, l.UnitRole)).ToList();
        var applied = await service.ApplyAsync(ctx, seed.CaseId,
            new IntakeApplyRequest(null, null, null, null, lines));
        Assert.True(applied.IsSuccess, applied.Error?.ToString());

        var cases = sp.GetRequiredService<CaseService>();
        var after = (await cases.GetAsync(ctx, seed.CaseId)).Value;
        Assert.Equal("Rush", after.Priority);
        Assert.Equal("Reviewed note", after.Notes);
        Assert.Equal("Submitted", after.Status);
        Assert.Equal(1, after.RevisionCount);
        var afterLines = (await cases.ListLinesAsync(ctx, seed.CaseId)).Value;
        Assert.Equal(originalLineIds, afterLines.Select(l => l.CaseLineId));
        Assert.True((await cases.ListEventsAsync(ctx, seed.CaseId)).Value
            .Any(e => e.Action == "case.intake-corrected"));
        var revision = (await cases.ListRevisionsAsync(ctx, seed.CaseId)).Value.Single();
        Assert.Contains("16", revision.DiffJson);
        Assert.Contains("A2", revision.DiffJson);
        Assert.Contains("Zirconia", revision.DiffJson);
    }

    [Fact]
    public async Task Clarification_Is_Clinic_Scoped_And_Requires_Portal_Response()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it3", "it3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAsync(root, ctx, "C");

        var clinicCtx = new MembershipContext(ctx.UserId, ctx.MembershipId, ctx.OrgId, null,
            false, ["portal.read"], ctx.TokenVersion, seed.ClinicId);
        var otherClinicCtx = new MembershipContext(ctx.UserId, ctx.MembershipId, ctx.OrgId, null,
            false, ["portal.read"], ctx.TokenVersion, Guid.NewGuid());

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var review = sp.GetRequiredService<IntakeReviewService>();
        var clarify = await review.ClarifyAsync(ctx, seed.CaseId,
            new IntakeClarifyRequest("Please confirm the shade system.", "shade"));
        Assert.True(clarify.IsSuccess, clarify.Error?.ToString());
        var clarificationId = clarify.Value.ClarificationId;

        var portal = sp.GetRequiredService<PortalIntakeService>();
        var mine = await portal.GetMyAsync(clinicCtx, seed.CaseId);
        Assert.True(mine.IsSuccess, mine.Error?.ToString());
        Assert.Single(mine.Value.Clarifications);
        Assert.Equal(IntakeClarificationStatuses.Open, mine.Value.Clarifications[0].Status);
        var foreign = await portal.GetMyAsync(otherClinicCtx, seed.CaseId);
        Assert.False(foreign.IsSuccess);
        Assert.Equal("not-found", foreign.Error!.Code);

        Assert.True((await portal.RespondAsync(clinicCtx, seed.CaseId, clarificationId,
            "Vita Classical A2.")).IsSuccess);
        var resolved = await review.ResolveClarificationAsync(ctx, seed.CaseId, clarificationId);
        Assert.True(resolved.IsSuccess, resolved.Error?.ToString());
        var after = (await portal.GetMyAsync(clinicCtx, seed.CaseId)).Value;
        Assert.Equal(IntakeClarificationStatuses.Resolved, after.Clarifications[0].Status);
        Assert.Equal("Vita Classical A2.", after.Clarifications[0].Response);
    }

    [Fact]
    public async Task Unsupported_Pdf_Is_Stored_Not_Claimed_As_Extracted()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it4", "it4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAsync(root, ctx, "D", withPdf: true, text: "patient_ref: P-REF-TXT\n");

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IntakeReviewService>();
        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, false)).IsSuccess);
        var detail = (await service.GetAsync(ctx, seed.CaseId)).Value;
        var pdf = detail.Documents.Single(d => d.FileName == "scan.pdf");
        Assert.Equal(IntakeDocumentStatuses.Stored, pdf.ProcessingStatus);
        Assert.Equal("none", pdf.ExtractionMethod);
        Assert.Contains(detail.Findings, f => f.Code == "document-unprocessed");
    }

    [Fact]
    public async Task Cross_Tenant_And_Missing_Permission_Are_Denied()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "it5a", "it5a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "Intake Lab 5A");
        var ctx1 = await CtxAsync(root, u1, o1);
        var seed = await SeedAsync(root, ctx1, "E");

        var u2 = await SignupAsync(root, mail, "it5b", "it5b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "Intake Lab 5B");
        var ctx2 = await CtxAsync(root, u2, o2);

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IntakeReviewService>();
        var cross = await service.GetAsync(ctx2, seed.CaseId);
        Assert.False(cross.IsSuccess);
        Assert.Equal("not-found", cross.Error!.Code);
        var analyze = await service.AnalyzeAsync(ctx2, seed.CaseId, false);
        Assert.False(analyze.IsSuccess);
        Assert.Equal("not-found", analyze.Error!.Code);

        var readOnly = new MembershipContext(ctx1.UserId, ctx1.MembershipId, ctx1.OrgId,
            null, false, ["cases.read"], ctx1.TokenVersion);
        var noWrite = await service.AnalyzeAsync(readOnly, seed.CaseId, false);
        Assert.False(noWrite.IsSuccess);
        Assert.Equal("forbidden", noWrite.Error!.Code);
    }

    [Fact]
    public async Task Duplicate_And_Idempotency_Are_Visible_Not_Merged()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it6", "it6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAsync(root, ctx, "F", duplicate: true);

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IntakeReviewService>();
        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, false)).IsSuccess);
        var first = (await service.GetAsync(ctx, seed.CaseId)).Value;
        Assert.NotEmpty(first.Duplicates);
        Assert.Contains(first.Findings, f => f.Code == "duplicate-candidate");
        var candidateCount = first.Candidates.Count;

        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, false)).IsSuccess);
        var second = (await service.GetAsync(ctx, seed.CaseId)).Value;
        Assert.Equal(candidateCount, second.Candidates.Count);
        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, true)).IsSuccess);
        var third = (await service.GetAsync(ctx, seed.CaseId)).Value;
        Assert.Equal(candidateCount, third.Candidates.Count);
    }

    [Fact]
    public async Task Accept_Requires_Approval_And_Uses_Existing_Case_Workflow()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it7", "it7@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 7");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAsync(root, ctx, "G");

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IntakeReviewService>();
        var accepted = await service.AcceptAsync(ctx, seed.CaseId);
        Assert.True(accepted.IsSuccess, accepted.Error?.ToString());
        var kase = (await scope.ServiceProvider.GetRequiredService<CaseService>()
            .GetAsync(ctx, seed.CaseId)).Value;
        Assert.Equal("Accepted", kase.Status);
        Assert.True(kase.LineCount > 0);

        var noApproval = new MembershipContext(ctx.UserId, ctx.MembershipId, ctx.OrgId,
            null, false, ["cases.read", "cases.update"], ctx.TokenVersion);
        var denied = await service.AcceptAsync(noApproval, seed.CaseId);
        Assert.False(denied.IsSuccess);
        Assert.Equal("forbidden", denied.Error!.Code);
    }

    [Fact]
    public async Task Reject_Requires_Reason_And_Leaves_Intake_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it8", "it8@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 8");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAsync(root, ctx, "H");

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IntakeReviewService>();
        var bad = await service.RejectAsync(ctx, seed.CaseId, "x");
        Assert.False(bad.IsSuccess);
        Assert.Equal("validation", bad.Error!.Code);
        var rejected = await service.RejectAsync(ctx, seed.CaseId, "Prescription incomplete.");
        Assert.True(rejected.IsSuccess, rejected.Error?.ToString());
        var kase = (await scope.ServiceProvider.GetRequiredService<CaseService>()
            .GetAsync(ctx, seed.CaseId)).Value;
        Assert.Equal("Rejected", kase.Status);
    }

    [Fact]
    public async Task Ambiguous_And_Unsupported_Values_Are_Not_Guessed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it9", "it9@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 9");
        var ctx = await CtxAsync(root, userId, orgId);
        // Unsupported priority, ambiguous date, invalid tooth, mixed-language note.
        var seed = await SeedAsync(root, ctx, "I",
            text: "priority: Urgent\ndue_date: 04/05/2026\ntooth: 99\nnotes: نیاز به بررسی رنگ\n");

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IntakeReviewService>();
        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, false)).IsSuccess);
        var detail = (await service.GetAsync(ctx, seed.CaseId)).Value;
        Assert.DoesNotContain(detail.Candidates, c => c.FieldKey == "priority");
        Assert.DoesNotContain(detail.Candidates, c => c.FieldKey == "dueDate");
        Assert.DoesNotContain(detail.Candidates, c => c.FieldKey == "tooth");
        Assert.True(detail.Candidates.Count(c => c.FieldKey == "unmapped") >= 3);
        Assert.Contains(detail.Findings, f => f.Code == "candidate-unmapped");
        Assert.Equal("Normal", detail.Case.Priority);
        Assert.NotEqual(new DateOnly(2026, 5, 4), detail.Case.DueDate);
    }

    [Fact]
    public async Task Apply_Is_Idempotent_And_Can_Clear_Due_Date()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it10", "it10@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 10");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAsync(root, ctx, "J");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var service = sp.GetRequiredService<IntakeReviewService>();
        var cases = sp.GetRequiredService<CaseService>();
        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, false)).IsSuccess);
        var detail = (await service.GetAsync(ctx, seed.CaseId)).Value;
        var lines = detail.Lines.Select(l => new CaseLineInput(
            l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity, l.Notes,
            l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef,
            l.ProsthesisGroupId, l.UnitRole)).ToList();

        var cleared = await service.ApplyAsync(ctx, seed.CaseId,
            new IntakeApplyRequest(null, null, null, null, lines, ClearDueDate: true,
                Reason: "Clinic asked to remove the requested date."));
        Assert.True(cleared.IsSuccess, cleared.Error?.ToString());
        var afterClear = (await cases.GetAsync(ctx, seed.CaseId)).Value;
        Assert.Null(afterClear.DueDate);
        Assert.Equal(1, afterClear.RevisionCount);
        var revision = (await cases.ListRevisionsAsync(ctx, seed.CaseId)).Value.Single();
        Assert.Contains("dueDate", revision.DiffJson);
        Assert.Contains("Clinic asked to remove the requested date.", revision.Reason);

        var repeated = await service.ApplyAsync(ctx, seed.CaseId,
            new IntakeApplyRequest(null, null, null, null, lines, ClearDueDate: true,
                Reason: "Repeat with no actual change."));
        Assert.True(repeated.IsSuccess, repeated.Error?.ToString());
        var afterRepeat = (await cases.GetAsync(ctx, seed.CaseId)).Value;
        Assert.Null(afterRepeat.DueDate);
        Assert.Equal(1, afterRepeat.RevisionCount);
    }

    [Fact]
    public async Task Direct_Header_Value_Supersedes_Extracted_Candidate()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it14", "it14@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 14");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAsync(root, ctx, "N", text: "notes: Extracted note\n");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var service = sp.GetRequiredService<IntakeReviewService>();
        var cases = sp.GetRequiredService<CaseService>();
        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, false)).IsSuccess);
        var detail = (await service.GetAsync(ctx, seed.CaseId)).Value;
        var noteCandidate = detail.Candidates.Single(c => c.FieldKey == "notes");
        Assert.Equal(IntakeCandidateStatuses.Proposed, noteCandidate.Status);
        var lines = detail.Lines.Select(l => new CaseLineInput(
            l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity, l.Notes,
            l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef,
            l.ProsthesisGroupId, l.UnitRole)).ToList();

        var applied = await service.ApplyAsync(ctx, seed.CaseId,
            new IntakeApplyRequest(null, null, null, "Header note", lines,
                Reason: "Reviewer entered the verified header note."));
        Assert.True(applied.IsSuccess, applied.Error?.ToString());

        var after = (await cases.GetAsync(ctx, seed.CaseId)).Value;
        Assert.Equal("Header note", after.Notes);
        Assert.Equal(1, after.RevisionCount);
        var reviewed = (await service.GetAsync(ctx, seed.CaseId)).Value
            .Candidates.Single(c => c.CandidateId == noteCandidate.CandidateId);
        Assert.Equal(IntakeCandidateStatuses.Rejected, reviewed.Status);
        Assert.Contains("direct header", reviewed.ReviewNote);
    }

    [Fact]
    public async Task Reprocess_Preserves_Reviewed_Candidate_Without_Duplicates()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it11", "it11@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 11");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAsync(root, ctx, "K", text: "priority: Rush\n");

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IntakeReviewService>();
        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, false)).IsSuccess);
        var first = (await service.GetAsync(ctx, seed.CaseId)).Value;
        var priority = first.Candidates.Single(c => c.FieldKey == "priority");
        Assert.True((await service.ReviewCandidateAsync(ctx, seed.CaseId, priority.CandidateId,
            new IntakeCandidateDecision("correct", "Rush", "Confirmed with the clinic."))).IsSuccess);

        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, true)).IsSuccess);
        var second = (await service.GetAsync(ctx, seed.CaseId)).Value;
        var priorities = second.Candidates.Where(c => c.FieldKey == "priority").ToList();
        Assert.Single(priorities);
        Assert.Equal(IntakeCandidateStatuses.Corrected, priorities[0].Status);
        Assert.Equal("Rush", priorities[0].NormalizedValue);
        Assert.Equal("Rush", priorities[0].ProposedValue);
        Assert.Equal("Normal", priorities[0].OriginalValue);
    }

    [Fact]
    public async Task Unmapped_Evidence_Cannot_Be_Confirmed_As_A_Case_Value()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it12", "it12@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 12");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAsync(root, ctx, "L", text: "unknown_code: ZX-9\n");

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IntakeReviewService>();
        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, false)).IsSuccess);
        var detail = (await service.GetAsync(ctx, seed.CaseId)).Value;
        var unmapped = detail.Candidates.Single(c => c.FieldKey == "unmapped");

        var confirm = await service.ReviewCandidateAsync(ctx, seed.CaseId, unmapped.CandidateId,
            new IntakeCandidateDecision("confirm", null, null));
        Assert.False(confirm.IsSuccess);
        Assert.Equal("validation", confirm.Error!.Code);

        var reject = await service.ReviewCandidateAsync(ctx, seed.CaseId, unmapped.CandidateId,
            new IntakeCandidateDecision("reject", null, "Not a supported case field."));
        Assert.True(reject.IsSuccess, reject.Error?.ToString());
        var after = (await service.GetAsync(ctx, seed.CaseId)).Value;
        Assert.Equal(IntakeCandidateStatuses.Rejected,
            after.Candidates.Single(c => c.CandidateId == unmapped.CandidateId).Status);
    }

    [Fact]
    public async Task Long_Text_Document_Is_Reported_As_Partially_Extracted()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "it13", "it13@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intake Lab 13");
        var ctx = await CtxAsync(root, userId, orgId);
        var longText = string.Join("\n", Enumerable.Range(0, 205).Select(i => $"# line {i}"));
        var seed = await SeedAsync(root, ctx, "M", text: longText);

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IntakeReviewService>();
        Assert.True((await service.AnalyzeAsync(ctx, seed.CaseId, false)).IsSuccess);
        var detail = (await service.GetAsync(ctx, seed.CaseId)).Value;
        var document = detail.Documents.Single();
        Assert.Equal(IntakeDocumentStatuses.PartiallyExtracted, document.ProcessingStatus);
        Assert.Contains(detail.Findings, f => f.Code == "document-partially-processed");
    }
}
