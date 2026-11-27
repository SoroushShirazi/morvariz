// W3 domain-cases: ownership-clear case invariants live here, not in Application.
// Every rule below mirrors a guard previously enforced (sometimes incompletely)
// in CaseService / DesignRevisionService / CaseBranchService. Services keep
// ownership of I/O-bound checks (tenant scope, permissions, catalog existence,
// concurrency); this file owns the pure state/field rules so they can be
// unit-tested without stores. No exceptions for business failures: violations
// return Result/Error via DentalLab.Domain.Common.

using DentalLab.Domain.Common;

namespace DentalLab.Domain.Cases;

/// <summary>Case status lifecycle (REQ-CSE-05/07). Single source of truth for
/// which transitions are legal; CaseService enforces the same map at the boundary.</summary>
public static class CaseLifecycle
{
    private static readonly Dictionary<CaseStatus, CaseStatus[]> Allowed = new()
    {
        [CaseStatus.Draft] = [CaseStatus.Submitted, CaseStatus.Cancelled],
        [CaseStatus.Submitted] = [CaseStatus.Accepted, CaseStatus.Rejected, CaseStatus.Cancelled, CaseStatus.Submitted],
        [CaseStatus.Accepted] = [CaseStatus.Submitted, CaseStatus.Completed, CaseStatus.Cancelled],
        [CaseStatus.Rejected] = [],
        [CaseStatus.Cancelled] = [],
        [CaseStatus.Completed] = [],
    };

    /// <summary>Submitted-&gt;Submitted is the revise-in-place loop (ReviseAsync on an
    /// already-submitted case, CorrectSubmittedIntakeAsync): no status change, still a legal call.</summary>
    public static bool CanTransition(CaseStatus from, CaseStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    public static IReadOnlyList<CaseStatus> AllowedFrom(CaseStatus from) =>
        Allowed.TryGetValue(from, out var targets) ? targets : [];

    /// <summary>Terminal states: no further transition, no edits, no assignment.</summary>
    public static bool IsTerminal(CaseStatus status) =>
        status is CaseStatus.Rejected or CaseStatus.Cancelled or CaseStatus.Completed;

    /// <summary>Convenience guard for callers that mutate lines/notes/assignment.</summary>
    public static Result EnsureMutable(CaseStatus status, string operation)
    {
        if (IsTerminal(status))
            return Result.Fail(Errors.Conflict($"Closed cases cannot be {operation} (current: {status})."));
        return Result.Ok();
    }
}

/// <summary>Pure per-line and line-set rules mirrored from CaseService.ValidateLineAsync
/// plus the duplicate guard from AddLineAsync. Catalog existence/activity checks stay
/// in the service (they need the catalog store); everything checkable from the row
/// itself lives here.</summary>
public static class CaseLinePolicy
{
    public const int MaxLinesPerCase = 64;
    public const int MinQuantity = 1;
    public const int MaxQuantity = 32;

    public static Result Validate(CaseLine line)
    {
        if (line is null) return Result.Fail(Errors.Validation("Case line is required."));
        if (!ToothNumbering.IsValidFdi(line.Tooth))
            return Result.Fail(Errors.Validation("Tooth must be FDI notation (11-48 permanent, 51-85 deciduous)."));
        var shade = line.Shade?.Trim() ?? string.Empty;
        if (shade.Length < 1 || shade.Length > 50)
            return Result.Fail(Errors.Validation("Shade is required per line (1-50 characters)."));
        if (line.ShadeSystem is not null && line.ShadeSystem.Trim().Length > 32)
            return Result.Fail(Errors.Validation("Shade system is limited to 32 characters."));
        if (line.Material is not null && line.Material.Trim().Length > 100)
            return Result.Fail(Errors.Validation("Material is limited to 100 characters."));
        if (line.ImplantSystem is not null && line.ImplantSystem.Trim().Length > 100)
            return Result.Fail(Errors.Validation("Implant system is limited to 100 characters."));
        if (line.ImplantComponentRef is not null && line.ImplantComponentRef.Trim().Length > 100)
            return Result.Fail(Errors.Validation("Implant component reference is limited to 100 characters."));
        if (line.UnitRole is not null && line.UnitRole.Trim().Length > 32)
            return Result.Fail(Errors.Validation("Unit role is limited to 32 characters."));
        if (line.Quantity is < MinQuantity or > MaxQuantity)
            return Result.Fail(Errors.Validation("Quantity must be 1-32 per line."));
        if (line.Notes is not null && line.Notes.Trim().Length > 2000)
            return Result.Fail(Errors.Validation("Line notes are limited to 2000 characters."));
        return Result.Ok();
    }

