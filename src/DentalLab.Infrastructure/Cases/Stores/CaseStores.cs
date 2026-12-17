// M06: case store implementations (thin EF wrappers; guards live in CaseService).
// Reads use IgnoreQueryFilters + explicit org checks (defense in depth, M04 convention).

using DentalLab.Application.Cases.Ports;
using DentalLab.Domain.Cases;
using CaseEventPoint = DentalLab.Application.Cases.CaseEventPoint;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Cases.Stores;

public sealed class CaseStore(OperationsDbContext db) : ICaseStore
{
    public Task<Case?> GetAsync(Guid caseId, CancellationToken ct = default) =>
        db.Cases.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.CaseId == caseId, ct);

    public async Task<CasePage> SearchAsync(Guid orgId, string? query, string? status, string? priority,
        Guid? clinicId, bool includeClosed, string sort, int page, int pageSize,
        Guid? assignedTo = null, bool onlyUnassigned = false,
        DateOnly? dueFrom = null, DateOnly? dueTo = null,
        CancellationToken ct = default, Guid? branchId = null)
    {
        var q = db.Cases.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId);
        if (branchId.HasValue) q = q.Where(c => c.BranchId == branchId.Value);
        if (!includeClosed)
            q = q.Where(c => c.Status != CaseStatus.Cancelled && c.Status != CaseStatus.Completed && c.Status != CaseStatus.Rejected);
        if (status is not null && Enum.TryParse<CaseStatus>(status, ignoreCase: true, out var st))
            q = q.Where(c => c.Status == st);
        if (priority is not null && Enum.TryParse<CasePriority>(priority, ignoreCase: true, out var pr))
            q = q.Where(c => c.Priority == pr);
        if (clinicId.HasValue) q = q.Where(c => c.ClinicId == clinicId.Value);
        if (assignedTo.HasValue) q = q.Where(c => c.AssignedMembershipId == assignedTo.Value);
        if (onlyUnassigned) q = q.Where(c => c.AssignedMembershipId == null);
        if (dueFrom.HasValue) q = q.Where(c => c.DueDate != null && c.DueDate >= dueFrom.Value);
        if (dueTo.HasValue) q = q.Where(c => c.DueDate != null && c.DueDate <= dueTo.Value);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(c => c.CaseNumber.Contains(term) || c.PatientRef.Contains(term) ||
                (c.Notes != null && c.Notes.Contains(term)));
        }
        var total = await q.CountAsync(ct);
        q = sort switch
        {
            // Rush first, then earliest due (nulls last), then newest — the work-queue order (REQ-CSE-08).
            "due" => q.OrderByDescending(c => c.Priority).ThenBy(c => c.DueDate == null).ThenBy(c => c.DueDate).ThenByDescending(c => c.CreatedAtUtc),
            "number" => q.OrderBy(c => c.CaseNumber),
            _ => q.OrderByDescending(c => c.CreatedAtUtc),
        };
        var items = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new CasePage(items, total);
    }

    public async Task<CasePage> SearchPortalAsync(Guid orgId, Guid clinicId, string? query, string? status,
        string sort, int page, int pageSize, CancellationToken ct = default, string? bucket = null)
    {
        var q = db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.ClinicId == clinicId);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<CaseStatus>(status, ignoreCase: true, out var st))
            q = q.Where(c => c.Status == st);
        if (string.Equals(bucket, "active", StringComparison.OrdinalIgnoreCase))
            q = q.Where(c => c.Status == CaseStatus.Submitted || c.Status == CaseStatus.Accepted);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(c => c.CaseNumber.Contains(term) || c.PatientRef.Contains(term));
        }
        var total = await q.CountAsync(ct);
        q = sort switch
        {
            "due" => q.OrderByDescending(c => c.Priority).ThenBy(c => c.DueDate == null).ThenBy(c => c.DueDate).ThenByDescending(c => c.CreatedAtUtc),
            "number" => q.OrderBy(c => c.CaseNumber),
            _ => q.OrderByDescending(c => c.CreatedAtUtc),
        };
        var items = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new CasePage(items, total);
    }

    public async Task<Dictionary<string, int>> CountByStatusForClinicAsync(
        Guid orgId, Guid clinicId, CancellationToken ct = default)
    {
        var rows = await db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.ClinicId == clinicId)
            .GroupBy(c => c.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.Status.ToString(), r => r.Count, StringComparer.Ordinal);
    }

    public Task<int> CountForNumberPrefixAsync(Guid orgId, string prefix, CancellationToken ct = default) =>
        db.Cases.IgnoreQueryFilters().CountAsync(c => c.OrgId == orgId && c.CaseNumber.StartsWith(prefix), ct);

    public Task<bool> NumberExistsAsync(Guid orgId, string caseNumber, CancellationToken ct = default) =>
        db.Cases.IgnoreQueryFilters().AnyAsync(c => c.OrgId == orgId && c.CaseNumber == caseNumber, ct);

    public Task<List<Case>> ListOpenByClinicPatientAsync(Guid orgId, Guid clinicId, string patientRef,
        CancellationToken ct = default) =>
        db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.ClinicId == clinicId && c.PatientRef == patientRef &&
                (c.Status == CaseStatus.Draft || c.Status == CaseStatus.Submitted || c.Status == CaseStatus.Accepted))
            .OrderBy(c => c.CreatedAtUtc).ToListAsync(ct);

    public Task<int> CountOpenByClinicAsync(Guid orgId, Guid clinicId, CancellationToken ct = default) =>
        db.Cases.IgnoreQueryFilters().CountAsync(c => c.OrgId == orgId && c.ClinicId == clinicId &&
            (c.Status == CaseStatus.Draft || c.Status == CaseStatus.Submitted || c.Status == CaseStatus.Accepted), ct);

    public Task<Case?> FindByIdempotencyKeyAsync(Guid orgId, string key, CancellationToken ct = default) =>
        db.Cases.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(c => c.OrgId == orgId && c.IdempotencyKey == key, ct);

    public Task AddAsync(Case kase, CancellationToken ct = default)
    {
        db.Cases.Add(kase);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Case kase, CancellationToken ct = default)
    {
        var tracked = db.Cases.Local.FirstOrDefault(x => x.CaseId == kase.CaseId);
        if (tracked is not null && !ReferenceEquals(tracked, kase))
            db.Entry(tracked).CurrentValues.SetValues(kase);
        else if (db.Entry(kase).State == EntityState.Detached)
            db.Cases.Update(kase);
        return Task.CompletedTask;
    }
}

