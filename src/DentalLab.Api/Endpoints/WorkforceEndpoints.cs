// Batch91: workforce academy endpoints. Writes need users.manage; reads
// users.read. Self-declaration never verifies; decisions are human.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Workforce;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record DeclareSkillRequest(Guid MembershipId, Guid SkillId, string? Detail);
public sealed record CreateCourseRequest(string Title, string? Description);
public sealed record AddCourseRevisionRequest(string Title, string? Body, Guid? ProcedureDocId, int? ProcedureRevision);
public sealed record SetCourseStatusRequest(string Status);
public sealed record EnrollRequest(Guid MembershipId);
public sealed record SetEnrollmentStatusRequest(string Status);
public sealed record CreateAssessmentRequest(Guid MembershipId, Guid? SkillId, string Kind, Guid AssessorMembershipId, Guid? CourseId, Guid? EnrollmentId, Guid? ProcedureDocId, int? ProcedureRevision, Guid? EquipmentId, string? Evidence);
public sealed record DecideAssessmentRequest(string Result);
public sealed record AuthorizeEquipmentRequest(Guid MembershipId, Guid EquipmentId, string Operation, string? Scope, string Evidence, DateTimeOffset? ValidUntilUtc);
public sealed record SetAuthorizationStatusRequest(string Status);
public sealed record AcknowledgeProcedureRequest(Guid MembershipId, Guid DocId, int RevisionNumber, bool Required);
public sealed record CreateRequirementRequest(Guid? SkillId, Guid? ProcedureDocId, Guid? EquipmentId, Guid? CourseId, string Source, bool IsMandatory, string Reason);

