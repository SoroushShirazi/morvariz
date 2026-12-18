// Module 06: EF implementation of the Workforce & Skills Management store.
// Every query pins OrgId explicitly in addition to the fail-closed global
// filters; mutations return tracked rows for the service's unit of work.

using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Scheduling;
using DentalLab.Domain.Workforce;
using DentalLab.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Workforce.Stores;

public sealed class EfWorkforceManagementStore(OperationsDbContext db) : IWorkforceManagementStore
{
    // ---- Settings ----
    public Task<WorkforceSettings?> GetSettingsAsync(Guid orgId, CancellationToken ct = default) =>
        db.WorkforceSettings.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId, ct);

    public async Task AddSettingsAsync(WorkforceSettings row, CancellationToken ct = default) =>
        await db.WorkforceSettings.AddAsync(row, ct);

    public Task UpdateSettingsAsync(WorkforceSettings row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.WorkforceSettings.Update(row);
        return Task.CompletedTask;
    }

    // ---- Skill catalog ----
    public Task<List<Skill>> ListSkillsAsync(Guid orgId, CancellationToken ct = default) =>
        db.Skills.IgnoreQueryFilters().AsNoTracking().Where(s => s.OrgId == orgId)
            .OrderBy(s => s.Name).ThenBy(s => s.SkillId).ToListAsync(ct);

    public Task<Skill?> GetSkillAsync(Guid orgId, Guid skillId, CancellationToken ct = default) =>
        db.Skills.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.OrgId == orgId && s.SkillId == skillId, ct);

    public async Task AddSkillAsync(Skill skill, CancellationToken ct = default) =>
        await db.Skills.AddAsync(skill, ct);

    public Task UpdateSkillAsync(Skill skill, CancellationToken ct = default)
    {
        if (db.Entry(skill).State == EntityState.Detached) db.Skills.Update(skill);
        return Task.CompletedTask;
    }

    public Task<List<SkillCategory>> ListSkillCategoriesAsync(Guid orgId, CancellationToken ct = default) =>
        db.SkillCategories.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ThenBy(c => c.CategoryId).ToListAsync(ct);

    public Task<SkillCategory?> GetSkillCategoryAsync(Guid orgId, Guid categoryId, CancellationToken ct = default) =>
        db.SkillCategories.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.OrgId == orgId && c.CategoryId == categoryId, ct);

    public async Task AddSkillCategoryAsync(SkillCategory row, CancellationToken ct = default) =>
        await db.SkillCategories.AddAsync(row, ct);

    public Task UpdateSkillCategoryAsync(SkillCategory row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.SkillCategories.Update(row);
        return Task.CompletedTask;
    }

    public Task<List<SkillDefinitionProfile>> ListSkillProfilesAsync(Guid orgId, CancellationToken ct = default) =>
        db.SkillDefinitionProfiles.IgnoreQueryFilters().AsNoTracking().Where(p => p.OrgId == orgId)
            .OrderBy(p => p.SkillId).ToListAsync(ct);

    public Task<SkillDefinitionProfile?> GetSkillProfileAsync(Guid orgId, Guid skillId, CancellationToken ct = default) =>
        db.SkillDefinitionProfiles.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.OrgId == orgId && p.SkillId == skillId, ct);

    public async Task AddSkillProfileAsync(SkillDefinitionProfile row, CancellationToken ct = default) =>
        await db.SkillDefinitionProfiles.AddAsync(row, ct);

    public Task UpdateSkillProfileAsync(SkillDefinitionProfile row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.SkillDefinitionProfiles.Update(row);
        return Task.CompletedTask;
    }

    public Task<List<SkillDefinitionVersion>> ListSkillVersionsAsync(Guid orgId, Guid? skillId, CancellationToken ct = default)
    {
        var q = db.SkillDefinitionVersions.IgnoreQueryFilters().AsNoTracking().Where(v => v.OrgId == orgId);
        if (skillId.HasValue) q = q.Where(v => v.SkillId == skillId.Value);
        return q.OrderByDescending(v => v.VersionNumber).ThenBy(v => v.SkillId).ToListAsync(ct);
    }

    public async Task AddSkillVersionAsync(SkillDefinitionVersion row, CancellationToken ct = default) =>
        await db.SkillDefinitionVersions.AddAsync(row, ct);

    public Task<List<SkillRelation>> ListSkillRelationsAsync(Guid orgId, Guid? skillId, CancellationToken ct = default)
    {
        var q = db.SkillRelations.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (skillId.HasValue) q = q.Where(r => r.SkillId == skillId.Value);
        return q.OrderBy(r => r.SkillId).ThenBy(r => r.RelationKind).ThenBy(r => r.RelatedSkillId).ToListAsync(ct);
    }

    public async Task AddSkillRelationAsync(SkillRelation row, CancellationToken ct = default) =>
        await db.SkillRelations.AddAsync(row, ct);

    public Task RemoveSkillRelationAsync(SkillRelation row, CancellationToken ct = default)
    {
        db.SkillRelations.Remove(row);
        return Task.CompletedTask;
    }

    public Task<List<SkillApplicability>> ListSkillApplicabilitiesAsync(Guid orgId, Guid? skillId, CancellationToken ct = default)
    {
        var q = db.SkillApplicabilities.IgnoreQueryFilters().AsNoTracking().Where(a => a.OrgId == orgId);
        if (skillId.HasValue) q = q.Where(a => a.SkillId == skillId.Value);
        return q.OrderBy(a => a.SkillId).ThenBy(a => a.ScopeKind).ThenBy(a => a.ApplicabilityId).ToListAsync(ct);
    }

    public async Task AddSkillApplicabilityAsync(SkillApplicability row, CancellationToken ct = default) =>
        await db.SkillApplicabilities.AddAsync(row, ct);

    public Task RemoveSkillApplicabilityAsync(SkillApplicability row, CancellationToken ct = default)
    {
        db.SkillApplicabilities.Remove(row);
        return Task.CompletedTask;
    }

    // ---- Proficiency framework ----
    public Task<List<ProficiencyFramework>> ListProficiencyFrameworksAsync(Guid orgId, CancellationToken ct = default) =>
        db.ProficiencyFrameworks.IgnoreQueryFilters().AsNoTracking().Where(f => f.OrgId == orgId)
            .OrderByDescending(f => f.IsDefault).ThenBy(f => f.Name).ThenBy(f => f.FrameworkId).ToListAsync(ct);

    public Task<ProficiencyFramework?> GetProficiencyFrameworkAsync(Guid orgId, Guid frameworkId, CancellationToken ct = default) =>
        db.ProficiencyFrameworks.IgnoreQueryFilters().FirstOrDefaultAsync(f => f.OrgId == orgId && f.FrameworkId == frameworkId, ct);

    public async Task AddProficiencyFrameworkAsync(ProficiencyFramework row, CancellationToken ct = default) =>
        await db.ProficiencyFrameworks.AddAsync(row, ct);

    public Task UpdateProficiencyFrameworkAsync(ProficiencyFramework row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.ProficiencyFrameworks.Update(row);
        return Task.CompletedTask;
    }

    public Task<List<ProficiencyLevel>> ListProficiencyLevelsAsync(Guid orgId, Guid? frameworkId, CancellationToken ct = default)
    {
        var q = db.ProficiencyLevels.IgnoreQueryFilters().AsNoTracking().Where(l => l.OrgId == orgId);
        if (frameworkId.HasValue) q = q.Where(l => l.FrameworkId == frameworkId.Value);
        return q.OrderBy(l => l.FrameworkId).ThenBy(l => l.Ordinal).ThenBy(l => l.LevelId).ToListAsync(ct);
    }

    public Task<ProficiencyLevel?> GetProficiencyLevelAsync(Guid orgId, Guid levelId, CancellationToken ct = default) =>
        db.ProficiencyLevels.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.OrgId == orgId && l.LevelId == levelId, ct);

    public async Task AddProficiencyLevelAsync(ProficiencyLevel row, CancellationToken ct = default) =>
        await db.ProficiencyLevels.AddAsync(row, ct);

    public Task UpdateProficiencyLevelAsync(ProficiencyLevel row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.ProficiencyLevels.Update(row);
        return Task.CompletedTask;
    }

    // ---- Certification types ----
    public Task<List<CertificationType>> ListCertificationTypesAsync(Guid orgId, bool activeOnly = false, CancellationToken ct = default)
    {
        var q = db.CertificationTypes.IgnoreQueryFilters().AsNoTracking().Where(t => t.OrgId == orgId);
        if (activeOnly) q = q.Where(t => t.IsActive);
        return q.OrderBy(t => t.Name).ThenBy(t => t.CertificationTypeId).ToListAsync(ct);
    }

    public Task<CertificationType?> GetCertificationTypeAsync(Guid orgId, Guid typeId, CancellationToken ct = default) =>
        db.CertificationTypes.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.OrgId == orgId && t.CertificationTypeId == typeId, ct);

    public async Task AddCertificationTypeAsync(CertificationType row, CancellationToken ct = default) =>
        await db.CertificationTypes.AddAsync(row, ct);

    public Task UpdateCertificationTypeAsync(CertificationType row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.CertificationTypes.Update(row);
        return Task.CompletedTask;
    }

    // ---- Qualification requirements ----
    public async Task<List<WorkforceRequirementBundle>> ListRequirementsAsync(
        Guid orgId, bool activeOnly = false, CancellationToken ct = default)
    {
        var q = db.QualificationRequirements.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (activeOnly) q = q.Where(r => r.IsActive);
        var rows = await q.OrderBy(r => r.Name).ThenBy(r => r.RequirementId).ToListAsync(ct);
        var ids = rows.Select(r => r.RequirementId).ToList();
        var skills = ids.Count == 0
            ? []
            : await db.QualificationRequirementSkills.IgnoreQueryFilters().AsNoTracking()
                .Where(s => s.OrgId == orgId && ids.Contains(s.RequirementId)).ToListAsync(ct);
        var byReq = skills.GroupBy(s => s.RequirementId).ToDictionary(g => g.Key, g => (IReadOnlyList<QualificationRequirementSkill>)g.ToList());
        return rows.Select(r => new WorkforceRequirementBundle(r, byReq.GetValueOrDefault(r.RequirementId) ?? [])).ToList();
    }

    public async Task<WorkforceRequirementBundle?> GetRequirementAsync(Guid orgId, Guid requirementId, CancellationToken ct = default)
    {
        var row = await db.QualificationRequirements.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.RequirementId == requirementId, ct);
        if (row is null) return null;
        var skills = await db.QualificationRequirementSkills.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.RequirementId == requirementId).ToListAsync(ct);
        return new WorkforceRequirementBundle(row, skills);
    }

    public async Task AddRequirementAsync(
        QualificationRequirement row, IReadOnlyList<QualificationRequirementSkill> skills, CancellationToken ct = default)
    {
        await db.QualificationRequirements.AddAsync(row, ct);
        if (skills.Count > 0) await db.QualificationRequirementSkills.AddRangeAsync(skills, ct);
    }

    public async Task UpdateRequirementAsync(
        QualificationRequirement row, IReadOnlyList<QualificationRequirementSkill> skills, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.QualificationRequirements.Update(row);
        var existing = await db.QualificationRequirementSkills.IgnoreQueryFilters()
            .Where(s => s.OrgId == row.OrgId && s.RequirementId == row.RequirementId).ToListAsync(ct);
        if (existing.Count > 0) db.QualificationRequirementSkills.RemoveRange(existing);
        if (skills.Count > 0) await db.QualificationRequirementSkills.AddRangeAsync(skills, ct);
    }

    // ---- Members / profiles / org ----
    public async Task<List<WorkforceMemberIdentityRow>> ListMemberIdentitiesAsync(Guid orgId, CancellationToken ct = default)
    {
        var members = await db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId).ToListAsync(ct);
        var userIds = members.Select(m => m.UserId).Distinct().ToList();
        var users = userIds.Count == 0
            ? []
            : await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => userIds.Contains(u.Id)).ToListAsync(ct);
        var byId = users.ToDictionary(u => u.Id);
        return members.OrderBy(m => m.MembershipId).Select(m =>
        {
            byId.TryGetValue(m.UserId, out var u);
            var userName = u?.UserName ?? string.Empty;
            var display = !string.IsNullOrWhiteSpace(u?.DisplayName) ? u!.DisplayName!
                : !string.IsNullOrWhiteSpace(u?.UserName) ? u!.UserName!
                : !string.IsNullOrWhiteSpace(u?.Email) ? u!.Email!
                : m.MembershipId.ToString("N")[..8];
            return new WorkforceMemberIdentityRow(m.MembershipId, m.UserId, userName,
                display, u?.Email ?? string.Empty, m.BranchId, m.Status.ToString(), m.CreatedAtUtc);
        }).ToList();
    }

    public async Task<WorkforceMemberIdentityRow?> GetMemberIdentityAsync(Guid orgId, Guid membershipId, CancellationToken ct = default)
    {
        var m = await db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrgId == orgId && x.MembershipId == membershipId, ct);
        if (m is null) return null;
        var u = await db.Users.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.Id == m.UserId, ct);
        var display = !string.IsNullOrWhiteSpace(u?.DisplayName) ? u!.DisplayName!
            : !string.IsNullOrWhiteSpace(u?.UserName) ? u!.UserName!
            : !string.IsNullOrWhiteSpace(u?.Email) ? u!.Email!
            : m.MembershipId.ToString("N")[..8];
        return new WorkforceMemberIdentityRow(m.MembershipId, m.UserId, u?.UserName ?? string.Empty,
            display, u?.Email ?? string.Empty, m.BranchId, m.Status.ToString(), m.CreatedAtUtc);
    }

    public async Task<List<Guid>> ListPortalMembershipIdsAsync(Guid orgId, CancellationToken ct = default) =>
        await db.DentistPortalScopes.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId).Select(s => s.MembershipId).Distinct().ToListAsync(ct);

    public async Task<List<WorkforceSkillEvidenceKey>> ListVerifiedSkillEvidenceKeysAsync(
        Guid orgId, CancellationToken ct = default) =>
        await db.SkillEvidence.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && e.Kind == "Verified")
            .Select(e => new WorkforceSkillEvidenceKey(e.MembershipId, e.SkillId))
            .Distinct().ToListAsync(ct);

    public Task<List<TechnicianProfile>> ListProfilesAsync(Guid orgId, CancellationToken ct = default) =>
        db.TechnicianProfiles.IgnoreQueryFilters().AsNoTracking().Where(p => p.OrgId == orgId)
            .OrderBy(p => p.MembershipId).ToListAsync(ct);

    public Task<TechnicianProfile?> GetProfileAsync(Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        db.TechnicianProfiles.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.OrgId == orgId && p.MembershipId == membershipId, ct);

    public async Task AddProfileAsync(TechnicianProfile row, CancellationToken ct = default) =>
        await db.TechnicianProfiles.AddAsync(row, ct);

    public Task UpdateProfileAsync(TechnicianProfile row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.TechnicianProfiles.Update(row);
        return Task.CompletedTask;
    }

    public Task<List<TechnicianStatusHistory>> ListStatusHistoryAsync(Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        db.TechnicianStatusHistories.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && h.MembershipId == membershipId)
            .OrderByDescending(h => h.OccurredAtUtc).ThenBy(h => h.HistoryId).ToListAsync(ct);

    public async Task AddStatusHistoryAsync(TechnicianStatusHistory row, CancellationToken ct = default) =>
        await db.TechnicianStatusHistories.AddAsync(row, ct);

    public Task<List<WorkforceWorkcellRow>> ListWorkcellsAsync(Guid orgId, CancellationToken ct = default) =>
        db.Workcells.IgnoreQueryFilters().AsNoTracking().Where(w => w.OrgId == orgId)
            .OrderBy(w => w.Name).ThenBy(w => w.WorkcellId)
            .Select(w => new WorkforceWorkcellRow(w.WorkcellId, w.Name, w.Code, w.Category, w.BranchId, w.IsActive))
            .ToListAsync(ct);

    public Task<List<OrgUnit>> ListOrgUnitsAsync(Guid orgId, CancellationToken ct = default) =>
        db.OrgUnits.IgnoreQueryFilters().AsNoTracking().Where(u => u.OrgId == orgId)
            .OrderBy(u => u.SortOrder).ThenBy(u => u.Name).ThenBy(u => u.OrgUnitId).ToListAsync(ct);

    public Task<OrgUnit?> GetOrgUnitAsync(Guid orgId, Guid unitId, CancellationToken ct = default) =>
        db.OrgUnits.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.OrgId == orgId && u.OrgUnitId == unitId, ct);

    public async Task AddOrgUnitAsync(OrgUnit row, CancellationToken ct = default) =>
        await db.OrgUnits.AddAsync(row, ct);

    public Task UpdateOrgUnitAsync(OrgUnit row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.OrgUnits.Update(row);
        return Task.CompletedTask;
    }

    public Task<List<OrgUnitMember>> ListOrgUnitMembersAsync(Guid orgId, Guid? unitId = null, CancellationToken ct = default)
    {
        var q = db.OrgUnitMembers.IgnoreQueryFilters().AsNoTracking().Where(m => m.OrgId == orgId);
        if (unitId.HasValue) q = q.Where(m => m.OrgUnitId == unitId.Value);
        return q.OrderBy(m => m.OrgUnitId).ThenBy(m => m.MembershipId).ToListAsync(ct);
    }

    public async Task AddOrgUnitMemberAsync(OrgUnitMember row, CancellationToken ct = default) =>
        await db.OrgUnitMembers.AddAsync(row, ct);

    public Task RemoveOrgUnitMemberAsync(OrgUnitMember row, CancellationToken ct = default)
    {
        db.OrgUnitMembers.Remove(row);
        return Task.CompletedTask;
    }

    public Task<List<TechnicianWorkcenterAssignment>> ListWorkcenterAssignmentsAsync(
        Guid orgId, Guid? membershipId = null, bool activeOnly = false, CancellationToken ct = default)
    {
        var q = db.TechnicianWorkcenterAssignments.IgnoreQueryFilters().AsNoTracking().Where(a => a.OrgId == orgId);
        if (membershipId.HasValue) q = q.Where(a => a.MembershipId == membershipId.Value);
        if (activeOnly) q = q.Where(a => a.EffectiveToUtc == null && a.EndedAtUtc == null);
        return q.OrderByDescending(a => a.EffectiveFromUtc).ThenBy(a => a.AssignmentId).ToListAsync(ct);
    }

    public Task<TechnicianWorkcenterAssignment?> GetWorkcenterAssignmentAsync(Guid orgId, Guid assignmentId, CancellationToken ct = default) =>
        db.TechnicianWorkcenterAssignments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.AssignmentId == assignmentId, ct);

    public async Task AddWorkcenterAssignmentAsync(TechnicianWorkcenterAssignment row, CancellationToken ct = default) =>
        await db.TechnicianWorkcenterAssignments.AddAsync(row, ct);

    public Task UpdateWorkcenterAssignmentAsync(TechnicianWorkcenterAssignment row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.TechnicianWorkcenterAssignments.Update(row);
        return Task.CompletedTask;
    }

    // ---- Competencies ----
    public Task<List<MemberSkill>> ListMemberSkillsAsync(Guid orgId, Guid? membershipId = null, CancellationToken ct = default)
    {
        var q = db.MemberSkills.IgnoreQueryFilters().AsNoTracking().Where(s => s.OrgId == orgId);
        if (membershipId.HasValue) q = q.Where(s => s.MembershipId == membershipId.Value);
        return q.OrderBy(s => s.MembershipId).ThenBy(s => s.SkillId).ToListAsync(ct);
    }

    public Task<MemberSkill?> GetMemberSkillAsync(Guid orgId, Guid membershipId, Guid skillId, CancellationToken ct = default) =>
        db.MemberSkills.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.OrgId == orgId && s.MembershipId == membershipId && s.SkillId == skillId, ct);

    public async Task AddMemberSkillAsync(MemberSkill row, CancellationToken ct = default) =>
        await db.MemberSkills.AddAsync(row, ct);

    public Task UpdateMemberSkillAsync(MemberSkill row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.MemberSkills.Update(row);
        return Task.CompletedTask;
    }

    public Task<List<SkillEvidence>> ListSkillEvidenceAsync(Guid orgId, Guid membershipId, Guid? skillId = null, CancellationToken ct = default)
    {
        var q = db.SkillEvidence.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && e.MembershipId == membershipId);
        if (skillId.HasValue) q = q.Where(e => e.SkillId == skillId.Value);
        return q.OrderByDescending(e => e.CreatedAtUtc).ThenByDescending(e => e.EvidenceId).ToListAsync(ct);
    }

    public async Task AddSkillEvidenceAsync(SkillEvidence row, CancellationToken ct = default) =>
        await db.SkillEvidence.AddAsync(row, ct);

    public Task<List<CompetencyStateHistory>> ListCompetencyHistoryAsync(
        Guid orgId, Guid membershipId, Guid? skillId = null, CancellationToken ct = default)
    {
        var q = db.CompetencyStateHistories.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && h.MembershipId == membershipId);
        if (skillId.HasValue) q = q.Where(h => h.SkillId == skillId.Value);
        return q.OrderByDescending(h => h.OccurredAtUtc).ThenByDescending(h => h.HistoryId).ToListAsync(ct);
    }

    public async Task AddCompetencyHistoryAsync(CompetencyStateHistory row, CancellationToken ct = default) =>
        await db.CompetencyStateHistories.AddAsync(row, ct);

    public Task<List<CompetencyAssessment>> ListCompetencyAssessmentsAsync(
        Guid orgId, Guid? membershipId = null, Guid? assessorMembershipId = null,
        bool? pendingOnly = null, int take = 200, CancellationToken ct = default)
    {
        var q = db.CompetencyAssessments.IgnoreQueryFilters().AsNoTracking().Where(a => a.OrgId == orgId);
        if (membershipId.HasValue) q = q.Where(a => a.MembershipId == membershipId.Value);
        if (assessorMembershipId.HasValue) q = q.Where(a => a.AssessorMembershipId == assessorMembershipId.Value);
        if (pendingOnly == true) q = q.Where(a => a.Result == CompetencyAssessmentResults.Pending);
        if (pendingOnly == false) q = q.Where(a => a.Result != CompetencyAssessmentResults.Pending);
        return q.OrderByDescending(a => a.CreatedAtUtc).ThenBy(a => a.AssessmentId).Take(Math.Clamp(take, 1, 500)).ToListAsync(ct);
    }

    public Task<CompetencyAssessment?> GetCompetencyAssessmentAsync(Guid orgId, Guid assessmentId, CancellationToken ct = default) =>
        db.CompetencyAssessments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.AssessmentId == assessmentId, ct);

    public async Task AddCompetencyAssessmentAsync(CompetencyAssessment row, CancellationToken ct = default) =>
        await db.CompetencyAssessments.AddAsync(row, ct);

    public Task UpdateCompetencyAssessmentAsync(CompetencyAssessment row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.CompetencyAssessments.Update(row);
        return Task.CompletedTask;
    }

    // ---- Certifications ----
    public Task<List<TechnicianCertification>> ListTechnicianCertificationsAsync(
        Guid orgId, Guid? membershipId = null, CancellationToken ct = default)
    {
        var q = db.TechnicianCertifications.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId);
        if (membershipId.HasValue) q = q.Where(c => c.MembershipId == membershipId.Value);
        return q.OrderBy(c => c.ExpiryDate).ThenBy(c => c.CertificationId).ToListAsync(ct);
    }

    public Task<TechnicianCertification?> GetTechnicianCertificationAsync(Guid orgId, Guid certificationId, CancellationToken ct = default) =>
        db.TechnicianCertifications.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.OrgId == orgId && c.CertificationId == certificationId, ct);

    public async Task AddTechnicianCertificationAsync(TechnicianCertification row, CancellationToken ct = default) =>
        await db.TechnicianCertifications.AddAsync(row, ct);

    public Task UpdateTechnicianCertificationAsync(TechnicianCertification row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.TechnicianCertifications.Update(row);
        return Task.CompletedTask;
    }

    public Task<List<CertificationStateHistory>> ListCertificationHistoryAsync(
        Guid orgId, Guid certificationId, CancellationToken ct = default) =>
        db.CertificationStateHistories.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && h.CertificationId == certificationId)
            .OrderByDescending(h => h.OccurredAtUtc).ThenByDescending(h => h.HistoryId).ToListAsync(ct);

    public async Task AddCertificationHistoryAsync(CertificationStateHistory row, CancellationToken ct = default) =>
        await db.CertificationStateHistories.AddAsync(row, ct);

    // ---- Availability / leave / authorizations ----
    public Task<List<TechnicianAvailability>> ListAvailabilityAsync(
        Guid orgId, Guid? membershipId = null, DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null, CancellationToken ct = default)
    {
        var q = db.TechnicianAvailability.IgnoreQueryFilters().AsNoTracking().Where(a => a.OrgId == orgId);
        if (membershipId.HasValue) q = q.Where(a => a.MembershipId == membershipId.Value);
        if (fromUtc.HasValue) q = q.Where(a => a.EndUtc > fromUtc.Value);
        if (toUtc.HasValue) q = q.Where(a => a.StartUtc < toUtc.Value);
        return q.OrderBy(a => a.StartUtc).ThenBy(a => a.AvailabilityId).ToListAsync(ct);
    }

    public Task<TechnicianAvailability?> GetAvailabilityAsync(Guid orgId, Guid availabilityId, CancellationToken ct = default) =>
        db.TechnicianAvailability.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.AvailabilityId == availabilityId, ct);

    public async Task AddAvailabilityAsync(TechnicianAvailability row, CancellationToken ct = default) =>
        await db.TechnicianAvailability.AddAsync(row, ct);

    public Task UpdateAvailabilityAsync(TechnicianAvailability row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.TechnicianAvailability.Update(row);
        return Task.CompletedTask;
    }

    public Task<List<LeaveRequest>> ListLeavesAsync(
        Guid orgId, IReadOnlyCollection<Guid>? membershipIds, DateOnly fromDate, DateOnly toDate,
        bool approvedOnly = true, CancellationToken ct = default)
    {
        var q = db.LeaveRequests.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.FromDate <= toDate && l.ToDate >= fromDate);
        if (membershipIds is not null)
        {
            var ids = membershipIds.ToList();
            q = q.Where(l => ids.Contains(l.MembershipId));
        }
        if (approvedOnly) q = q.Where(l => l.Status == LeaveRequestStatus.Approved);
        return q.OrderBy(l => l.MembershipId).ThenBy(l => l.FromDate).ThenBy(l => l.RequestId).ToListAsync(ct);
    }

    public Task<List<ResourceUnavailability>> ListManualUnavailabilityAsync(
        Guid orgId, IReadOnlyCollection<Guid>? membershipIds, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken ct = default)
    {
        var q = db.ResourceUnavailabilities.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.OrgId == orgId && b.ResourceKind == "Membership"
                && b.StartUtc < toUtc && b.EndUtc > fromUtc);
        if (membershipIds is not null)
        {
            var ids = membershipIds.ToList();
            q = q.Where(b => ids.Contains(b.ResourceId));
        }
        return q.OrderBy(b => b.StartUtc).ThenBy(b => b.BlockId).ToListAsync(ct);
    }

    public Task<List<EquipmentAuthorization>> ListEquipmentAuthorizationsAsync(
        Guid orgId, IReadOnlyCollection<Guid>? membershipIds = null, CancellationToken ct = default)
    {
        var q = db.EquipmentAuthorizations.IgnoreQueryFilters().AsNoTracking().Where(a => a.OrgId == orgId);
        if (membershipIds is not null)
        {
            var ids = membershipIds.ToList();
            q = q.Where(a => ids.Contains(a.MembershipId));
        }
        return q.OrderBy(a => a.MembershipId).ThenBy(a => a.AuthorizationId).ToListAsync(ct);
    }

    // ---- Development ----
    public Task<List<SkillDevelopmentPlan>> ListDevelopmentPlansAsync(
        Guid orgId, Guid? membershipId = null, CancellationToken ct = default)
    {
        var q = db.SkillDevelopmentPlans.IgnoreQueryFilters().AsNoTracking().Where(p => p.OrgId == orgId);
        if (membershipId.HasValue) q = q.Where(p => p.MembershipId == membershipId.Value);
        return q.OrderByDescending(p => p.UpdatedAtUtc).ThenBy(p => p.PlanId).ToListAsync(ct);
    }

    public Task<SkillDevelopmentPlan?> GetDevelopmentPlanAsync(Guid orgId, Guid planId, CancellationToken ct = default) =>
        db.SkillDevelopmentPlans.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.OrgId == orgId && p.PlanId == planId, ct);

    public async Task AddDevelopmentPlanAsync(SkillDevelopmentPlan row, CancellationToken ct = default) =>
        await db.SkillDevelopmentPlans.AddAsync(row, ct);

    public Task UpdateDevelopmentPlanAsync(SkillDevelopmentPlan row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.SkillDevelopmentPlans.Update(row);
        return Task.CompletedTask;
    }

    public Task<List<DevelopmentMilestone>> ListMilestonesAsync(
        Guid orgId, Guid? planId = null, CancellationToken ct = default)
    {
        var q = db.DevelopmentMilestones.IgnoreQueryFilters().AsNoTracking().Where(m => m.OrgId == orgId);
        if (planId.HasValue) q = q.Where(m => m.PlanId == planId.Value);
        return q.OrderBy(m => m.DueDate ?? DateOnly.MaxValue).ThenBy(m => m.CreatedAtUtc).ThenBy(m => m.MilestoneId).ToListAsync(ct);
    }

    public Task<DevelopmentMilestone?> GetMilestoneAsync(Guid orgId, Guid milestoneId, CancellationToken ct = default) =>
        db.DevelopmentMilestones.IgnoreQueryFilters().FirstOrDefaultAsync(m => m.OrgId == orgId && m.MilestoneId == milestoneId, ct);

    public async Task AddMilestoneAsync(DevelopmentMilestone row, CancellationToken ct = default) =>
        await db.DevelopmentMilestones.AddAsync(row, ct);

    public Task UpdateMilestoneAsync(DevelopmentMilestone row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.DevelopmentMilestones.Update(row);
        return Task.CompletedTask;
    }

    // ---- Documents ----
    public Task<List<WorkforceDocument>> ListDocumentsAsync(
        Guid orgId, Guid? membershipId = null, CancellationToken ct = default)
    {
        var q = db.WorkforceDocuments.IgnoreQueryFilters().AsNoTracking().Where(d => d.OrgId == orgId);
        if (membershipId.HasValue) q = q.Where(d => d.MembershipId == membershipId.Value);
        return q.OrderByDescending(d => d.CreatedAtUtc).ThenBy(d => d.DocumentId).ToListAsync(ct);
    }

    public Task<WorkforceDocument?> GetDocumentAsync(Guid orgId, Guid documentId, CancellationToken ct = default) =>
        db.WorkforceDocuments.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(d => d.OrgId == orgId && d.DocumentId == documentId, ct);

    public async Task AddDocumentAsync(WorkforceDocument row, CancellationToken ct = default) =>
        await db.WorkforceDocuments.AddAsync(row, ct);

    // ---- Production facts ----
    public async Task<List<WorkforceTaskFactRow>> ListTaskFactsAsync(
        Guid orgId, Guid? branchId = null, IReadOnlyCollection<Guid>? membershipIds = null,
        DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null, CancellationToken ct = default)
    {
        var query =
            from t in db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            join c in db.Cases.IgnoreQueryFilters().AsNoTracking() on t.CaseId equals c.CaseId
            join pd0 in db.TaskPlanningDetails.IgnoreQueryFilters().AsNoTracking()
                on t.TaskId equals pd0.TaskId into pds
            from pd in pds.DefaultIfEmpty()
            where t.OrgId == orgId && c.OrgId == orgId
            select new { t, c, pd };
        if (branchId.HasValue) query = query.Where(x => x.c.BranchId == branchId.Value);
        if (membershipIds is not null)
        {
            var ids = membershipIds.ToList();
            query = query.Where(x => x.t.AssignedMembershipId != null && ids.Contains(x.t.AssignedMembershipId.Value));
        }
        if (fromUtc.HasValue)
            query = query.Where(x => (x.t.CompletedAtUtc == null || x.t.CompletedAtUtc >= fromUtc.Value));
        if (toUtc.HasValue)
            query = query.Where(x => x.t.CreatedAtUtc <= toUtc.Value || x.pd != null
                || (x.t.StartedAtUtc != null && x.t.StartedAtUtc <= toUtc.Value));
        var rows = await query.OrderBy(x => x.t.CreatedAtUtc).ThenBy(x => x.t.TaskId)
            .Take(5000).ToListAsync(ct);
        return rows.Select(x => new WorkforceTaskFactRow(
            x.t.TaskId, x.t.CaseId, x.c.CaseNumber, x.c.BranchId, x.t.Title,
            x.t.Kind.ToString(), x.t.Status.ToString(), x.t.Priority.ToString(),
            x.t.AssignedMembershipId, x.t.DueDate, x.t.RequiredSkillId, x.c.DueDate,
            x.t.CreatedAtUtc, x.t.StartedAtUtc, x.t.CompletedAtUtc,
            x.pd?.RequiredWorkcellId, x.pd?.RequiredEquipmentId,
            x.pd?.OperationKey, x.pd?.OperationName, x.pd?.PlannedMinutes)).ToList();
    }

    public async Task<List<WorkforceActualOperationRow>> ListActualOperationsAsync(
        Guid orgId, IReadOnlyCollection<Guid>? membershipIds, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken ct = default)
    {
        var query =
            from o in db.ProductionOperations.IgnoreQueryFilters().AsNoTracking()
            join t in db.ProductionTasks.IgnoreQueryFilters().AsNoTracking() on o.TaskId equals t.TaskId
            where o.OrgId == orgId && t.OrgId == orgId
                && o.StartedAtUtc != null && o.StartedAtUtc >= fromUtc && o.StartedAtUtc <= toUtc
            select new { o, t.CaseId };
        if (membershipIds is not null)
        {
            var ids = membershipIds.ToList();
            query = query.Where(x => x.o.OperatorMembershipId != null && ids.Contains(x.o.OperatorMembershipId.Value));
        }
        var rows = await query.OrderBy(x => x.o.StartedAtUtc).ThenBy(x => x.o.OperationId).Take(5000).ToListAsync(ct);
        return rows.Select(x => new WorkforceActualOperationRow(
            x.o.OperationId, x.o.TaskId, x.CaseId, x.o.Type, x.o.EquipmentId,
            x.o.OperatorMembershipId, x.o.StartedAtUtc, x.o.CompletedAtUtc,
            x.o.Status.ToString())).ToList();
    }

    public async Task AddAssignmentHistoryAsync(TechnicianAssignmentHistory row, CancellationToken ct = default) =>
        await db.TechnicianAssignmentHistories.AddAsync(row, ct);

    public Task<List<TechnicianAssignmentHistory>> ListAssignmentHistoryAsync(
        Guid orgId, Guid? membershipId = null, Guid? taskId = null, int take = 200, CancellationToken ct = default)
    {
        var q = db.TechnicianAssignmentHistories.IgnoreQueryFilters().AsNoTracking().Where(h => h.OrgId == orgId);
        if (membershipId.HasValue) q = q.Where(h => h.TechnicianMembershipId == membershipId.Value);
        if (taskId.HasValue) q = q.Where(h => h.TaskId == taskId.Value);
        return q.OrderByDescending(h => h.OccurredAtUtc).ThenByDescending(h => h.HistoryId)
            .Take(Math.Clamp(take, 1, 500)).ToListAsync(ct);
    }

    public Task<List<WorkforceScheduleRevalidation>> ListRevalidationsAsync(
        Guid orgId, string? status = null, Guid? membershipId = null, Guid? runId = null,
        int take = 200, CancellationToken ct = default)
    {
        var q = db.WorkforceScheduleRevalidations.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(r => r.Status == status);
        if (membershipId.HasValue) q = q.Where(r => r.MembershipId == membershipId.Value);
        if (runId.HasValue) q = q.Where(r => r.RunId == runId.Value);
        return q.OrderByDescending(r => r.DetectedAtUtc).ThenBy(r => r.RevalidationId)
            .Take(Math.Clamp(take, 1, 500)).ToListAsync(ct);
    }

    public Task<WorkforceScheduleRevalidation?> GetRevalidationAsync(Guid orgId, Guid revalidationId, CancellationToken ct = default) =>
        db.WorkforceScheduleRevalidations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.RevalidationId == revalidationId, ct);

    public async Task AddRevalidationAsync(WorkforceScheduleRevalidation row, CancellationToken ct = default) =>
        await db.WorkforceScheduleRevalidations.AddAsync(row, ct);

    public Task UpdateRevalidationAsync(WorkforceScheduleRevalidation row, CancellationToken ct = default)
    {
        if (db.Entry(row).State == EntityState.Detached) db.WorkforceScheduleRevalidations.Update(row);
        return Task.CompletedTask;
    }

    public async Task<List<Guid>> ListUserIdsForPermissionAsync(Guid orgId, string permission, CancellationToken ct = default) =>
        await (
            from m in db.Memberships.IgnoreQueryFilters().AsNoTracking()
            join g in db.MembershipRoleGrants.IgnoreQueryFilters().AsNoTracking() on m.MembershipId equals g.MembershipId
            join p in db.RolePermissions.IgnoreQueryFilters().AsNoTracking() on g.RoleId equals p.RoleId
            where m.OrgId == orgId && m.Status == MembershipStatus.Active && p.Permission == permission
            select m.UserId).Distinct().ToListAsync(ct);

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("The record changed concurrently; refresh and retry.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627))
        {
            throw new UniqueIndexConflictException(null, sql.Number, "A conflicting workforce record already exists.");
        }
        catch (Exception ex) when (ex.InnerException is SqlException sql && sql.Number == 1205)
        {
            throw new ConcurrencyConflictException("A concurrent operation deadlocked; retry.");
        }
    }
}