public sealed class CaseLineStore(OperationsDbContext db) : ICaseLineStore
{
    public Task<CaseLine?> GetAsync(Guid caseLineId, CancellationToken ct = default) =>
        db.CaseLines.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.CaseLineId == caseLineId, ct);

    public Task<List<CaseLine>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.CaseLines.IgnoreQueryFilters().AsNoTracking().Where(l => l.OrgId == orgId && l.CaseId == caseId)
            .OrderBy(l => l.Tooth).ToListAsync(ct);

    public Task AddAsync(CaseLine line, CancellationToken ct = default)
    {
        db.CaseLines.Add(line);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(CaseLine line, CancellationToken ct = default)
    {
        // The read side is AsNoTracking: when the caller's unit of work already
        // tracks this row (created earlier in the same scope), merging into the
        // tracked instance avoids an attach conflict; otherwise attach-if-detached.
        var tracked = db.CaseLines.Local.FirstOrDefault(x => x.CaseLineId == line.CaseLineId);
        if (tracked is not null && !ReferenceEquals(tracked, line))
            db.Entry(tracked).CurrentValues.SetValues(line);
        else if (db.Entry(line).State == EntityState.Detached)
            db.CaseLines.Update(line);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(CaseLine line, CancellationToken ct = default)
    {
        var tracked = db.CaseLines.Local.FirstOrDefault(x => x.CaseLineId == line.CaseLineId);
        db.CaseLines.Remove(tracked ?? line);
        return Task.CompletedTask;
    }
}

public sealed class CaseHistoryStore(OperationsDbContext db) : ICaseHistoryStore
{
    public Task<List<CaseRevision>> ListRevisionsAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.CaseRevisions.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId && r.CaseId == caseId)
            .OrderBy(r => r.RevisionNumber).ToListAsync(ct);

    public Task<List<ClinicRecentMessage>> ListRecentPortalMessagesForClinicAsync(
        Guid orgId, Guid clinicId, int take, CancellationToken ct = default)
    {
        var limit = Math.Clamp(take, 1, 20);
        return (from n in db.CaseNotes.IgnoreQueryFilters().AsNoTracking()
                join c in db.Cases.IgnoreQueryFilters().AsNoTracking() on n.CaseId equals c.CaseId
                where n.OrgId == orgId && c.OrgId == orgId && c.ClinicId == clinicId && n.Kind == "Message"
                orderby n.CreatedAtUtc descending
                select new ClinicRecentMessage(c.CaseId, c.CaseNumber, n.Body, n.AuthorMembershipId, n.CreatedAtUtc))
            .Take(limit).ToListAsync(ct);
    }

    public Task<int> CountRevisionsAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.CaseRevisions.IgnoreQueryFilters().CountAsync(r => r.OrgId == orgId && r.CaseId == caseId, ct);

    public Task AddRevisionAsync(CaseRevision revision, CancellationToken ct = default)
    {
        db.CaseRevisions.Add(revision);
        return Task.CompletedTask;
    }

    public Task<List<CaseEvent>> ListEventsAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.CaseEvents.IgnoreQueryFilters().AsNoTracking().Where(e => e.OrgId == orgId && e.CaseId == caseId)
            .OrderBy(e => e.CreatedAtUtc).ToListAsync(ct);

    public Task AddEventAsync(CaseEvent evt, CancellationToken ct = default)
    {
        db.CaseEvents.Add(evt);
        return Task.CompletedTask;
    }

    public Task<List<CaseEventPoint>> ListByOrgActionsSinceAsync(
        Guid orgId, IReadOnlyList<string> actions, DateTimeOffset since,
        CancellationToken ct = default) =>
        db.CaseEvents.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && actions.Contains(e.Action) && e.CreatedAtUtc >= since)
            .OrderBy(e => e.CreatedAtUtc)
            .Take(10000)
            .Select(e => new CaseEventPoint(e.Action, e.CreatedAtUtc))
            .ToListAsync(ct);

    public Task<List<CaseNote>> ListNotesAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.CaseNotes.IgnoreQueryFilters().AsNoTracking().Where(n => n.OrgId == orgId && n.CaseId == caseId)
            .OrderBy(n => n.CreatedAtUtc).ToListAsync(ct);

    public Task<CaseNote?> GetNoteAsync(Guid noteId, CancellationToken ct = default) =>
        db.CaseNotes.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(n => n.CaseNoteId == noteId, ct);

    public Task AddNoteAsync(CaseNote note, CancellationToken ct = default)
    {
        db.CaseNotes.Add(note);
        return Task.CompletedTask;
    }
}

