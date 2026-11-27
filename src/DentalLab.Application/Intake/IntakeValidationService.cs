// MP22: explainable completeness/ambiguity/conflict findings. Findings are
// derived from persisted state on every read; they are never stored as if they
// were approvals. Codes are stable and localized by the UI.

using DentalLab.Application.Cases;
using DentalLab.Domain.Intake;

namespace DentalLab.Application.Intake;

public sealed class IntakeValidationService
{
    public IReadOnlyList<IntakeFinding> Build(
        CaseDetails kase,
        IReadOnlyList<CaseLineDetails> lines,
        IReadOnlyList<IntakeDocumentView> documents,
        IReadOnlyList<IntakeCandidateView> candidates,
        IReadOnlyList<IntakeClarificationView> clarifications,
        int duplicateCount)
    {
        var findings = new List<IntakeFinding>();
        void Add(string code, string severity, string fieldKey, string? detail = null, bool needsReview = false) =>
            findings.Add(new IntakeFinding(code, severity, fieldKey, detail, needsReview));

        if (string.IsNullOrWhiteSpace(kase.PatientRef))
            Add("patient-ref-missing", "Error", "patientRef", null, true);
        if (lines.Count == 0)
            Add("lines-missing", "Error", "lines", null, true);
        if (kase.DueDate is null)
            Add("due-date-missing", "Info", "dueDate");
        if (documents.Count == 0)
            Add("no-documents", "Info", "documents");

        foreach (var doc in documents)
        {
            if (doc.ProcessingStatus == IntakeDocumentStatuses.PartiallyExtracted)
                Add("document-partially-processed", "Warning", "documents", doc.FileName);
            else if (doc.ProcessingStatus is IntakeDocumentStatuses.Stored or IntakeDocumentStatuses.Unsupported
                or IntakeDocumentStatuses.Failed)
                Add("document-unprocessed", "Warning", "documents", doc.FileName);
        }

        foreach (var c in candidates.Where(c => c.Status == IntakeCandidateStatuses.Conflict))
            Add("candidate-conflict", "Error", c.FieldKey,
                $"{c.FieldKey}: {c.NormalizedValue ?? c.ProposedValue} ({c.SourceFileName ?? "document"})",
                true);
        foreach (var c in candidates.Where(c => c.Status is IntakeCandidateStatuses.Proposed
            or IntakeCandidateStatuses.Match))
            Add("candidate-unreviewed", "NeedsReview", c.FieldKey,
                $"{c.FieldKey}: {c.NormalizedValue ?? c.ProposedValue}", true);
        foreach (var c in candidates.Where(c => c.Status == IntakeCandidateStatuses.Unmapped))
            Add("candidate-unmapped", "Warning", "unmapped", c.SourceText, false);

        foreach (var clarification in clarifications.Where(c =>
            c.Status is IntakeClarificationStatuses.Open or IntakeClarificationStatuses.Answered))
            Add("clarification-open", "NeedsReview", clarification.FieldKeys,
                clarification.Question, true);

        if (duplicateCount > 0)
            Add("duplicate-candidate", "Warning", "duplicates", duplicateCount.ToString());

        if (findings.All(f => !f.NeedsReview))
            Add("review-ready", "Info", "review");

        return findings;
    }

    public string ReviewStatus(
        IReadOnlyList<IntakeDocumentView> documents,
        IReadOnlyList<IntakeCandidateView> candidates,
        IReadOnlyList<IntakeClarificationView> clarifications)
    {
        if (clarifications.Any(c => c.Status is IntakeClarificationStatuses.Open
            or IntakeClarificationStatuses.Answered))
            return IntakeReviewStatuses.Clarification;
        if (candidates.Any(c => c.Status is IntakeCandidateStatuses.Proposed
            or IntakeCandidateStatuses.Conflict))
            return IntakeReviewStatuses.NeedsReview;
        if (documents.Count == 0 && candidates.Count == 0)
            return IntakeReviewStatuses.New;
        return IntakeReviewStatuses.Ready;
    }
}
