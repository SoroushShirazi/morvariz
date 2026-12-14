// Case Preflight: deterministic, explainable readiness checks before a case moves forward.
// This is NOT AI and not a clinical judgement: every finding is a rule over persisted data
// (case fields, lines, catalog state, attached assets) with a stable code the UI translates.
// Severity contract:
//   blocker -> the case cannot be accepted / moved forward as-is
//   warning -> proceed only with awareness (missing scan, overdue date, retired item, ...)
//   info    -> useful context, no action required
// Permissions: cases.read. Cross-org and unknown ids are blind 404s.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Cases;

public enum PreflightSeverity
{
    Info = 0,
    Warning = 1,
    Blocker = 2
}

public sealed record PreflightFinding(
    string Code, PreflightSeverity Severity, string? Reference, string? Detail);

public sealed record CasePreflightReport(
    Guid CaseId,
    string CaseNumber,
    string Status,
    bool Ready,
    int Blockers,
    int Warnings,
    DateTimeOffset EvaluatedAtUtc,
    IReadOnlyList<PreflightFinding> Findings);

public sealed class CasePreflightService(
    ICaseStore cases,
    ICaseLineStore lines,
    ICaseAssetLinkStore assets,
    ICatalogStore catalog,
    IClock clock)
{
    private static readonly HashSet<string> ModelExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".stl", ".obj", ".ply"
    };

    public async Task<Result<CasePreflightReport>> EvaluateAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<CasePreflightReport>.Fail(Errors.Forbidden());

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CasePreflightReport>.Fail(Errors.NotFound("case", caseId.ToString()));

        var findings = new List<PreflightFinding>();
        var caseLines = await lines.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var activeLines = caseLines.Where(l => l.Status == CaseLineStatus.Active).ToList();

        var closed = kase.Status is CaseStatus.Cancelled or CaseStatus.Rejected or CaseStatus.Completed;

        if (kase.Status is CaseStatus.Cancelled or CaseStatus.Rejected)
            findings.Add(new("case.closed", PreflightSeverity.Blocker, null, kase.Status.ToString()));

        if (caseLines.Count == 0)
            findings.Add(new("case.no-lines", PreflightSeverity.Blocker, null, null));
        else if (activeLines.Count == 0)
            findings.Add(new("case.no-active-lines", PreflightSeverity.Blocker, null, null));

        foreach (var line in activeLines)
        {
            var reference = $"L{caseLines.IndexOf(line) + 1}";
            if (!ToothNumbering.IsValidFdi(line.Tooth))
                findings.Add(new("line.invalid-tooth", PreflightSeverity.Blocker, reference, line.Tooth));
            if (string.IsNullOrWhiteSpace(line.Shade))
                findings.Add(new("line.missing-shade", PreflightSeverity.Blocker, reference, null));
            if (line.Quantity <= 0)
                findings.Add(new("line.invalid-quantity", PreflightSeverity.Blocker, reference, line.Quantity.ToString()));

            var item = await catalog.GetAsync(line.CatalogItemId, ct);
            if (item is null || item.OrgId != ctx.OrgId)
                findings.Add(new("line.catalog-missing", PreflightSeverity.Blocker, reference, null));
            else if (!item.IsActive)
                // Accepted cases keep their accept-time snapshot; drafts must not ship a retired item.
                findings.Add(new(
                    kase.AcceptedSnapshotJson is null ? "line.catalog-retired" : "line.catalog-retired-snapshot",
                    kase.AcceptedSnapshotJson is null ? PreflightSeverity.Warning : PreflightSeverity.Info,
                    reference, item.Code));
        }

        // Accept-time snapshot integrity: an accepted case without its snapshot cannot be audited.
        if (kase.Status is not (CaseStatus.Draft or CaseStatus.Submitted) && kase.AcceptedSnapshotJson is null)
            findings.Add(new("case.missing-accept-snapshot", PreflightSeverity.Blocker, null, null));

        var attached = await assets.ListAssetsForCaseAsync(ctx.OrgId, caseId, ct);
        var modelAssets = attached
            .Where(a => ModelExtensions.Contains(Path.GetExtension(a.FileName)))
            .ToList();

        if (attached.Count == 0)
            findings.Add(new("case.no-assets", PreflightSeverity.Warning, null, null));
        else if (modelAssets.Count == 0)
            findings.Add(new("case.no-model-asset", PreflightSeverity.Info, null, attached.Count.ToString()));

        foreach (var asset in attached)
        {
            if (asset.SizeBytes <= 0)
                findings.Add(new("asset.empty", PreflightSeverity.Blocker, asset.FileName, null));
        }

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (kase.DueDate is null)
        {
            findings.Add(new("case.no-due-date", PreflightSeverity.Warning, null, null));
        }
        else if (!closed && kase.DueDate.Value < today)
        {
            var daysLate = today.DayNumber - kase.DueDate.Value.DayNumber;
            findings.Add(new("case.due-date-passed", PreflightSeverity.Warning, null, daysLate.ToString()));
        }

        if (kase.Priority == CasePriority.Rush && kase.DueDate is null)
            findings.Add(new("case.rush-without-due-date", PreflightSeverity.Warning, null, null));

        if (kase.DueDate is not null && kase.CreatedAtUtc.UtcDateTime.Date > kase.DueDate.Value.ToDateTime(TimeOnly.MinValue))
            findings.Add(new("case.due-before-created", PreflightSeverity.Blocker, null, null));

        if (kase.Status is CaseStatus.Accepted && kase.AssignedMembershipId is null)
            findings.Add(new("case.accepted-unassigned", PreflightSeverity.Info, null, null));

        // Duplicate suspicion reuses the intake rule: same clinic + same patient reference, still open.
        if (!string.IsNullOrWhiteSpace(kase.PatientRef))
        {
            var open = await cases.ListOpenByClinicPatientAsync(ctx.OrgId, kase.ClinicId, kase.PatientRef, ct);
            if (open.Any(c => c.CaseId != caseId))
                findings.Add(new("case.possible-duplicate", PreflightSeverity.Warning, null, null));
        }

        var ordered = findings
            .OrderByDescending(f => f.Severity)
            .ThenBy(f => f.Code, StringComparer.Ordinal)
            .ToList();
        var blockers = ordered.Count(f => f.Severity == PreflightSeverity.Blocker);

        return Result<CasePreflightReport>.Ok(new CasePreflightReport(
            kase.CaseId, kase.CaseNumber, kase.Status.ToString(),
            blockers == 0, blockers,
            ordered.Count(f => f.Severity == PreflightSeverity.Warning),
            clock.UtcNow, ordered));
    }
}
