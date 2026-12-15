// Batch91: workforce stores (thin EF wrappers; rules live in services).

using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Workforce;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Workforce.Stores;

public sealed class SkillEvidenceStore(OperationsDbContext db) : ISkillEvidenceStore
{
    public Task<List<SkillEvidence>> ListForMemberAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default) =>
        db.SkillEvidence.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && e.MembershipId == membershipId)
            .OrderByDescending(e => e.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<List<SkillEvidence>> ListForSkillAsync(Guid orgId, Guid membershipId, Guid skillId, int cap, CancellationToken ct = default) =>
        db.SkillEvidence.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && e.MembershipId == membershipId && e.SkillId == skillId)
            .OrderByDescending(e => e.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(SkillEvidence row, CancellationToken ct = default)
    {
        db.SkillEvidence.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class TrainingCourseStore(OperationsDbContext db) : ITrainingCourseStore
{
    public Task<TrainingCourse?> GetAsync(Guid courseId, CancellationToken ct = default) =>
        db.TrainingCourses.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.CourseId == courseId, ct);

    public Task<List<TrainingCourse>> SearchAsync(Guid orgId, string? query, string? status, int cap, CancellationToken ct = default)
    {
        var q = db.TrainingCourses.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(c => c.Title.Contains(needle));
        }
        if (status is not null) q = q.Where(c => c.Status == status);
        return q.OrderBy(c => c.Title).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(TrainingCourse row, CancellationToken ct = default)
    {
        db.TrainingCourses.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(TrainingCourse row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.TrainingCourses.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class TrainingCourseRevisionStore(OperationsDbContext db) : ITrainingCourseRevisionStore
{
    public Task<TrainingCourseRevision?> GetAsync(Guid courseId, int revisionNumber, CancellationToken ct = default) =>
        db.TrainingCourseRevisions.IgnoreQueryFilters().FirstOrDefaultAsync(r =>
            r.CourseId == courseId && r.RevisionNumber == revisionNumber, ct);

    public Task<List<TrainingCourseRevision>> ListForCourseAsync(Guid orgId, Guid courseId, CancellationToken ct = default) =>
        db.TrainingCourseRevisions.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.CourseId == courseId)
            .OrderBy(r => r.RevisionNumber).ToListAsync(ct);

    public Task AddAsync(TrainingCourseRevision row, CancellationToken ct = default)
    {
        db.TrainingCourseRevisions.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class CourseEnrollmentStore(OperationsDbContext db) : ICourseEnrollmentStore
{
    public Task<CourseEnrollment?> GetAsync(Guid enrollmentId, CancellationToken ct = default) =>
        db.CourseEnrollments.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.EnrollmentId == enrollmentId, ct);

    public Task<List<CourseEnrollment>> ListForMemberAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default) =>
        db.CourseEnrollments.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && e.MembershipId == membershipId)
            .OrderByDescending(e => e.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<List<CourseEnrollment>> ListForCourseAsync(Guid orgId, Guid courseId, int cap, CancellationToken ct = default) =>
        db.CourseEnrollments.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && e.CourseId == courseId)
            .OrderByDescending(e => e.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(CourseEnrollment row, CancellationToken ct = default)
    {
        db.CourseEnrollments.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(CourseEnrollment row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.CourseEnrollments.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class AssessmentStore(OperationsDbContext db) : IAssessmentStore
{
    public Task<Assessment?> GetAsync(Guid assessmentId, CancellationToken ct = default) =>
        db.Assessments.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.AssessmentId == assessmentId, ct);

    public Task<List<Assessment>> ListForMemberAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default) =>
        db.Assessments.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.MembershipId == membershipId)
            .OrderByDescending(a => a.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<List<Assessment>> ListForOrgAsync(Guid orgId, bool pendingOnly, int cap, CancellationToken ct = default) =>
        db.Assessments.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && (!pendingOnly || a.Result == AssessmentResult.Pending))
            .OrderByDescending(a => a.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(Assessment row, CancellationToken ct = default)
    {
        db.Assessments.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Assessment row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.Assessments.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class EquipmentAuthorizationStore(OperationsDbContext db) : IEquipmentAuthorizationStore
{
    public Task<EquipmentAuthorization?> GetAsync(Guid authorizationId, CancellationToken ct = default) =>
        db.EquipmentAuthorizations.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.AuthorizationId == authorizationId, ct);

    public Task<List<EquipmentAuthorization>> ListForMemberAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default) =>
        db.EquipmentAuthorizations.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.MembershipId == membershipId)
            .OrderByDescending(a => a.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<List<EquipmentAuthorization>> ListForEquipmentAsync(Guid orgId, Guid equipmentId, int cap, CancellationToken ct = default) =>
        db.EquipmentAuthorizations.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.EquipmentId == equipmentId)
            .OrderByDescending(a => a.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(EquipmentAuthorization row, CancellationToken ct = default)
    {
        db.EquipmentAuthorizations.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(EquipmentAuthorization row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.EquipmentAuthorizations.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class ProcedureAcknowledgmentStore(OperationsDbContext db) : IProcedureAcknowledgmentStore
{
    public Task<ProcedureAcknowledgment?> FindAsync(Guid orgId, Guid membershipId, Guid docId, int revisionNumber, CancellationToken ct = default) =>
        db.ProcedureAcknowledgments.IgnoreQueryFilters().FirstOrDefaultAsync(a =>
            a.OrgId == orgId && a.MembershipId == membershipId && a.DocId == docId && a.RevisionNumber == revisionNumber, ct);

    public Task<List<ProcedureAcknowledgment>> ListForMemberAsync(Guid orgId, Guid membershipId, int cap, CancellationToken ct = default) =>
        db.ProcedureAcknowledgments.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.MembershipId == membershipId)
            .OrderByDescending(a => a.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(ProcedureAcknowledgment row, CancellationToken ct = default)
    {
        db.ProcedureAcknowledgments.Add(row);
        return Task.CompletedTask;
    }
}

public sealed class TrainingRequirementStore(OperationsDbContext db) : ITrainingRequirementStore
{
    public Task<TrainingRequirement?> GetAsync(Guid requirementId, CancellationToken ct = default) =>
        db.TrainingRequirements.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.RequirementId == requirementId, ct);

    public Task<List<TrainingRequirement>> ListActiveAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.TrainingRequirements.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.IsActive)
            .OrderByDescending(r => r.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(TrainingRequirement row, CancellationToken ct = default)
    {
        db.TrainingRequirements.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(TrainingRequirement row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.TrainingRequirements.Update(row);
        return Task.CompletedTask;
    }
}