public sealed class DesignRevisionRequestStore(OperationsDbContext db) : IDesignRevisionRequestStore
{
    public Task<List<DesignRevisionRequest>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.DesignRevisionRequests.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId && r.CaseId == caseId)
            .OrderBy(r => r.CreatedAtUtc).ToListAsync(ct);

    public Task<List<DesignRevisionRequest>> ListOpenAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.DesignRevisionRequests.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId && r.Status == RevisionRequestStatuses.Open)
            .OrderBy(r => r.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<List<DesignRevisionRequest>> ListOpenForCaseAssigneeAsync(Guid orgId, Guid assigneeMembershipId, int cap, CancellationToken ct = default) =>
        (from r in db.DesignRevisionRequests.IgnoreQueryFilters().AsNoTracking()
         join c in db.Cases.IgnoreQueryFilters().AsNoTracking() on r.CaseId equals c.CaseId
         where r.OrgId == orgId && r.Status == RevisionRequestStatuses.Open
            && c.OrgId == orgId && c.AssignedMembershipId == assigneeMembershipId
         orderby r.CreatedAtUtc
         select r).Take(cap).ToListAsync(ct);

    public Task<DesignRevisionRequest?> GetAsync(Guid requestId, CancellationToken ct = default) =>
        db.DesignRevisionRequests.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.RequestId == requestId, ct);

    public Task AddAsync(DesignRevisionRequest request, CancellationToken ct = default)
    {
        db.DesignRevisionRequests.Add(request);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(DesignRevisionRequest request, CancellationToken ct = default)
    {
        var tracked = db.DesignRevisionRequests.Local.FirstOrDefault(x => x.RequestId == request.RequestId);
        if (tracked is not null && !ReferenceEquals(tracked, request))
            db.Entry(tracked).CurrentValues.SetValues(request);
        else if (db.Entry(request).State == EntityState.Detached)
            db.DesignRevisionRequests.Update(request);
        return Task.CompletedTask;
    }
}