public static class WorkforceEndpoints
{
    public static IEndpointRouteBuilder MapWorkforce(this IEndpointRouteBuilder app)
    {
        var members = app.MapGroup("/api/v1/members").WithTags("Academy").RequireAuthorization();
        var wf = app.MapGroup("/api/v1/workforce").WithTags("Academy").RequireAuthorization();

        members.MapGet("/{id:guid}/skill-evidence", async (
                Guid id, SkillEvidenceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListForMemberAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListSkillEvidence").RequireAuthorization("perm:users.read");

        members.MapPost("/{id:guid}/skill-declarations", async (
                Guid id, DeclareSkillRequest dto, SkillEvidenceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DeclareAsync(ctx, dto.MembershipId == Guid.Empty ? id : dto.MembershipId, dto.SkillId, dto.Detail, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/members/{id}/skill-evidence/{outcome.Value.EvidenceId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("DeclareSkill").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<DeclareSkillRequest>>();

        wf.MapGet("/courses", async (
                TrainingCourseService service, HttpContext http,
                string? q = null, string? status = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SearchAsync(ctx, q, status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SearchCourses").RequireAuthorization("perm:users.read");

        wf.MapPost("/courses", async (
                CreateCourseRequest dto, TrainingCourseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, dto.Title, dto.Description, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/workforce/courses/{outcome.Value.CourseId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateCourse").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<CreateCourseRequest>>();

        wf.MapPost("/courses/{id:guid}/revisions", async (
                Guid id, AddCourseRevisionRequest dto, TrainingCourseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddRevisionAsync(ctx, id, dto.Title, dto.Body, dto.ProcedureDocId, dto.ProcedureRevision, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/workforce/courses/{id}/revisions/{outcome.Value.RevisionNumber}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AddCourseRevision").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<AddCourseRevisionRequest>>();

        wf.MapPost("/courses/{id:guid}/status", async (
                Guid id, SetCourseStatusRequest dto, TrainingCourseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetStatusAsync(ctx, id, dto.Status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetCourseStatus").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<SetCourseStatusRequest>>();

        members.MapGet("/{id:guid}/enrollments", async (
                Guid id, EnrollmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListForMemberAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListEnrollments").RequireAuthorization("perm:users.read");

        wf.MapPost("/courses/{id:guid}/enrollments", async (
                Guid id, EnrollRequest dto, EnrollmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.EnrollAsync(ctx, id, dto.MembershipId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/workforce/enrollments/{outcome.Value.EnrollmentId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("EnrollMember").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<EnrollRequest>>();

        wf.MapPost("/enrollments/{id:guid}/status", async (
                Guid id, SetEnrollmentStatusRequest dto, EnrollmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetStatusAsync(ctx, id, dto.Status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetEnrollmentStatus").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<SetEnrollmentStatusRequest>>();

        members.MapGet("/{id:guid}/assessments", async (
                Guid id, AssessmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListForMemberAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListAssessments").RequireAuthorization("perm:users.read");

        wf.MapGet("/assessments", async (
                bool? pendingOnly, AssessmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, pendingOnly == true, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListOrgAssessments").RequireAuthorization("perm:users.read");

        wf.MapPost("/assessments", async (
                CreateAssessmentRequest dto, AssessmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, dto.MembershipId, dto.SkillId, dto.Kind,
                    dto.AssessorMembershipId, dto.CourseId, dto.EnrollmentId, dto.ProcedureDocId,
                    dto.ProcedureRevision, dto.EquipmentId, dto.Evidence, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/workforce/assessments/{outcome.Value.AssessmentId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateAssessment").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<CreateAssessmentRequest>>();

        wf.MapPost("/assessments/{id:guid}/decision", async (
                Guid id, DecideAssessmentRequest dto, AssessmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DecideAsync(ctx, id, dto.Result, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DecideAssessment").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<DecideAssessmentRequest>>();

        members.MapGet("/{id:guid}/equipment-authorizations", async (
                Guid id, EquipmentAuthorizationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListForMemberAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListEquipmentAuthorizations").RequireAuthorization("perm:users.read");

        wf.MapPost("/equipment-authorizations", async (
                AuthorizeEquipmentRequest dto, EquipmentAuthorizationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AuthorizeAsync(ctx, dto.MembershipId, dto.EquipmentId,
                    dto.Operation, dto.Scope, dto.Evidence, dto.ValidUntilUtc, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/workforce/equipment-authorizations/{outcome.Value.AuthorizationId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AuthorizeEquipment").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<AuthorizeEquipmentRequest>>();

        wf.MapPost("/equipment-authorizations/{id:guid}/status", async (
                Guid id, SetAuthorizationStatusRequest dto, EquipmentAuthorizationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetStatusAsync(ctx, id, dto.Status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetAuthorizationStatus").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<SetAuthorizationStatusRequest>>();

        members.MapGet("/{id:guid}/procedure-acknowledgments", async (
                Guid id, ProcedureAcknowledgmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListForMemberAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListAcknowledgments").RequireAuthorization("perm:users.read");

        wf.MapPost("/procedure-acknowledgments", async (
                AcknowledgeProcedureRequest dto, ProcedureAcknowledgmentService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AcknowledgeAsync(ctx, dto.MembershipId, dto.DocId, dto.RevisionNumber, dto.Required, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/workforce/acknowledgments/{outcome.Value.DocId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AcknowledgeProcedure").RequireAuthorization("perm:users.read")
            .AddEndpointFilter<ValidationFilter<AcknowledgeProcedureRequest>>();

        wf.MapGet("/requirements", async (
                TrainingRequirementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListActiveAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListRequirements").RequireAuthorization("perm:users.read");

        wf.MapPost("/requirements", async (
                CreateRequirementRequest dto, TrainingRequirementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, dto.SkillId, dto.ProcedureDocId, dto.EquipmentId,
                    dto.CourseId, dto.Source, dto.IsMandatory, dto.Reason, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/workforce/requirements/{outcome.Value.RequirementId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateRequirement").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<CreateRequirementRequest>>();

        wf.MapGet("/tasks/{taskId:guid}/eligibility/{membershipId:guid}", async (
                Guid taskId, Guid membershipId, AssignmentEligibilityService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CheckTaskAsync(ctx, taskId, membershipId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("TaskEligibility").RequireAuthorization("perm:tasks.read");

        wf.MapGet("/team", async (
                TeamCapabilityService service, HttpContext http,
                Guid? branchId = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetTeamAsync(ctx, branchId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("TeamCapability").RequireAuthorization("perm:users.read");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
