// M06: case ports (Application owns the seams, Infrastructure implements).
// Mutations participate in the caller's unit of work (single DbContext, ADR-0008 M04 amendment).

using DentalLab.Domain.Cases;

namespace DentalLab.Application.Cases.Ports;
public sealed record CasePage(IReadOnlyList<Case> Items, int Total);

public interface ICaseStore
{
    Task<Case?> GetAsync(Guid caseId, CancellationToken ct = default);
    Task<CasePage> SearchAsync(Guid orgId, string? query, string? status, string? priority,
        Guid? clinicId, bool includeClosed, string sort, int page, int pageSize,
        Guid? assignedTo = null, bool onlyUnassigned = false,
        DateOnly? dueFrom = null, DateOnly? dueTo = null,
        CancellationToken ct = default, Guid? branchId = null);
    /// <summary>Feature 01: clinic-portal search. Always scoped to one clinic,
    /// matches only case number and patient reference (never internal notes),
    /// and includes closed cases so the clinic can review its full history.</summary>
    Task<CasePage> SearchPortalAsync(Guid orgId, Guid clinicId, string? query, string? status,
        string sort, int page, int pageSize, CancellationToken ct = default, string? bucket = null);
    /// <summary>Feature 01: per-status case totals for the clinic dashboard.</summary>
    Task<Dictionary<string, int>> CountByStatusForClinicAsync(Guid orgId, Guid clinicId, CancellationToken ct = default);
    Task<int> CountForNumberPrefixAsync(Guid orgId, string prefix, CancellationToken ct = default);
    Task<bool> NumberExistsAsync(Guid orgId, string caseNumber, CancellationToken ct = default);
    Task<List<Case>> ListOpenByClinicPatientAsync(Guid orgId, Guid clinicId, string patientRef,
        CancellationToken ct = default);
    Task<int> CountOpenByClinicAsync(Guid orgId, Guid clinicId, CancellationToken ct = default);
    Task<Case?> FindByIdempotencyKeyAsync(Guid orgId, string key, CancellationToken ct = default);
    Task AddAsync(Case kase, CancellationToken ct = default);
    Task UpdateAsync(Case kase, CancellationToken ct = default);
}

public interface ICaseLineStore
{
    Task<CaseLine?> GetAsync(Guid caseLineId, CancellationToken ct = default);
    Task<List<CaseLine>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task AddAsync(CaseLine line, CancellationToken ct = default);
    Task UpdateAsync(CaseLine line, CancellationToken ct = default);
    Task RemoveAsync(CaseLine line, CancellationToken ct = default);
}

/// <summary>Feature 01: portal-safe recent clinic message for the dashboard
/// (only Message-kind notes; internal notes are never included).</summary>
public sealed record ClinicRecentMessage(
    Guid CaseId, string CaseNumber, string Body, Guid AuthorMembershipId, DateTimeOffset CreatedAtUtc);

public interface ICaseHistoryStore
{
    Task<List<CaseRevision>> ListRevisionsAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    /// <summary>Feature 01: bounded recent portal-visible messages across all
    /// cases of one clinic (dashboard recency panel).</summary>
    Task<List<ClinicRecentMessage>> ListRecentPortalMessagesForClinicAsync(
        Guid orgId, Guid clinicId, int take, CancellationToken ct = default);
    Task<int> CountRevisionsAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task AddRevisionAsync(CaseRevision revision, CancellationToken ct = default);
    Task<List<CaseEvent>> ListEventsAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task AddEventAsync(CaseEvent evt, CancellationToken ct = default);
    Task<List<CaseNote>> ListNotesAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<CaseNote?> GetNoteAsync(Guid noteId, CancellationToken ct = default);
    Task AddNoteAsync(CaseNote note, CancellationToken ct = default);

    /// <summary>Phase 67: bounded org-wide event points for dashboard flow
    /// aggregation (submitted/completed per day). No per-case expansion.</summary>
    Task<List<CaseEventPoint>> ListByOrgActionsSinceAsync(
        Guid orgId, IReadOnlyList<string> actions, DateTimeOffset since,
        CancellationToken ct = default);
}

public interface IDesignApprovalStore
{
    Task<List<DesignApproval>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<DesignApproval?> GetAsync(Guid approvalId, CancellationToken ct = default);
    Task AddAsync(DesignApproval approval, CancellationToken ct = default);
    Task<CaseDesignPin?> GetPinAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task SetPinAsync(CaseDesignPin pin, CancellationToken ct = default);
    Task ClearPinAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
}

public interface IDesignRevisionRequestStore
{
    Task<List<DesignRevisionRequest>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<List<DesignRevisionRequest>> ListOpenAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task<List<DesignRevisionRequest>> ListOpenForCaseAssigneeAsync(Guid orgId, Guid assigneeMembershipId, int cap, CancellationToken ct = default);
    Task<DesignRevisionRequest?> GetAsync(Guid requestId, CancellationToken ct = default);
    Task AddAsync(DesignRevisionRequest request, CancellationToken ct = default);
    Task UpdateAsync(DesignRevisionRequest request, CancellationToken ct = default);
}

/// <summary>MP13: one design brief per case + immutable specification revisions.</summary>
public interface IRestorationDesignStore
{
    Task<RestorationDesign?> GetByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task AddAsync(RestorationDesign design, CancellationToken ct = default);
    /// <summary>Optimistic update; expectedRowVersion is the value the caller read.
    /// Mismatch surfaces as ConcurrencyConflictException from SaveChanges.</summary>
    Task UpdateAsync(RestorationDesign design, byte[] expectedRowVersion, CancellationToken ct = default);
    Task<List<RestorationDesignRevision>> ListRevisionsAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<int> CountRevisionsAsync(Guid orgId, Guid designId, CancellationToken ct = default);
    Task AddRevisionAsync(RestorationDesignRevision revision, CancellationToken ct = default);
}