public sealed class RestorationDesignStore(OperationsDbContext db) : IRestorationDesignStore
{
    public Task<RestorationDesign?> GetByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.RestorationDesigns.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(d => d.OrgId == orgId && d.CaseId == caseId, ct);

    public Task AddAsync(RestorationDesign design, CancellationToken ct = default)
    {
        db.RestorationDesigns.Add(design);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(RestorationDesign design, byte[] expectedRowVersion, CancellationToken ct = default)
    {
        var tracked = db.RestorationDesigns.Local.FirstOrDefault(x => x.DesignId == design.DesignId);
        if (tracked is not null && !ReferenceEquals(tracked, design))
        {
            db.Entry(tracked).CurrentValues.SetValues(design);
            db.Entry(tracked).Property(d => d.RowVersion).OriginalValue = expectedRowVersion;
        }
        else
        {
            if (db.Entry(design).State == EntityState.Detached) db.RestorationDesigns.Update(design);
            db.Entry(design).Property(d => d.RowVersion).OriginalValue = expectedRowVersion;
        }
        return Task.CompletedTask;
    }

    public Task<List<RestorationDesignRevision>> ListRevisionsAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.RestorationDesignRevisions.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.CaseId == caseId)
            .OrderByDescending(r => r.RevisionNumber).ToListAsync(ct);

    public Task<int> CountRevisionsAsync(Guid orgId, Guid designId, CancellationToken ct = default) =>
        db.RestorationDesignRevisions.IgnoreQueryFilters()
            .CountAsync(r => r.OrgId == orgId && r.DesignId == designId, ct);

    public Task AddRevisionAsync(RestorationDesignRevision revision, CancellationToken ct = default)
    {
        db.RestorationDesignRevisions.Add(revision);
        return Task.CompletedTask;
    }
}

public sealed class DesignApprovalStore(OperationsDbContext db) : IDesignApprovalStore
{
    public Task<List<DesignApproval>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.DesignApprovals.IgnoreQueryFilters().AsNoTracking().Where(a => a.OrgId == orgId && a.CaseId == caseId)
            .OrderBy(a => a.CreatedAtUtc).ToListAsync(ct);

    public Task<DesignApproval?> GetAsync(Guid approvalId, CancellationToken ct = default) =>
        db.DesignApprovals.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.ApprovalId == approvalId, ct);

    public Task AddAsync(DesignApproval approval, CancellationToken ct = default)
    {
        db.DesignApprovals.Add(approval);
        return Task.CompletedTask;
    }

    public Task<CaseDesignPin?> GetPinAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.CaseDesignPins.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrgId == orgId && p.CaseId == caseId, ct);

    public async Task SetPinAsync(CaseDesignPin pin, CancellationToken ct = default)
    {
        // Mutate the tracked row when one exists: attaching a second instance
        // with the same key would corrupt state (see StoreUpdates premise).
        var existing = await db.CaseDesignPins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.OrgId == pin.OrgId && p.CaseId == pin.CaseId, ct);
        if (existing is null) db.CaseDesignPins.Add(pin);
        else
        {
            existing.ApprovalId = pin.ApprovalId;
            existing.PinnedByMembershipId = pin.PinnedByMembershipId;
            existing.PinnedAtUtc = pin.PinnedAtUtc;
        }
    }

    public async Task ClearPinAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        await db.CaseDesignPins.IgnoreQueryFilters()
            .Where(p => p.OrgId == orgId && p.CaseId == caseId)
            .ExecuteDeleteAsync(ct);
}
