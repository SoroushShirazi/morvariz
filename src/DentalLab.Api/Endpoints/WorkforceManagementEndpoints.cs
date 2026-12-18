// Module 06: Workforce & Skills Management API surface. All routes are
// organization-scoped, authenticated and tenant-isolated; services enforce
// fine-grained permissions and self-service boundaries.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using DentalLab.Application.Queue;
using DentalLab.Application.Workforce;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record DeclareCompetencyRequest(Guid SkillId, int? ClaimedLevelOrdinal, string? EvidenceNote, Guid? EvidenceDocumentId);
public sealed record CompetencyStatusRequest(string Status, string Reason);
public sealed record WorkcenterEndRequest(string? Note);

public static class WorkforceManagementEndpoints
{
    public static IEndpointRouteBuilder MapWorkforceManagement(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs/{orgId:guid}/workforce")
            .WithTags("Workforce Management").RequireAuthorization();

        // ---- Settings ----
        orgs.MapGet("/settings", async (Guid orgId, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetSettingsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceSettings").RequireAuthorization("perm:workforce.read");

        orgs.MapPut("/settings", async (Guid orgId, WorkforceSettingsInput dto, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateSettingsAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateWorkforceSettings").RequireAuthorization("perm:workforce.manage");

        // ---- Skill catalog / taxonomy / frameworks ----
        orgs.MapGet("/skills", async (Guid orgId, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListSkillsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListWorkforceSkills").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/skills/categories", async (Guid orgId, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListSkillCategoriesAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListSkillCategories").RequireAuthorization("perm:workforce.read");

        orgs.MapPost("/skills/categories", async (Guid orgId, SkillCategoryInput dto, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateSkillCategoryAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/skills/categories/{outcome.Value.CategoryId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateSkillCategory").RequireAuthorization("perm:workforce.skills.manage");

        orgs.MapPut("/skills/categories/{categoryId:guid}", async (Guid orgId, Guid categoryId, SkillCategoryInput dto, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateSkillCategoryAsync(ctx, categoryId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateSkillCategory").RequireAuthorization("perm:workforce.skills.manage");

        orgs.MapGet("/skills/{skillId:guid}", async (Guid orgId, Guid skillId, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetSkillAsync(ctx, skillId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceSkill").RequireAuthorization("perm:workforce.read");

        orgs.MapPost("/skills", async (Guid orgId, SkillCatalogCreateInput dto, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateSkillAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/skills/{outcome.Value.SkillId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateWorkforceSkill").RequireAuthorization("perm:workforce.skills.manage");

        orgs.MapPut("/skills/{skillId:guid}", async (Guid orgId, Guid skillId, SkillCatalogUpdateInput dto, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateSkillAsync(ctx, skillId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateWorkforceSkill").RequireAuthorization("perm:workforce.skills.manage");

        orgs.MapPatch("/skills/{skillId:guid}/status", async (Guid orgId, Guid skillId, SkillStatusInput dto, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SetSkillStatusAsync(ctx, skillId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SetWorkforceSkillStatus").RequireAuthorization("perm:workforce.skills.manage");

        orgs.MapGet("/skills/{skillId:guid}/versions", async (Guid orgId, Guid skillId, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListSkillVersionsAsync(ctx, skillId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListWorkforceSkillVersions").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/proficiency-frameworks", async (Guid orgId, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListFrameworksAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListProficiencyFrameworks").RequireAuthorization("perm:workforce.read");

        orgs.MapPost("/proficiency-frameworks", async (Guid orgId, ProficiencyFrameworkInput dto, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateFrameworkAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/proficiency-frameworks/{outcome.Value.FrameworkId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateProficiencyFramework").RequireAuthorization("perm:workforce.skills.manage");

        orgs.MapPut("/proficiency-frameworks/{frameworkId:guid}", async (Guid orgId, Guid frameworkId, ProficiencyFrameworkInput dto, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateFrameworkAsync(ctx, frameworkId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateProficiencyFramework").RequireAuthorization("perm:workforce.skills.manage");

        orgs.MapGet("/requirements", async (Guid orgId, bool? activeOnly, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListRequirementsAsync(ctx, activeOnly, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListQualificationRequirements").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/requirements/{requirementId:guid}", async (Guid orgId, Guid requirementId, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetRequirementAsync(ctx, requirementId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetQualificationRequirement").RequireAuthorization("perm:workforce.read");

        orgs.MapPost("/requirements", async (Guid orgId, QualificationRequirementInput dto, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateRequirementAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/requirements/{outcome.Value.RequirementId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateQualificationRequirement").RequireAuthorization("perm:workforce.skills.manage");

        orgs.MapPut("/requirements/{requirementId:guid}", async (Guid orgId, Guid requirementId, QualificationRequirementInput dto, WorkforceCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateRequirementAsync(ctx, requirementId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateQualificationRequirement").RequireAuthorization("perm:workforce.skills.manage");

        // ---- Certification type catalog ----
        orgs.MapGet("/certification-types", async (Guid orgId, bool? activeOnly, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListTypesAsync(ctx, activeOnly == true, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCertificationTypes").RequireAuthorization("perm:workforce.read");

        orgs.MapPost("/certification-types", async (Guid orgId, CertificationTypeInput dto, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateTypeAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/certification-types/{outcome.Value.CertificationTypeId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCertificationType").RequireAuthorization("perm:workforce.skills.manage");

        orgs.MapPut("/certification-types/{typeId:guid}", async (Guid orgId, Guid typeId, CertificationTypeInput dto, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateTypeAsync(ctx, typeId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCertificationType").RequireAuthorization("perm:workforce.skills.manage");

        // ---- Technician directory / profile ----
        orgs.MapGet("/technicians", async (
            Guid orgId, string? query, Guid? departmentId, Guid? teamId, Guid? workcellId, Guid? skillId,
            string? qualificationFilter, string? certificationFilter, string? availabilityFilter,
            string? status, string? sort, int? page, int? pageSize, Guid? branchId,
            TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetDirectoryAsync(ctx, query, departmentId, teamId, workcellId, skillId,
                qualificationFilter, certificationFilter, availabilityFilter, status, sort, page ?? 1, pageSize ?? 25, branchId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SearchWorkforceTechnicians").RequireAuthorization("perm:workforce.read");

        orgs.MapPost("/technicians", async (Guid orgId, TechnicianCreateProfileInput dto, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateProfileAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/technicians/{outcome.Value.MembershipId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateTechnicianProfile").RequireAuthorization("perm:workforce.manage");

        orgs.MapGet("/technicians/{membershipId:guid}", async (Guid orgId, Guid membershipId, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetProfileAsync(ctx, membershipId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetTechnicianProfile");

        orgs.MapPut("/technicians/{membershipId:guid}", async (Guid orgId, Guid membershipId, TechnicianProfileUpdateInput dto, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateProfileAsync(ctx, membershipId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateTechnicianProfile");

        orgs.MapPatch("/technicians/{membershipId:guid}/status", async (Guid orgId, Guid membershipId, TechnicianStatusInput dto, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SetStatusAsync(ctx, membershipId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SetTechnicianOperationalStatus").RequireAuthorization("perm:workforce.manage");

        orgs.MapGet("/technicians/{membershipId:guid}/history", async (Guid orgId, Guid membershipId, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetStatusHistoryAsync(ctx, membershipId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetTechnicianStatusHistory");

        orgs.MapGet("/technicians/{membershipId:guid}/work-centers", async (Guid orgId, Guid membershipId, bool? includeEnded, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListWorkcentersAsync(ctx, membershipId, includeEnded == true, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListTechnicianWorkCenters");

        orgs.MapPost("/technicians/{membershipId:guid}/work-centers", async (Guid orgId, Guid membershipId, TechnicianWorkcenterAssignInput dto, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AssignWorkcenterAsync(ctx, membershipId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/technicians/{membershipId}/work-centers/{outcome.Value.AssignmentId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AssignTechnicianWorkCenter").RequireAuthorization("perm:workforce.manage");

        orgs.MapDelete("/technicians/{membershipId:guid}/work-centers/{assignmentId:guid}", async (Guid orgId, Guid membershipId, Guid assignmentId, string? note, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.EndWorkcenterAssignmentAsync(ctx, membershipId, assignmentId, note, ct);
            return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
        }).WithName("EndTechnicianWorkCenterAssignment").RequireAuthorization("perm:workforce.manage");

        // ---- Organization units (departments/teams reuse existing org tables) ----
        orgs.MapGet("/org-units", async (Guid orgId, string? kind, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListOrgUnitsAsync(ctx, kind, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListWorkforceOrgUnits").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/departments", async (Guid orgId, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListOrgUnitsAsync(ctx, "Department", ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListWorkforceDepartments").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/teams", async (Guid orgId, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListOrgUnitsAsync(ctx, "Team", ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListWorkforceTeams").RequireAuthorization("perm:workforce.read");

        orgs.MapPost("/org-units", async (Guid orgId, WorkforceOrgUnitInput dto, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateOrgUnitAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/org-units/{outcome.Value.OrgUnitId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateWorkforceOrgUnit").RequireAuthorization("perm:workforce.manage");

        orgs.MapPut("/org-units/{unitId:guid}", async (Guid orgId, Guid unitId, WorkforceOrgUnitInput dto, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateOrgUnitAsync(ctx, unitId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateWorkforceOrgUnit").RequireAuthorization("perm:workforce.manage");

        orgs.MapPost("/org-units/{unitId:guid}/members", async (Guid orgId, Guid unitId, WorkforceOrgUnitMemberInput dto, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddOrgUnitMemberAsync(ctx, unitId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/org-units/{unitId}/members/{dto.MembershipId}", new { added = true }) : Fail(outcome.Error, http);
        }).WithName("AddWorkforceOrgUnitMember").RequireAuthorization("perm:workforce.manage");

        orgs.MapDelete("/org-units/{unitId:guid}/members/{membershipId:guid}", async (Guid orgId, Guid unitId, Guid membershipId, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RemoveOrgUnitMemberAsync(ctx, unitId, membershipId, ct);
            return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
        }).WithName("RemoveWorkforceOrgUnitMember").RequireAuthorization("perm:workforce.manage");

        orgs.MapGet("/work-cells", async (Guid orgId, TechnicianDirectoryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListWorkcellsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListWorkforceWorkCells").RequireAuthorization("perm:workforce.read");

        // ---- Competencies ----
        orgs.MapGet("/competencies/review-queue", async (Guid orgId, string? status, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListReviewQueueAsync(ctx, status, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCompetencyReviewQueue").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/technicians/{membershipId:guid}/competencies", async (Guid orgId, Guid membershipId, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListMemberCompetenciesAsync(ctx, membershipId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListTechnicianCompetencies");

        orgs.MapGet("/technicians/{membershipId:guid}/competencies/{skillId:guid}", async (Guid orgId, Guid membershipId, Guid skillId, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCompetencyAsync(ctx, membershipId, skillId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetTechnicianCompetency");

        orgs.MapPost("/technicians/{membershipId:guid}/competencies", async (Guid orgId, Guid membershipId, DeclareCompetencyRequest dto, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.DeclareAsync(ctx, membershipId, dto.SkillId,
                new CompetencyDeclarationInput(dto.ClaimedLevelOrdinal, dto.EvidenceNote, dto.EvidenceDocumentId), ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/technicians/{membershipId}/competencies/{dto.SkillId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("DeclareTechnicianCompetency");

        orgs.MapPost("/technicians/{membershipId:guid}/competencies/{skillId:guid}/submit", async (Guid orgId, Guid membershipId, Guid skillId, CompetencySubmitInput? dto, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitAsync(ctx, membershipId, skillId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitTechnicianCompetency");

        orgs.MapPost("/technicians/{membershipId:guid}/competencies/{skillId:guid}/request-evidence", async (Guid orgId, Guid membershipId, Guid skillId, CompetencyEvidenceRequestInput dto, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RequestEvidenceAsync(ctx, membershipId, skillId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RequestCompetencyEvidence").RequireAuthorization("perm:workforce.assess");

        orgs.MapPost("/technicians/{membershipId:guid}/competencies/{skillId:guid}/approve", async (Guid orgId, Guid membershipId, Guid skillId, CompetencyApproveInput dto, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveAsync(ctx, membershipId, skillId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveTechnicianCompetency").RequireAuthorization("perm:workforce.verify");

        orgs.MapPost("/technicians/{membershipId:guid}/competencies/{skillId:guid}/reject", async (Guid orgId, Guid membershipId, Guid skillId, CompetencyRejectInput dto, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RejectAsync(ctx, membershipId, skillId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectTechnicianCompetency").RequireAuthorization("perm:workforce.verify");

        orgs.MapPost("/technicians/{membershipId:guid}/competencies/{skillId:guid}/reassess", async (Guid orgId, Guid membershipId, Guid skillId, CompetencyReassessInput dto, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReassessAsync(ctx, membershipId, skillId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RequestCompetencyReassessment").RequireAuthorization("perm:workforce.assess");

        orgs.MapPost("/technicians/{membershipId:guid}/competencies/{skillId:guid}/status", async (Guid orgId, Guid membershipId, Guid skillId, CompetencyStatusRequest dto, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SetStatusAsync(ctx, membershipId, skillId, dto.Status, dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SetTechnicianCompetencyStatus").RequireAuthorization("perm:workforce.verify");

        // ---- Assessments ----
        orgs.MapGet("/assessments", async (Guid orgId, Guid? membershipId, Guid? assessorMembershipId, bool? pendingOnly, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAssessmentsAsync(ctx, membershipId, assessorMembershipId, pendingOnly, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListWorkforceAssessments");

        orgs.MapPost("/assessments", async (Guid orgId, CompetencyAssessmentCreateInput dto, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ScheduleAssessmentAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/assessments/{outcome.Value.AssessmentId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ScheduleWorkforceAssessment").RequireAuthorization("perm:workforce.assess");

        orgs.MapGet("/assessments/{assessmentId:guid}", async (Guid orgId, Guid assessmentId, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAssessmentAsync(ctx, assessmentId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceAssessment");

        orgs.MapPut("/assessments/{assessmentId:guid}", async (Guid orgId, Guid assessmentId, CompetencyAssessmentUpdateInput dto, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateAssessmentAsync(ctx, assessmentId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateWorkforceAssessment").RequireAuthorization("perm:workforce.assess");

        orgs.MapPost("/assessments/{assessmentId:guid}/complete", async (Guid orgId, Guid assessmentId, CompetencyAssessmentCompleteInput dto, WorkforceCompetencyService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CompleteAssessmentAsync(ctx, assessmentId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CompleteWorkforceAssessment").RequireAuthorization("perm:workforce.assess");

        // ---- Certifications ----
        orgs.MapGet("/certifications", async (Guid orgId, Guid? membershipId, string? status, bool? expiring, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, membershipId, status, expiring, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListTechnicianCertifications");

        orgs.MapGet("/certifications/expiring", async (Guid orgId, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, null, null, true, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListExpiringCertifications").RequireAuthorization("perm:workforce.read");

        orgs.MapPost("/certifications", async (Guid orgId, TechnicianCertificationCreateInput dto, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/certifications/{outcome.Value.CertificationId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateTechnicianCertification");

        orgs.MapGet("/certifications/{certificationId:guid}", async (Guid orgId, Guid certificationId, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, certificationId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetTechnicianCertification");

        orgs.MapPost("/certifications/{certificationId:guid}/submit", async (Guid orgId, Guid certificationId, TechnicianCertificationSubmitInput? dto, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitAsync(ctx, certificationId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitTechnicianCertification");

        orgs.MapPost("/certifications/{certificationId:guid}/verify", async (Guid orgId, Guid certificationId, TechnicianCertificationVerifyInput dto, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.VerifyAsync(ctx, certificationId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("VerifyTechnicianCertification").RequireAuthorization("perm:workforce.verify");

        orgs.MapPost("/certifications/{certificationId:guid}/reject", async (Guid orgId, Guid certificationId, TechnicianCertificationRejectInput dto, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RejectAsync(ctx, certificationId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectTechnicianCertification").RequireAuthorization("perm:workforce.verify");

        orgs.MapPost("/certifications/{certificationId:guid}/renew", async (Guid orgId, Guid certificationId, TechnicianCertificationRenewInput dto, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RenewAsync(ctx, certificationId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/certifications/{outcome.Value.CertificationId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RenewTechnicianCertification");

        orgs.MapPost("/certifications/{certificationId:guid}/status", async (Guid orgId, Guid certificationId, TechnicianCertificationStatusInput dto, WorkforceCertificationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SetStatusAsync(ctx, certificationId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SetTechnicianCertificationStatus").RequireAuthorization("perm:workforce.verify");

        // ---- Availability / shifts ----
        orgs.MapGet("/availability", async (Guid orgId, Guid? membershipId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, WorkforceAvailabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListRecordsAsync(ctx, membershipId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListWorkforceAvailability");

        orgs.MapGet("/availability/board", async (Guid orgId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, Guid? branchId, Guid? departmentId, Guid? workcellId, WorkforceAvailabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetBoardAsync(ctx, fromUtc, toUtc, branchId, departmentId, workcellId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceAvailabilityBoard").RequireAuthorization("perm:workforce.read");

        orgs.MapPost("/availability", async (Guid orgId, AvailabilityRequestInput dto, WorkforceAvailabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RequestAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/availability/{outcome.Value.AvailabilityId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RequestWorkforceAvailability");

        orgs.MapPut("/availability/{availabilityId:guid}", async (Guid orgId, Guid availabilityId, AvailabilityUpdateInput dto, WorkforceAvailabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateAsync(ctx, availabilityId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateWorkforceAvailability");

        orgs.MapPost("/availability/{availabilityId:guid}/approve", async (Guid orgId, Guid availabilityId, AvailabilityDecisionInput dto, WorkforceAvailabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveAsync(ctx, availabilityId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveWorkforceAvailability").RequireAuthorization("perm:workforce.availability.manage");

        orgs.MapPost("/availability/{availabilityId:guid}/reject", async (Guid orgId, Guid availabilityId, AvailabilityDecisionInput dto, WorkforceAvailabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RejectAsync(ctx, availabilityId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectWorkforceAvailability").RequireAuthorization("perm:workforce.availability.manage");

        orgs.MapGet("/technicians/{membershipId:guid}/availability", async (Guid orgId, Guid membershipId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, WorkforceAvailabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListRecordsAsync(ctx, membershipId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListTechnicianAvailability");

        orgs.MapGet("/technicians/{membershipId:guid}/shifts", async (Guid orgId, Guid membershipId, WorkforceAvailabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetShiftsAsync(ctx, membershipId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetTechnicianShifts");

        orgs.MapPut("/technicians/{membershipId:guid}/shifts", async (Guid orgId, Guid membershipId, WorkforceShiftAssignmentInput dto, WorkforceAvailabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SaveShiftsAsync(ctx, membershipId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SaveTechnicianShifts").RequireAuthorization("perm:workforce.availability.manage");

        // ---- Capacity / workload / assignments ----
        orgs.MapGet("/capacity", async (Guid orgId, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, WorkforceCapacityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCapacityAsync(ctx, branchId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceCapacity").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/capacity/by-work-center", async (Guid orgId, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, WorkforceCapacityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCapacityByWorkCenterAsync(ctx, branchId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceCapacityByWorkCenter").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/capacity/by-skill", async (Guid orgId, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, WorkforceCapacityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCapacityBySkillAsync(ctx, branchId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceCapacityBySkill").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/technicians/{membershipId:guid}/workload", async (Guid orgId, Guid membershipId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, WorkforceCapacityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetWorkloadAsync(ctx, membershipId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetTechnicianWorkload");

        orgs.MapGet("/assignments", async (Guid orgId, Guid? membershipId, Guid? taskId, WorkforceCapacityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAssignmentsAsync(ctx, membershipId, taskId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListWorkforceAssignments");

        orgs.MapGet("/assignments/history", async (Guid orgId, Guid? membershipId, Guid? taskId, WorkforceCapacityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAssignmentsAsync(ctx, membershipId, taskId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListWorkforceAssignmentHistory");

        orgs.MapGet("/assignments/{taskId:guid}/history", async (Guid orgId, Guid taskId, Guid? membershipId, WorkforceCapacityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAssignmentsAsync(ctx, membershipId, taskId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetAssignmentTaskHistory");

        // ---- Skill matrix / coverage / gaps / overview ----
        orgs.MapGet("/skill-matrix", async (
            Guid orgId, Guid? categoryId, Guid? skillId, Guid? departmentId, Guid? workcellId, Guid? membershipId,
            string? verificationState, int? minLevelOrdinal, bool? expiringSoon, int? page, int? pageSize,
            WorkforceIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetSkillMatrixAsync(ctx, categoryId, skillId, departmentId, workcellId,
                membershipId, verificationState, minLevelOrdinal, expiringSoon, page ?? 1, pageSize ?? 25, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceSkillMatrix").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/skill-gaps", async (Guid orgId, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, WorkforceIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetSkillGapsAsync(ctx, branchId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceSkillGaps").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/coverage", async (Guid orgId, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, WorkforceIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCoverageAsync(ctx, branchId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceCoverage").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/coverage/by-work-center", async (Guid orgId, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, WorkforceIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCoverageByWorkCenterAsync(ctx, branchId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceCoverageByWorkCenter").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/coverage/by-operation", async (Guid orgId, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, WorkforceIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCoverageByOperationAsync(ctx, branchId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceCoverageByOperation").RequireAuthorization("perm:workforce.read");

        orgs.MapGet("/overview", async (Guid orgId, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, WorkforceIntelligenceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetOverviewAsync(ctx, branchId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetWorkforceOverview").RequireAuthorization("perm:workforce.read");

        // ---- Development plans ----
        orgs.MapGet("/development-plans", async (Guid orgId, Guid? membershipId, Guid? branchId, SkillDevelopmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, membershipId, branchId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListSkillDevelopmentPlans");

        orgs.MapPost("/development-plans", async (Guid orgId, DevelopmentPlanCreateInput dto, SkillDevelopmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/development-plans/{outcome.Value.PlanId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateSkillDevelopmentPlan").RequireAuthorization("perm:workforce.development.manage");

        orgs.MapGet("/development-plans/{planId:guid}", async (Guid orgId, Guid planId, SkillDevelopmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, planId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetSkillDevelopmentPlan");

        orgs.MapPut("/development-plans/{planId:guid}", async (Guid orgId, Guid planId, DevelopmentPlanUpdateInput dto, SkillDevelopmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateAsync(ctx, planId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateSkillDevelopmentPlan").RequireAuthorization("perm:workforce.development.manage");

        orgs.MapPost("/development-plans/{planId:guid}/milestones", async (Guid orgId, Guid planId, DevelopmentMilestoneInput dto, SkillDevelopmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddMilestoneAsync(ctx, planId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/development-plans/{planId}/milestones/{outcome.Value.MilestoneId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AddDevelopmentPlanMilestone").RequireAuthorization("perm:workforce.development.manage");

        orgs.MapPut("/development-plans/milestones/{milestoneId:guid}", async (Guid orgId, Guid milestoneId, DevelopmentMilestoneUpdateInput dto, SkillDevelopmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateMilestoneAsync(ctx, milestoneId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateDevelopmentPlanMilestone").RequireAuthorization("perm:workforce.development.manage");

        // ---- Private documents ----
        orgs.MapGet("/technicians/{membershipId:guid}/documents", async (Guid orgId, Guid membershipId, WorkforceDocumentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, membershipId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListTechnicianDocuments");

        orgs.MapPost("/technicians/{membershipId:guid}/documents", async (Guid orgId, Guid membershipId, HttpContext http, WorkforceDocumentService service, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!http.Request.HasFormContentType) return Fail(DomainErrors.Validation("Multipart form data is required."), http);
            var form = await http.Request.ReadFormAsync(ct);
            var file = form.Files.FirstOrDefault();
            if (file is null || file.Length == 0) return Fail(DomainErrors.Validation("A document file is required."), http);
            var kind = form["kind"].FirstOrDefault() ?? "Other";
            Guid? linkedEntityId = Guid.TryParse(form["linkedEntityId"].FirstOrDefault(), out var lid) ? lid : null;
            await using var stream = file.OpenReadStream();
            var outcome = await service.UploadAsync(ctx, membershipId, kind, file.FileName, file.ContentType, stream, linkedEntityId, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/workforce/documents/{outcome.Value.DocumentId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UploadTechnicianDocument");

        orgs.MapGet("/documents/{documentId:guid}", async (Guid orgId, Guid documentId, WorkforceDocumentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, documentId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetTechnicianDocument");

        orgs.MapGet("/documents/{documentId:guid}/download", async (Guid orgId, Guid documentId, WorkforceDocumentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.DownloadAsync(ctx, documentId, ct);
            if (outcome.IsFailure) return Fail(outcome.Error, http);
            var file = outcome.Value;
            return Results.File(file.Content, file.ContentType, fileDownloadName: file.FileName);
        }).WithName("DownloadTechnicianDocument");

        // ---- Eligibility / integration-facing evaluation ----
        orgs.MapPost("/eligibility/evaluate", async (Guid orgId, EligibilityCheckInput dto, WorkforceEligibilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.EvaluateAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("EvaluateTechnicianEligibility");

        orgs.MapGet("/technicians/{membershipId:guid}/eligibility", async (
            Guid orgId, Guid membershipId, Guid? taskId, string? operationKey, string? operationName,
            Guid? workcellId, Guid? equipmentId, string? requiredOperation, DateTimeOffset? fromUtc,
            DateTimeOffset? toUtc, WorkforceEligibilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.EvaluateAsync(ctx, new EligibilityCheckInput(
                membershipId, taskId, operationKey, operationName, workcellId, equipmentId, requiredOperation, fromUtc, toUtc), ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetTechnicianEligibility");

        // ---- Schedule revalidation markers ----
        orgs.MapGet("/schedule-revalidations", async (Guid orgId, string? status, Guid? membershipId, Guid? runId, WorkforceRevalidationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, status, membershipId, runId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListWorkforceScheduleRevalidations").RequireAuthorization("perm:workforce.read");

        orgs.MapPost("/schedule-revalidations/{revalidationId:guid}/resolve", async (Guid orgId, Guid revalidationId, WorkforceRevalidationResolveInput dto, WorkforceRevalidationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ResolveAsync(ctx, revalidationId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ResolveWorkforceScheduleRevalidation").RequireAuthorization("perm:workforce.manage");

        // ---- Maintenance sweep (synchronous + background job) ----
        orgs.MapPost("/maintenance/scan", async (Guid orgId, WorkforceMaintenanceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!ctx.Has("workforce.manage")) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ScanAsync(ctx.OrgId, ctx.MembershipId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ScanWorkforceMaintenance").RequireAuthorization("perm:workforce.manage");

        orgs.MapPost("/maintenance/scan-job", async (Guid orgId, IJobQueue queue, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!ctx.Has("workforce.manage")) return Fail(DomainErrors.Forbidden(), http);
            var payload = System.Text.Json.JsonSerializer.Serialize(new { orgId, actorMembershipId = ctx.MembershipId });
            var enqueued = await queue.EnqueueAsync(new JobRequest(
                WorkforceJobTypes.MaintenanceScan, payload, ctx.OrgId,
                $"workforce-maintenance:{ctx.OrgId:N}:{DateTimeOffset.UtcNow:yyyyMMddHH}",
                Priority: 40), ct);
            return enqueued.IsSuccess ? Results.Accepted($"/api/v1/orgs/{orgId}/workforce/maintenance/scan-job", new { jobId = enqueued.Value }) : Fail(enqueued.Error, http);
        }).WithName("EnqueueWorkforceMaintenanceScan").RequireAuthorization("perm:workforce.manage");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);
    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
