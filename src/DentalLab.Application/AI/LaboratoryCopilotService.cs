// Batch 47: intelligent laboratory copilot (see laboratory-copilot-design.md).
// Deterministic, permission-aware, evidence-grounded assistance. NOT an autonomous
// authority: never approves designs, never completes QC, never mutates business
// records. All outputs are validated and audited. Provider = local-deterministic.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Ops.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;

namespace DentalLab.Application.AI;

public sealed class LaboratoryCopilotService(
    ICaseStore cases,
    ICaseHistoryStore history,
    IProductionTaskStore tasks,
    IQualityInspectionStore inspections,
    IDesignApprovalStore approvals,
    IDesignRevisionRequestStore revisions,
    ICaseAssetLinkStore caseAssets,
    IOpsStore ops,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public const string ProviderName = "local-deterministic";
    public const string ModelName = "rule-template-v1";

    private static Result<AiGroundedAnswer> Forbidden(string useCase) =>
        Result<AiGroundedAnswer>.Fail(Errors.Forbidden());

    private static Result<AiGroundedAnswer> NotFoundCase(Guid caseId) =>
        Result<AiGroundedAnswer>.Fail(Errors.NotFound("case", caseId.ToString()));

    private static AiGroundedAnswer Build(
        string useCase, string answer, List<AiSourceReference> sources,
        List<string> limitations, string? followUp, string? warning) =>
        new(
            UseCase: useCase,
            AnswerMarkdown: answer,
            Sources: sources,
            Limitations: limitations,
            FollowUp: followUp,
            HumanReviewWarning: warning,
            DataAsOfUtc: DateTimeOffset.UtcNow,
            GeneratedAtUtc: DateTimeOffset.UtcNow,
            Provider: ProviderName,
            Model: ModelName);

    private async Task AuditAsync(MembershipContext ctx, string action, string resourceId, string outcome, string? detail, CancellationToken ct)
    {
        // Audit metadata only: never full prompts/responses or sensitive payloads.
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            action, "ai-assistance", resourceId, outcome, detail: detail is null ? null : AiRedaction.Truncate(detail, 500), ct: ct);
        await uow.SaveChangesAsync(ct);
    }

    /// <summary>UC-1 workload summary. Requires ai.read. Counts only; no bulk exfiltration.</summary>
    public async Task<Result<AiGroundedAnswer>> SummarizeWorkloadAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("ai.read")) return Forbidden(AiUseCases.WorkloadSummary);
        var orgId = ctx.OrgId;

        var openCases = await cases.SearchAsync(orgId, null, "Open", null, null, false, "newest", 1, 1, ct: ct);
        var unassigned = await tasks.SearchAsync(orgId, null, null, true, null, null, false, default, null, null, 1, 1, ct);
        var blocked = await tasks.SearchAsync(orgId, null, null, false, "Blocked", null, false, default, null, null, 1, 1, ct);
        var openRework = await tasks.SearchAsync(orgId, null, null, false, null, "Rework", false, default, null, null, 1, 1, ct);
        var openRevisions = await revisions.ListOpenAsync(orgId, 5, ct);
        var recentFails = await inspections.ListRecentFailsAsync(orgId, 5, ct);
        var depths = await ops.GetQueueDepthsAsync(orgId, ct);
        var failures = await ops.GetRecentFailuresAsync(orgId, 5, ct);

        var sources = new List<AiSourceReference>
        {
            new("org", orgId.ToString(), "Organization workload snapshot", clock.UtcNow),
        };
        var limitations = new List<string>
        {
            "Counts reflect currently persisted records only; in-flight queue/relay activity may change them.",
            "This summary does not infer clinical priority and does not assign work.",
        };
        if (depths.OutboxDeadLetter > 0 || depths.JobsDeadLetter > 0)
            limitations.Add("Dead-letter queue items require operator review; this summary does not retry them.");

        var answer =
            $"Workload snapshot for your organization as of {clock.UtcNow:u}.\n\n" +
            $"- Open cases (paged count): {openCases.Total}.\n" +
            $"- Unassigned production tasks: {unassigned.Total}.\n" +
            $"- Blocked tasks: {blocked.Total}.\n" +
            $"- Open rework tasks: {openRework.Total}.\n" +
            $"- Open design revision requests (up to 5 shown): {openRevisions.Count}.\n" +
            $"- Recent failed inspections (up to 5): {recentFails.Count}.\n" +
            $"- Queues: outbox pending {depths.OutboxPending}, overdue {depths.OutboxOverdue}, dead-letter {depths.OutboxDeadLetter}; " +
            $"jobs queued {depths.JobsQueued}, running {depths.JobsRunning}, dead-letter {depths.JobsDeadLetter}.\n" +
            $"- Recent operational failures (up to 5): {failures.Count}.\n\n" +
            $"Suggested next administrative actions (require your explicit action, the assistant changes nothing): " +
            $"triage unassigned tasks, review blocked/rework items, resolve open revisions, inspect recent QC fails, and clear dead-letter queues.";

        var built = Build(AiUseCases.WorkloadSummary, answer, sources, limitations,
            "Ask for a case explanation with a specific case ID, or a failure explanation from the ops list.",
            "Verify counts in the underlying lists before acting; this is an assistive summary, not an authoritative report.");
        var err = AiOutputValidator.Validate(built);
        if (err is not null) return Result<AiGroundedAnswer>.Fail(Errors.Unexpected(err));
        await AuditAsync(ctx, "ai.workload-summarized", orgId.ToString(), "success",
            $"openCases={openCases.Total} unassigned={unassigned.Total} blocked={blocked.Total} rework={openRework.Total}", ct);
        return Result<AiGroundedAnswer>.Ok(built);
    }

    /// <summary>UC-2 case explanation. Requires ai.read + cases.read. Blind 404 cross-org.</summary>
    public async Task<Result<AiGroundedAnswer>> ExplainCaseAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("ai.read")) return Forbidden(AiUseCases.CaseExplanation);
        if (!ctx.Has("cases.read")) return Forbidden(AiUseCases.CaseExplanation);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return NotFoundCase(caseId);

        var events = await history.ListEventsAsync(ctx.OrgId, caseId, ct);
        var notes = await history.ListNotesAsync(ctx.OrgId, caseId, ct);
        var linkedAssets = await caseAssets.ListAssetsForCaseAsync(ctx.OrgId, caseId, ct);
        var caseApprovals = await approvals.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var pin = await approvals.GetPinAsync(ctx.OrgId, caseId, ct);
        var caseRevisions = await revisions.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var caseInspections = await inspections.ListForCaseAsync(ctx.OrgId, caseId, ct);

        var sources = new List<AiSourceReference>
        {
            new("case", kase.CaseId.ToString(), $"Case {AiRedaction.Truncate(kase.CaseNumber, 64)} ({kase.Status})", kase.CreatedAtUtc),
        };
        foreach (var e in events.Take(10))
            sources.Add(new("case-event", e.CaseEventId.ToString(), AiRedaction.Truncate(e.Action, 120), e.CreatedAtUtc));
        foreach (var a in linkedAssets.Take(5))
            sources.Add(new("asset", a.AssetId.ToString(), $"{AiRedaction.Truncate(a.FileName, 100)} v{a.Version}", a.CreatedAtUtc));

        var limitations = new List<string>
        {
            "Uses only persisted operational fields; does not infer clinical meaning or invent missing details.",
            $"Patient reference is {AiRedaction.DescribePatientRef(kase.PatientRef)}.",
            "Asset contents are not opened; only version metadata is summarized.",
        };

        var openRev = caseRevisions.Count(r => r.Status == RevisionRequestStatuses.Open);
        var answer =
            $"Case {kase.CaseNumber} is {kase.Status} (priority {kase.Priority}).\n\n" +
            $"- Workflow events recorded: {events.Count} (showing up to 10 with timestamps).\n" +
            $"- Notes recorded: {notes.Count}.\n" +
            $"- Linked asset versions: {linkedAssets.Count} (filenames + versions only).\n" +
            $"- Design approvals recorded: {caseApprovals.Count}; pinned approval: {(pin is null ? "none" : pin.ApprovalId.ToString())}.\n" +
            $"- Revision requests: {caseRevisions.Count} (open: {openRev}).\n" +
            $"- QC inspections: {caseInspections.Count} (fail: {caseInspections.Count(i => i.Verdict == DentalLab.Domain.Cases.InspectionVerdict.Fail)}).\n\n" +
            $"Pending actions must be confirmed in the case workspace; this explanation changes nothing.";

        var built = Build(AiUseCases.CaseExplanation, answer, sources, limitations,
            "Ask for a discussion summary or the QC history for this case if needed.",
            "Confirm status and pending actions in the case detail screen before acting.");
        var err = AiOutputValidator.Validate(built);
        if (err is not null) return Result<AiGroundedAnswer>.Fail(Errors.Unexpected(err));
        await AuditAsync(ctx, "ai.case-explained", caseId.ToString(), "success",
            $"events={events.Count} notes={notes.Count} assets={linkedAssets.Count}", ct);
        return Result<AiGroundedAnswer>.Ok(built);
    }

    /// <summary>UC-3 failure explanation from persisted ops failures. Requires ai.read. No secrets.</summary>
    public async Task<Result<AiGroundedAnswer>> ExplainFailuresAsync(
        MembershipContext ctx, int take = 5, CancellationToken ct = default)
    {
        if (!ctx.Has("ai.read")) return Forbidden(AiUseCases.JobFailureExplanation);
        take = Math.Clamp(take, 1, 10);
        var failures = await ops.GetRecentFailuresAsync(ctx.OrgId, take, ct);
        var depths = await ops.GetQueueDepthsAsync(ctx.OrgId, ct);

        var sources = failures
            .Take(AiRedaction.DefaultMaxSources)
            .Select(f => new AiSourceReference("ops-failure", AiRedaction.Truncate(f.Ref, 100), $"{f.Kind}: {AiRedaction.Truncate(f.Message, 120)}", f.At))
            .ToList();
        sources.Add(new("org-queues", ctx.OrgId.ToString(), "Queue depths snapshot", clock.UtcNow));

        var limitations = new List<string>
        {
            "Explains only persisted, truncated failure classifications; full payloads, SQL, and stack traces are never exposed.",
            "No retry or recovery is performed; follow the documented recovery procedure.",
        };

        var lines = failures.Count == 0
            ? "No recent failures are recorded for your organization."
            : string.Join("\n", failures.Select(f =>
                $"- [{AiRedaction.ClassifyFailure(f.Message)}] {f.Kind} {AiRedaction.Truncate(f.Ref, 60)} at {f.At:u}: {AiRedaction.ToPlainText(f.Message, 300)}"));

        var answer =
            $"Recent operational failures (up to {take}) as of {clock.UtcNow:u}.\n\n" +
            lines + "\n\n" +
            $"Queues: outbox pending {depths.OutboxPending}, dead-letter {depths.OutboxDeadLetter}; " +
            $"jobs queued {depths.JobsQueued}, dead-letter {depths.JobsDeadLetter}.\n" +
            $"Recovery requires an explicit operator action in the ops/queue workspace; the assistant retries nothing.";

        var built = Build(AiUseCases.JobFailureExplanation, answer, sources, limitations,
            "Open the ops/queue workspace to retry or dead-letter-triage a specific item.",
            "Do not paste failure text containing secrets anywhere; verify the item before retrying.");
        var err = AiOutputValidator.Validate(built);
        if (err is not null) return Result<AiGroundedAnswer>.Fail(Errors.Unexpected(err));
        await AuditAsync(ctx, "ai.failures-explained", ctx.OrgId.ToString(), "success", $"count={failures.Count}", ct);
        return Result<AiGroundedAnswer>.Ok(built);
    }

    /// <summary>UC-4 discussion summary (notes + revision threads). Preserves exact asset versions.</summary>
    public async Task<Result<AiGroundedAnswer>> SummarizeDiscussionAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("ai.read")) return Forbidden(AiUseCases.DiscussionSummary);
        if (!ctx.Has("cases.read")) return Forbidden(AiUseCases.DiscussionSummary);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return NotFoundCase(caseId);

        var notes = (await history.ListNotesAsync(ctx.OrgId, caseId, ct))
            .OrderBy(n => n.CreatedAtUtc).Take(20).ToList();
        var revs = (await revisions.ListByCaseAsync(ctx.OrgId, caseId, ct))
            .OrderBy(r => r.CreatedAtUtc).Take(20).ToList();

        var sources = new List<AiSourceReference>
        {
            new("case", kase.CaseId.ToString(), $"Case {AiRedaction.Truncate(kase.CaseNumber, 64)}", kase.CreatedAtUtc),
        };
        foreach (var n in notes)
            sources.Add(new("case-note", n.CaseNoteId.ToString(), $"{n.Kind} note", n.CreatedAtUtc));
        foreach (var r in revs)
            sources.Add(new("revision-request", r.RequestId.ToString(), $"Asset v{r.AssetVersion} — {r.Status}", r.CreatedAtUtc));

        var openCount = revs.Count(r => r.Status == RevisionRequestStatuses.Open);
        var limitations = new List<string>
        {
            "Summarizes recorded messages only; unresolved status comes from persisted Open flags, not tone.",
            "Exact asset versions are preserved (AssetId + Version); the assistant never approves a design.",
            "Message bodies are truncated; open the collaboration thread for full text.",
        };

        var unresolved = revs.Where(r => r.Status == RevisionRequestStatuses.Open)
            .Select(r => $"- Revision {r.RequestId.ToString()[..8]} on asset v{r.AssetVersion}: {AiRedaction.ToPlainText(r.Body, 200)}")
            .ToList();

        var answer =
            $"Discussion summary for case {kase.CaseNumber}: {notes.Count} notes, {revs.Count} revision requests ({openCount} open).\n\n" +
            (unresolved.Count == 0
                ? "No unresolved revision threads are recorded.\n"
                : "Unresolved threads (exact versions preserved):\n" + string.Join("\n", unresolved) + "\n") +
            $"\nThis assistant never approves a design; resolve threads with an explicit review action.";

        var built = Build(AiUseCases.DiscussionSummary, answer, sources, limitations,
            "Open the design collaboration thread to resolve an open revision.",
            "Verify the exact asset version in the studio before acting on any thread.");
        var err = AiOutputValidator.Validate(built);
        if (err is not null) return Result<AiGroundedAnswer>.Fail(Errors.Unexpected(err));
        await AuditAsync(ctx, "ai.discussion-summarized", caseId.ToString(), "success",
            $"notes={notes.Count} revisions={revs.Count} open={openCount}", ct);
        return Result<AiGroundedAnswer>.Ok(built);
    }

    /// <summary>UC-5 QC workflow explanation (documented workflow + case inspections). Never decides QC.</summary>
    public async Task<Result<AiGroundedAnswer>> ExplainQcWorkflowAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("ai.read")) return Forbidden(AiUseCases.QcWorkflowExplain);
        if (!ctx.Has("quality.read")) return Forbidden(AiUseCases.QcWorkflowExplain);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return NotFoundCase(caseId);

        var list = await inspections.ListForCaseAsync(ctx.OrgId, caseId, ct);
        var sources = new List<AiSourceReference>
        {
            new("case", kase.CaseId.ToString(), $"Case {AiRedaction.Truncate(kase.CaseNumber, 64)} ({kase.Status})", kase.CreatedAtUtc),
        };
        foreach (var i in list.Take(10))
            sources.Add(new("inspection", i.InspectionId.ToString(), $"{i.Verdict} inspection", i.CreatedAtUtc));

        var missing = new List<string>();
        if (list.Count == 0) missing.Add("No inspections are recorded for this case.");
        if (list.Any(i => i.Verdict == DentalLab.Domain.Cases.InspectionVerdict.Fail && string.IsNullOrWhiteSpace(i.Reason)))
            missing.Add("A fail verdict without a recorded reason exists (unexpected; recordInspection requires a reason).");

        var limitations = new List<string>
        {
            "Explains recorded checklist/observation structure only; does not set pass/fail or acceptance criteria.",
            "Checklist item text is summarized as counts here; open the QC workspace for full observations.",
        };
        limitations.AddRange(missing.Select(AiRedaction.Truncate));

        var answer =
            $"QC workflow for case {kase.CaseNumber} (case must be Accepted before inspection; fail requires a reason; records are append-only).\n\n" +
            $"- Inspections recorded: {list.Count} (pass: {list.Count(i => i.Verdict == DentalLab.Domain.Cases.InspectionVerdict.Pass)}, " +
            $"fail: {list.Count(i => i.Verdict == DentalLab.Domain.Cases.InspectionVerdict.Fail)}).\n" +
            (missing.Count == 0
                ? "No missing documentation fields detected in this summary view.\n"
                : "Missing/attention items:\n" + string.Join("\n", missing.Select(m => "- " + m)) + "\n") +
            $"\nQuality decisions require an explicit inspection action by authorized personnel; this explanation decides nothing.";

        var built = Build(AiUseCases.QcWorkflowExplain, answer, sources, limitations,
            "Open the QC workspace to record or review an inspection.",
            "Do not treat this explanation as a quality decision or acceptance criterion.");
        var err = AiOutputValidator.Validate(built);
        if (err is not null) return Result<AiGroundedAnswer>.Fail(Errors.Unexpected(err));
        await AuditAsync(ctx, "ai.qc-explained", caseId.ToString(), "success", $"inspections={list.Count}", ct);
        return Result<AiGroundedAnswer>.Ok(built);
    }
}