    /// <summary>Line-set size guard (REQ-CSE-01): 1..64 lines per case.</summary>
    public static Result ValidateLineSet<T>(IReadOnlyCollection<T> lines)
    {
        if (lines is null || lines.Count == 0)
            return Result.Fail(Errors.Validation("At least one case line is required."));
        if (lines.Count > MaxLinesPerCase)
            return Result.Fail(Errors.Validation("A case holds at most 64 lines."));
        return Result.Ok();
    }

    /// <summary>Duplicate = same tooth (trimmed, ordinal) + same catalog item among
    /// active lines. Trimming here is deliberate: the service AddLineAsync pre-check
    /// compares the raw input tooth, so "11 " would slip past it while the stored
    /// row is trimmed (fixed gap, see docs/engineering/domain-cases.md).</summary>
    public static bool IsDuplicateOf(CaseLine candidate, CaseLine other) =>
        candidate is not null && other is not null
        && other.Status == CaseLineStatus.Active
        && other.CatalogItemId == candidate.CatalogItemId
        && string.Equals(
            (other.Tooth ?? string.Empty).Trim(),
            (candidate.Tooth ?? string.Empty).Trim(),
            StringComparison.Ordinal);

    /// <summary>Intra-set duplicate scan for full-replacement payloads (UpdateDraft /
    /// CorrectSubmittedIntake replace every line without a per-set duplicate check).
    /// Returns the first offending index pair, or null when clean.</summary>
    public static (int First, int Second)? FindIntraSetDuplicate(IReadOnlyList<CaseLine> lines)
    {
        if (lines is null) return null;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i] is null || lines[i].Status != CaseLineStatus.Active) continue;
            for (var j = i + 1; j < lines.Count; j++)
            {
                if (lines[j] is null || lines[j].Status != CaseLineStatus.Active) continue;
                if (IsDuplicateOf(lines[i], lines[j])) return (i, j);
            }
        }
        return null;
    }
}

/// <summary>Revision creation guard (REQ-CSE-05/07). Rows are immutable once written:
/// the domain offers no mutators, only this creation-time validation. Actor + reason
/// are mandatory; the diff payload is assembled by the service.</summary>
public static class CaseRevisionPolicy
{
    public static Result ValidateNew(Guid changedByMembershipId, string reason)
    {
        if (changedByMembershipId == Guid.Empty)
            return Result.Fail(Errors.Validation("A revision requires the acting member."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3 || reason.Length > 500)
            return Result.Fail(Errors.Validation("A reason of 3-500 characters is required."));
        return Result.Ok();
    }
}

/// <summary>Design revision-request lifecycle (G09-S3): Open -&gt; Resolved | Open -&gt; Rejected,
/// terminal (no reopen). Mirrors DesignRevisionService.CloseAsync.</summary>
public static class DesignRevisionLifecycle
{
    public static bool CanTransition(string from, string to) =>
        string.Equals(from, RevisionRequestStatuses.Open, StringComparison.Ordinal)
        && (string.Equals(to, RevisionRequestStatuses.Resolved, StringComparison.Ordinal)
            || string.Equals(to, RevisionRequestStatuses.Rejected, StringComparison.Ordinal));

    public static Result EnsureClosable(DesignRevisionRequest request, string targetStatus)
    {
        if (request is null) return Result.Fail(Errors.Validation("Revision request is required."));
        if (!CanTransition(request.Status, targetStatus))
            return Result.Fail(Errors.Conflict($"This request is already {request.Status}."));
        return Result.Ok();
    }

    public static Result ValidateResolutionNote(string? note)
    {
        note = (note ?? string.Empty).Trim();
        if (note.Length < 3 || note.Length > 1000)
            return Result.Fail(Errors.Validation("A resolution note of 3-1000 characters is required."));
        return Result.Ok();
    }
}

/// <summary>Branch-transfer acceptance lifecycle (Feature 43): Pending -&gt; Accepted |
/// Pending -&gt; Declined. Direct org-admin assignments are recorded as Accepted.</summary>
public static class BranchTransferLifecycle
{
    public static bool CanTransition(string from, string to) =>
        string.Equals(from, BranchTransferStatuses.Pending, StringComparison.Ordinal)
        && (string.Equals(to, BranchTransferStatuses.Accepted, StringComparison.Ordinal)
            || string.Equals(to, BranchTransferStatuses.Declined, StringComparison.Ordinal));

    public static Result EnsureTransitionable(CaseBranchTransfer transfer, string targetStatus)
    {
        if (transfer is null) return Result.Fail(Errors.Validation("Branch transfer is required."));
        if (!CanTransition(transfer.Status, targetStatus))
            return Result.Fail(Errors.Conflict($"This transfer is already {transfer.Status}."));
        return Result.Ok();
    }
}
