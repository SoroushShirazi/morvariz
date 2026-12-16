// M06: case endpoints. Every route is authenticated; mutations additionally require
// case permissions (perm:* policies) AND service-level actor checks (defense in depth).
// Path orgIds that disagree with the caller's membership org are rejected before touching services.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DomainErrors = DentalLab.Domain.Common.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Cases;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Cases;
using DentalLab.Application.Common;
using DentalLab.Domain.Common;

namespace DentalLab.Api.Endpoints;

public static class CaseEndpoints
{
    public static IEndpointRouteBuilder MapCases(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Cases").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/cases", async (
                Guid orgId, CaseService service, HttpContext http, CancellationToken ct,
                string? q = null, string? status = null, string? priority = null, Guid? clinicId = null,
                string? includeClosed = null, string sort = "due", int page = 1, int pageSize = 50,
                string? assignedTo = null, string? due = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!Query.BoolQuery.TryParse(includeClosed, false, out var includeClosedValue))
                    return Fail(DomainErrors.Validation("includeClosed must be true, false, 1, or 0."), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var query = new Cases.CaseQuery(q, status, priority, clinicId, includeClosedValue, sort,
                    page, pageSize, assignedTo, due);
                var outcome = await service.SearchAsync(ctx, query.Q, query.Status, query.Priority,
                    query.ClinicId, query.IncludeClosed, query.Sort, query.Page, query.PageSize,
                    query.AssignedTo, query.Due, ct);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchCases").RequireAuthorization("perm:cases.read")
            .AddEndpointFilter<ValidationFilter<Cases.CaseQuery>>();

        // Org-level task queue: same filters as the case queue, tasks.read permission.
        orgs.MapGet("/{orgId:guid}/tasks", async (
                Guid orgId, ProductionService service, HttpContext http, CancellationToken ct,
                Guid? caseId = null, string? assignedTo = null, string? status = null, string? kind = null,
                string? overdueOnly = null, string? priority = null, string? sort = null,
                string? undatedOnly = null, int page = 1, int pageSize = 50, string? q = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!Query.BoolQuery.TryParse(overdueOnly, false, out var overdueOnlyValue))
                    return Fail(DomainErrors.Validation("overdueOnly must be true, false, 1, or 0."), http);
                if (!Query.BoolQuery.TryParse(undatedOnly, false, out var undatedOnlyValue))
                    return Fail(DomainErrors.Validation("undatedOnly must be true, false, 1, or 0."), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.SearchTasksAsync(ctx, caseId, assignedTo, status, kind, overdueOnlyValue, priority, sort,
                    page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize, ct, undatedOnlyValue,
                    query: q);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items.Select(ToTaskEntityDto), outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchTasks").RequireAuthorization("perm:tasks.read");

        // M38: saved task-queue views — private per membership, tasks.read permission.
        orgs.MapGet("/{orgId:guid}/task-views", async (
                Guid orgId, TaskSavedViewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess
                    ? Results.Ok(outcome.Value.Select(ToTaskViewDto))
                    : Fail(outcome.Error, http);
            })
            .WithName("ListTaskViews").RequireAuthorization("perm:tasks.read");

        orgs.MapPost("/{orgId:guid}/task-views", async (
                Guid orgId, Cases.CreateTaskViewRequest dto, TaskSavedViewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx,
                    new TaskViewInput(dto.Name, dto.AssignedTo, dto.Status, dto.OverdueOnly), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/task-views/{outcome.Value.ViewId}",
                        ToTaskViewDto(outcome.Value))
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateTaskView").RequireAuthorization("perm:tasks.read")
            .AddEndpointFilter<ValidationFilter<Cases.CreateTaskViewRequest>>();

        orgs.MapPut("/{orgId:guid}/task-views/{viewId:guid}", async (
                Guid orgId, Guid viewId, Cases.UpdateTaskViewRequest dto, TaskSavedViewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.UpdateAsync(ctx, viewId,
                    new TaskViewInput(dto.Name, dto.AssignedTo, dto.Status, dto.OverdueOnly), ct);
                return outcome.IsSuccess ? Results.Ok(ToTaskViewDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("UpdateTaskView").RequireAuthorization("perm:tasks.read")
            .AddEndpointFilter<ValidationFilter<Cases.UpdateTaskViewRequest>>();

        orgs.MapDelete("/{orgId:guid}/task-views/{viewId:guid}", async (
                Guid orgId, Guid viewId, TaskSavedViewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.DeleteAsync(ctx, viewId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("DeleteTaskView").RequireAuthorization("perm:tasks.read");

        // G37: org-level service desk (support.manage; same filter shape as tasks).
        orgs.MapGet("/{orgId:guid}/tickets", async (
                Guid orgId, SupportDeskService service, HttpContext http, CancellationToken ct,
                Guid? caseId = null, Guid? clinicId = null, string? owner = null,
                string? status = null, string? category = null, string? priority = null,
                string? overdueOnly = null, string? q = null, int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!Query.BoolQuery.TryParse(overdueOnly, false, out var overdueOnlyValue))
                    return Fail(DomainErrors.Validation("overdueOnly must be true, false, 1, or 0."), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var query = new Cases.TicketQuery(caseId, clinicId, owner, status, category,
                    priority, overdueOnlyValue, page, pageSize, q);
                var outcome = await service.SearchAsync(ctx, query.CaseId, query.ClinicId, query.Owner,
                    query.Status, query.Category, query.Priority, query.OverdueOnly,
                    query.Page, query.PageSize, ct, query.Q);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items.Select(ToTicketEntityDto), outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchTickets").RequireAuthorization("perm:support.manage")
            .AddEndpointFilter<ValidationFilter<Cases.TicketQuery>>();

        // G15: quality summary over recent inspections (rule-based rates).
        orgs.MapGet("/{orgId:guid}/quality/summary", async (
                Guid orgId, ProductionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.QualitySummaryAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("QualitySummary").RequireAuthorization("perm:quality.read");

        // Phase 41: accepted cases with zero recorded inspections (QC queue).
        orgs.MapGet("/{orgId:guid}/quality/pending-inspections", async (
                Guid orgId, ProductionService service, HttpContext http, CancellationToken ct,
                int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.PendingInspectionsAsync(ctx, page, pageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("QualityPendingInspections").RequireAuthorization("perm:quality.read");

        // Phase 67: dashboard inflow/completion over trailing UTC days,
        // aggregated from immutable history events (not sampled audit reads).
        orgs.MapGet("/{orgId:guid}/dashboard/case-flow", async (
                Guid orgId, CaseService service, HttpContext http, CancellationToken ct,
                int days = 30) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CaseFlowAsync(ctx, days, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DashboardCaseFlow").RequireAuthorization("perm:cases.read");

        // Batch83: bounded operational metrics (documented per-unit counts only).
        orgs.MapGet("/{orgId:guid}/operations/metrics", async (
                Guid orgId, CaseOperationsService ops, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await ops.GetMetricsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("OperationsMetrics").RequireAuthorization("perm:cases.read");

        orgs.MapPost("/{orgId:guid}/cases", async (
                Guid orgId, Cases.CreateCaseRequest dto, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var idempotencyKey = http.Request.Headers.TryGetValue("Idempotency-Key", out var keyValues)
                    ? keyValues.ToString() : null;
                var outcome = await service.CreateAsync(ctx, dto.ClinicId, dto.DentistId, dto.PatientRef,
                    dto.Priority, dto.DueDate, dto.Notes,
                    dto.Lines.Select(l => new CaseLineInput(l.CatalogItemId, l.Tooth, l.Shade,
                        l.Material, l.Quantity, l.Notes, l.ShadeSystem, l.ImplantSystem,
                        l.ImplantComponentRef, l.ProsthesisGroupId, l.UnitRole)).ToList(), dto.BranchId, idempotencyKey, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                var body = new { caseId = outcome.Value.CaseId, duplicateWarnings = outcome.Value.Warnings };
                return outcome.Value.Replay
                    ? Results.Ok(body)
                    : Results.Created($"/api/v1/cases/{outcome.Value.CaseId}", body);
            })
            .WithName("CreateCase").RequireAuthorization("perm:cases.create")
            .AddEndpointFilter<ValidationFilter<Cases.CreateCaseRequest>>();

        var cases = app.MapGroup("/api/v1/cases").WithTags("Cases").RequireAuthorization();

        cases.MapGet("/{id:guid}", async (
                Guid id, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetCase").RequireAuthorization("perm:cases.read");

        cases.MapGet("/{id:guid}/lines", async (
                Guid id, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListLinesAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseLines").RequireAuthorization("perm:cases.read");

        // Add one treatment line to a draft case (the case is the laboratory order in this domain).
        cases.MapPost("/{id:guid}/lines", async (
                Guid id, CaseLineRequest dto, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddLineAsync(ctx, id,
                    new CaseLineInput(dto.CatalogItemId, dto.Tooth, dto.Shade, dto.Material, dto.Quantity, dto.Notes,
                        dto.ShadeSystem, dto.ImplantSystem, dto.ImplantComponentRef, dto.ProsthesisGroupId, dto.UnitRole), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/cases/{id}/lines/{outcome.Value.CaseLineId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AddCaseLine").RequireAuthorization("perm:cases.update");

        cases.MapGet("/{id:guid}/notes", async (
                Guid id, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListNotesAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseNotes").RequireAuthorization("perm:cases.read");

        cases.MapPost("/{id:guid}/notes", async (
                Guid id, CaseNoteRequest dto, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddNoteAsync(ctx, id, dto.Body, dto.Kind, dto.ReplyToNoteId, dto.AttachmentAssetId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/cases/{id}/notes/{outcome.Value.CaseNoteId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AddCaseNote").RequireAuthorization("perm:cases.update")
            .AddEndpointFilter<ValidationFilter<CaseNoteRequest>>();

        // G09-S2: design approvals — decisions bind exact asset versions
        // (REQ-DSN-01), history is immutable (REQ-DSN-03), the pin is explicit.
        cases.MapGet("/{id:guid}/approvals", async (
                Guid id, DesignApprovalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListDesignApprovals").RequireAuthorization("perm:cases.read");

        cases.MapPost("/{id:guid}/approvals", async (
                Guid id, ApproveDesignRequest dto, DesignApprovalService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ApproveAsync(ctx, id, dto.AssetId, dto.Decision, dto.Reason, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/cases/{id}/approvals/{outcome.Value.ApprovalId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("ApproveDesign").RequireAuthorization("perm:cases.update")
            .AddEndpointFilter<ValidationFilter<ApproveDesignRequest>>();

        cases.MapPost("/{id:guid}/approvals/pin", async (
                Guid id, PinDesignRequest dto, DesignApprovalService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PinAsync(ctx, id, dto.ApprovalId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("PinDesignApproval").RequireAuthorization("perm:cases.update")
            .AddEndpointFilter<ValidationFilter<PinDesignRequest>>();

        cases.MapPost("/{id:guid}/approvals/unpin", async (
                Guid id, DesignApprovalService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UnpinAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("UnpinDesignApproval").RequireAuthorization("perm:cases.update");

        // G09-S3: revision requests — version-anchored review text with an
        // explicit lifecycle (Open → Resolved | Rejected, terminal, no reopen).
        cases.MapGet("/{id:guid}/revision-requests", async (
                Guid id, DesignRevisionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListRevisionRequests").RequireAuthorization("perm:cases.read");

        cases.MapPost("/{id:guid}/revision-requests", async (
                Guid id, CreateRevisionRequest dto, DesignRevisionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, id, dto.AssetId, dto.Body, dto.Tooth, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/cases/{id}/revision-requests/{outcome.Value.RequestId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateRevisionRequest").RequireAuthorization("perm:cases.update")
            .AddEndpointFilter<ValidationFilter<CreateRevisionRequest>>();

        cases.MapPost("/{id:guid}/revision-requests/{requestId:guid}/resolve", async (
                Guid id, Guid requestId, ResolveRevisionRequest dto, DesignRevisionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ResolveAsync(ctx, id, requestId, dto.ResolutionNote, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ResolveRevisionRequest").RequireAuthorization("perm:cases.update")
            .AddEndpointFilter<ValidationFilter<ResolveRevisionRequest>>();

        cases.MapPost("/{id:guid}/revision-requests/{requestId:guid}/reject", async (
                Guid id, Guid requestId, ResolveRevisionRequest dto, DesignRevisionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RejectAsync(ctx, id, requestId, dto.ResolutionNote, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RejectRevisionRequest").RequireAuthorization("perm:cases.update")
            .AddEndpointFilter<ValidationFilter<ResolveRevisionRequest>>();

        cases.MapGet("/{id:guid}/revisions", async (
                Guid id, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListRevisionsAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseRevisions").RequireAuthorization("perm:cases.read");

        cases.MapGet("/{id:guid}/events", async (
                Guid id, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListEventsAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseEvents").RequireAuthorization("perm:cases.read");

        // Deterministic readiness checks over persisted data (no AI, no clinical judgement).
        cases.MapGet("/{id:guid}/preflight", async (
                Guid id, CasePreflightService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.EvaluateAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CasePreflight").RequireAuthorization("perm:cases.read");

        // FDI chart derived from persisted lines (no chart table, no invented findings).
        cases.MapGet("/{id:guid}/chart", async (
                Guid id, CaseChartService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CaseChart").RequireAuthorization("perm:cases.read");

        cases.MapPost("/{id:guid}/submit", async (
                Guid id, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SubmitAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SubmitCase").RequireAuthorization("perm:cases.update");

        cases.MapPost("/{id:guid}/accept", async (
                Guid id, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AcceptAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("AcceptCase").RequireAuthorization("perm:orders.approve");

        cases.MapPost("/{id:guid}/reject", async (
                Guid id, Cases.CaseActionRequest dto, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RejectAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RejectCase").RequireAuthorization("perm:orders.approve")
            .AddEndpointFilter<ValidationFilter<Cases.CaseActionRequest>>();

        cases.MapPost("/{id:guid}/revise", async (
                Guid id, Cases.ReviseCaseRequest dto, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReviseAsync(ctx, id, dto.Reason, dto.Notes,
                    dto.DueDate, dto.Priority, dto.DentistId, ct, dto.ExpectedRowVersion);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ReviseCase").RequireAuthorization("perm:cases.update")
            .AddEndpointFilter<ValidationFilter<Cases.ReviseCaseRequest>>();

        cases.MapPut("/{id:guid}/draft", async (
                Guid id, Cases.UpdateDraftRequest dto, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateDraftAsync(ctx, id, dto.PatientRef, dto.Priority,
                    dto.DueDate, dto.Notes, dto.DentistId,
                    dto.Lines.Select(l => new CaseLineInput(l.CatalogItemId, l.Tooth, l.Shade,
                        l.Material, l.Quantity, l.Notes, l.ShadeSystem, l.ImplantSystem,
                        l.ImplantComponentRef, l.ProsthesisGroupId, l.UnitRole)).ToList(),
                    ct, dto.ExpectedRowVersion);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("UpdateDraft").RequireAuthorization("perm:cases.update")
            .AddEndpointFilter<ValidationFilter<Cases.UpdateDraftRequest>>();

        cases.MapPost("/{id:guid}/cancel", async (
                Guid id, Cases.CaseActionRequest dto, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelCase").RequireAuthorization("perm:cases.cancel")
            .AddEndpointFilter<ValidationFilter<Cases.CaseActionRequest>>();

        cases.MapPost("/{id:guid}/lines/{lineId:guid}/cancel", async (
                Guid id, Guid lineId, Cases.CaseActionRequest dto, CaseService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelLineAsync(ctx, id, lineId, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelCaseLine").RequireAuthorization("perm:cases.cancel")
            .AddEndpointFilter<ValidationFilter<Cases.CaseActionRequest>>();

        cases.MapPost("/{id:guid}/complete", async (
                Guid id, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CompleteAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("CompleteCase").RequireAuthorization("perm:cases.update");

        cases.MapPost("/{id:guid}/assign", async (
                Guid id, Cases.AssignCaseRequest dto, CaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AssignAsync(ctx, id, dto.MembershipId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("AssignCase").RequireAuthorization("perm:cases.assign")
            .AddEndpointFilter<ValidationFilter<Cases.AssignCaseRequest>>();

        // ---- M08 production: tasks bound to cases, QC inspections, rework ----

        cases.MapGet("/{id:guid}/tasks", async (
                Guid id, ProductionService service, HttpContext http, CancellationToken ct,
                string? assignedTo = null, string? status = null, string? kind = null,
                string? overdueOnly = null, string? priority = null, string? sort = null,
                string? undatedOnly = null, int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                if (!Query.BoolQuery.TryParse(overdueOnly, false, out var overdueOnlyValue))
                    return Fail(DomainErrors.Validation("overdueOnly must be true, false, 1, or 0."), http);
                if (!Query.BoolQuery.TryParse(undatedOnly, false, out var undatedOnlyValue))
                    return Fail(DomainErrors.Validation("undatedOnly must be true, false, 1, or 0."), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.SearchTasksAsync(ctx, id, assignedTo, status, kind, overdueOnlyValue, priority, sort,
                    page, pageSize, ct, undatedOnlyValue);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items.Select(ToTaskEntityDto), outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("ListCaseTasks").RequireAuthorization("perm:tasks.read");

        cases.MapPost("/{id:guid}/tasks", async (
                Guid id, Cases.CreateTaskRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateTaskAsync(ctx, id,
                    new TaskInput(dto.Title, dto.Notes, dto.AssignedMembershipId, dto.DueDate, dto.RequiredSkillId, dto.Priority), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/tasks/{outcome.Value.TaskId}", ToTaskDto(outcome.Value))
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateCaseTask").RequireAuthorization("perm:tasks.create")
            .AddEndpointFilter<ValidationFilter<Cases.CreateTaskRequest>>();

        // G37: case-scoped service-desk tickets (support.manage).
        cases.MapGet("/{id:guid}/tickets", async (
                Guid id, SupportDeskService service, HttpContext http, CancellationToken ct,
                string? owner = null, string? status = null, string? category = null,
                string? priority = null, string? overdueOnly = null,
                int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                if (!Query.BoolQuery.TryParse(overdueOnly, false, out var overdueOnlyValue))
                    return Fail(DomainErrors.Validation("overdueOnly must be true, false, 1, or 0."), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.SearchAsync(ctx, id, null, owner, status, category,
                    priority, overdueOnlyValue, page,
                    pageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items.Select(ToTicketEntityDto), outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("ListCaseTickets").RequireAuthorization("perm:support.manage");

        cases.MapPost("/{id:guid}/tickets", async (
                Guid id, Cases.CreateTicketRequest dto, SupportDeskService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, id,
                    new TicketInput(dto.Category, dto.Priority, dto.Title, dto.Description,
                        dto.OwnerMembershipId, dto.ShipmentId, dto.DueDate), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/tickets/{outcome.Value.TicketId}", ToTicketDto(outcome.Value))
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateCaseTicket").RequireAuthorization("perm:support.manage")
            .AddEndpointFilter<ValidationFilter<Cases.CreateTicketRequest>>();

        cases.MapGet("/{id:guid}/inspections", async (
                Guid id, ProductionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListInspectionsAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseInspections").RequireAuthorization("perm:quality.read");

        // G40: case feedback (submit needs cases.update; reads need cases.read).
        cases.MapGet("/{id:guid}/feedback", async (
                Guid id, Application.Feedback.FeedbackService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListByCaseAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseFeedback").RequireAuthorization("perm:cases.read");

        cases.MapPost("/{id:guid}/feedback", async (
                Guid id, Feedback.SubmitFeedbackRequest dto, Application.Feedback.FeedbackService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SubmitAsync(ctx, id, dto.ShipmentId, dto.Score, dto.Comment, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/cases/{id}/feedback/{outcome.Value.FeedbackId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("SubmitCaseFeedback").RequireAuthorization("perm:cases.update")
            .AddEndpointFilter<ValidationFilter<Feedback.SubmitFeedbackRequest>>();

        cases.MapPost("/{id:guid}/inspections", async (
                Guid id, Cases.RecordInspectionRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RecordInspectionAsync(
                    ctx, id, dto.TaskId, dto.Verdict, dto.Reason, dto.TemplateId, dto.TemplateRevisionNumber, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/cases/{id}/inspections/{outcome.Value.InspectionId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("RecordCaseInspection").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<Cases.RecordInspectionRequest>>();

        cases.MapPost("/{id:guid}/inspections/{inspectionId:guid}/rework", async (
                Guid id, Guid inspectionId, Cases.CreateTaskRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateReworkAsync(ctx, id, inspectionId,
                    new TaskInput(dto.Title, dto.Notes, dto.AssignedMembershipId, dto.DueDate, dto.RequiredSkillId, dto.Priority), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/tasks/{outcome.Value.TaskId}", ToTaskDto(outcome.Value))
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateReworkTask").RequireAuthorization("perm:tasks.create")
            .AddEndpointFilter<ValidationFilter<Cases.CreateTaskRequest>>();

        // Batch82: durable design→production handoffs (exact asset version,
        // optional receiving task, explicit supersede link; tasks.create/cancel
        // because a handoff establishes/withdraws production input).
        cases.MapGet("/{id:guid}/handoffs", async (
                Guid id, Guid? taskId, DesignHandoffService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, id, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseHandoffs").RequireAuthorization("perm:tasks.read");

        cases.MapGet("/{id:guid}/handoffs/preflight", async (
                Guid id, Guid assetId, int assetVersion, Guid? taskId,
                DesignHandoffService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PreflightAsync(ctx, id, assetId, assetVersion, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PreflightCaseHandoff").RequireAuthorization("perm:tasks.read");

        cases.MapPost("/{id:guid}/handoffs", async (
                Guid id, Cases.CreateHandoffRequest dto, DesignHandoffService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(
                    ctx, id, dto.AssetId, dto.AssetVersion, dto.TaskId,
                    dto.SupersedesHandoffId, dto.Note, dto.SourceRevisionNumber, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/cases/{id}/handoffs/{outcome.Value.HandoffId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateCaseHandoff").RequireAuthorization("perm:tasks.create")
            .AddEndpointFilter<ValidationFilter<Cases.CreateHandoffRequest>>();

        cases.MapPost("/{id:guid}/handoffs/{handoffId:guid}/cancel", async (
                Guid id, Guid handoffId, DesignHandoffService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelAsync(ctx, id, handoffId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelCaseHandoff").RequireAuthorization("perm:tasks.cancel");

        // Batch84: manufacturing traveler rows (recorded steps of one task;
        // no mandatory workflow, no planned durations).
        cases.MapGet("/{id:guid}/tasks/{taskId:guid}/operations", async (
                Guid id, Guid taskId, ManufacturingService ops,
                HttpContext http, CancellationToken ct) =>
            {

                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await ops.ListAsync(ctx, id, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListTaskOperations").RequireAuthorization("perm:tasks.read");

        cases.MapPost("/{id:guid}/tasks/{taskId:guid}/operations", async (
                Guid id, Guid taskId, Cases.CreateOperationRequest dto, ManufacturingService ops,
                HttpContext http, CancellationToken ct) =>
            {

                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await ops.CreateAsync(ctx, id, taskId, dto.Type, dto.EquipmentId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/tasks/{taskId}/operations/{outcome.Value.OperationId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateTaskOperation").RequireAuthorization("perm:tasks.update")
            .AddEndpointFilter<ValidationFilter<Cases.CreateOperationRequest>>();

        cases.MapPost("/{id:guid}/tasks/{taskId:guid}/operations/{operationId:guid}/start", async (
                Guid id, Guid taskId, Guid operationId, Cases.OperateRequest dto, ManufacturingService ops,
                HttpContext http, CancellationToken ct) =>
            {

                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await ops.StartAsync(ctx, id, taskId, operationId, dto.OperatorMembershipId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("StartTaskOperation").RequireAuthorization("perm:tasks.update")
            .AddEndpointFilter<ValidationFilter<Cases.OperateRequest>>();

        cases.MapPost("/{id:guid}/tasks/{taskId:guid}/operations/{operationId:guid}/complete", async (
                Guid id, Guid taskId, Guid operationId, Cases.CompleteOperationRequest dto, ManufacturingService ops,
                HttpContext http, CancellationToken ct) =>
            {

                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await ops.CompleteAsync(ctx, id, taskId, operationId, dto.Outcome, dto.MovementId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CompleteTaskOperation").RequireAuthorization("perm:tasks.update")
            .AddEndpointFilter<ValidationFilter<Cases.CompleteOperationRequest>>();

        cases.MapPost("/{id:guid}/tasks/{taskId:guid}/operations/{operationId:guid}/skip", async (
                Guid id, Guid taskId, Guid operationId, Cases.TaskReasonRequest dto, ManufacturingService ops,
                HttpContext http, CancellationToken ct) =>
            {

                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await ops.SkipAsync(ctx, id, taskId, operationId, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SkipTaskOperation").RequireAuthorization("perm:tasks.update")
            .AddEndpointFilter<ValidationFilter<Cases.TaskReasonRequest>>();

        // Batch84: per-item QC observations on an inspection (append-only evidence).
        cases.MapGet("/{id:guid}/inspections/{inspectionId:guid}/observations", async (
                Guid id, Guid inspectionId, QualityObservationService obs,
                HttpContext http, CancellationToken ct) =>
            {

                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await obs.ListAsync(ctx, id, inspectionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListInspectionObservations").RequireAuthorization("perm:quality.read");

        cases.MapPost("/{id:guid}/inspections/{inspectionId:guid}/observations", async (
                Guid id, Guid inspectionId, Cases.CreateObservationRequest dto, QualityObservationService obs,
                HttpContext http, CancellationToken ct) =>
            {

                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await obs.AddAsync(ctx, id, inspectionId, dto.Item, dto.ObservedValue,
                    dto.Unit, dto.Reference, dto.Result, dto.EvidenceAssetId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/inspections/{inspectionId}/observations/{outcome.Value.ObservationId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AddInspectionObservation").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<Cases.CreateObservationRequest>>();

        // Batch83: read-only operational composition (no writes, no transitions).
        cases.MapGet("/{id:guid}/operations/overview", async (
                Guid id, CaseOperationsService ops,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await ops.GetOverviewAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CaseOperationsOverview").RequireAuthorization("perm:cases.read");

        var tasks = app.MapGroup("/api/v1/tasks").WithTags("Production").RequireAuthorization();

        tasks.MapPost("/{taskId:guid}/start", async (
                Guid taskId, ProductionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.StartTaskAsync(ctx, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(ToTaskDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("StartTask").RequireAuthorization("perm:tasks.update");

        tasks.MapPost("/{taskId:guid}/block", async (
                Guid taskId, Cases.TaskReasonRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.BlockTaskAsync(ctx, taskId, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(ToTaskDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("BlockTask").RequireAuthorization("perm:tasks.update")
            .AddEndpointFilter<ValidationFilter<Cases.TaskReasonRequest>>();

        tasks.MapPost("/{taskId:guid}/unblock", async (
                Guid taskId, ProductionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UnblockTaskAsync(ctx, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(ToTaskDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("UnblockTask").RequireAuthorization("perm:tasks.update");

        tasks.MapPost("/{taskId:guid}/complete", async (
                Guid taskId, Cases.TaskReasonRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CompleteTaskAsync(ctx, taskId, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(ToTaskDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("CompleteTask").RequireAuthorization("perm:tasks.update")
            .AddEndpointFilter<ValidationFilter<Cases.TaskReasonRequest>>();

        tasks.MapPost("/{taskId:guid}/cancel", async (
                Guid taskId, ProductionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelTaskAsync(ctx, taskId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("CancelTask").RequireAuthorization("perm:tasks.cancel");

        tasks.MapPost("/{taskId:guid}/assign", async (
                Guid taskId, Cases.AssignCaseRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReassignTaskAsync(ctx, taskId, dto.MembershipId, ct);
                return outcome.IsSuccess ? Results.Ok(ToTaskDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("ReassignTask").RequireAuthorization("perm:tasks.assign")
            .AddEndpointFilter<ValidationFilter<Cases.AssignCaseRequest>>();

        // Field-level task edit (title, notes, due date, priority). Status never
        // moves here — transitions stay on their gated endpoints.
        tasks.MapPut("/{taskId:guid}", async (
                Guid taskId, Cases.UpdateTaskRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateTaskAsync(ctx, taskId,
                    new TaskUpdate(dto.Title, dto.Notes, dto.DueDate, dto.ClearDueDate, dto.Priority, dto.ParentTaskId, dto.ClearParent),
                    ct, dto.ExpectedRowVersion);
                return outcome.IsSuccess ? Results.Ok(ToTaskDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("UpdateTask").RequireAuthorization("perm:tasks.update")
            .AddEndpointFilter<ValidationFilter<Cases.UpdateTaskRequest>>();

        // M38: safe bulk task operations. Request-level permission is the group
        // auth; the ACTION permission (tasks.assign for assign, tasks.update /
        // tasks.cancel for transitions) is enforced per record inside the
        // service, and partial failures come back as data — never silent.
        tasks.MapPost("/bulk", async (
                Cases.BulkTaskRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var action = (dto.Action ?? string.Empty).Trim().ToLowerInvariant();
                if (action == "assign")
                {
                    if (!dto.MembershipId.HasValue || dto.MembershipId == Guid.Empty)
                        return Fail(DomainErrors.Validation("Bulk assign requires a membershipId."), http);
                    var outcome = await service.BulkReassignAsync(ctx, dto.TaskIds, dto.MembershipId.Value, ct);
                    return outcome.IsSuccess ? Results.Ok(ToBulkTaskDto(outcome.Value)) : Fail(outcome.Error, http);
                }
                var transition = await service.BulkTransitionAsync(ctx, dto.TaskIds, action, dto.Note, ct);
                return transition.IsSuccess ? Results.Ok(ToBulkTaskDto(transition.Value)) : Fail(transition.Error, http);
            })
            .WithName("BulkTasks").RequireAuthorization("perm:tasks.read")
            .AddEndpointFilter<ValidationFilter<Cases.BulkTaskRequest>>();

        // G12-S2: set or clear the required skill (null clears). The current
        // assignee, if any, must already hold the new requirement.
        tasks.MapPost("/{taskId:guid}/required-skill", async (
                Guid taskId, Cases.SetTaskSkillRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetRequiredSkillAsync(ctx, taskId, dto.SkillId, ct);
                return outcome.IsSuccess ? Results.Ok(ToTaskDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("SetTaskRequiredSkill").RequireAuthorization("perm:tasks.update");

        // Phase 34: production material requirements. These are planned
        // requirements owned by production; Inventory owns stock, lots and
        // reservations. No endpoint here posts or consumes stock.
        tasks.MapGet("/{taskId:guid}/materials", async (
                Guid taskId, bool? includeCancelled, MaterialRequirementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, taskId, includeCancelled == true, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListTaskMaterialRequirements").RequireAuthorization("perm:tasks.read");

        tasks.MapPost("/{taskId:guid}/materials", async (
                Guid taskId, Cases.CreateMaterialRequirementRequest dto,
                MaterialRequirementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, taskId,
                    new CreateMaterialRequirementInput(dto.ItemId, dto.Quantity,
                        dto.Unit, dto.LotPolicy, dto.Notes), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/tasks/{taskId}/materials/{outcome.Value.RequirementId}",
                        outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateTaskMaterialRequirement").RequireAuthorization("perm:tasks.update");

        tasks.MapPost("/{taskId:guid}/materials/{requirementId:guid}/cancel", async (
                Guid taskId, Guid requirementId, Cases.TaskReasonRequest dto,
                MaterialRequirementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelAsync(ctx, taskId, requirementId, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelTaskMaterialRequirement").RequireAuthorization("perm:tasks.update");

        // Single-level subtasks: create under a top-level parent (case/org
        // inherited, never chosen) or list a parent's subtasks.
        tasks.MapPost("/{taskId:guid}/subtasks", async (
                Guid taskId, Cases.CreateTaskRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateSubtaskAsync(ctx, taskId,
                    new TaskInput(dto.Title, dto.Notes, dto.AssignedMembershipId, dto.DueDate, dto.RequiredSkillId, dto.Priority), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/tasks/{outcome.Value.TaskId}", ToTaskDto(outcome.Value))
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateSubtask").RequireAuthorization("perm:tasks.create")
            .AddEndpointFilter<ValidationFilter<Cases.CreateTaskRequest>>();

        tasks.MapGet("/{taskId:guid}/subtasks", async (
                Guid taskId, ProductionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListSubtasksAsync(ctx, taskId, ct);
                return outcome.IsSuccess
                    ? Results.Ok(outcome.Value.Select(ToTaskDto).ToList())
                    : Fail(outcome.Error, http);
            })
            .WithName("ListSubtasks").RequireAuthorization("perm:tasks.read");

        // REQ-TSK-01: task dependencies (same-case links; cycles rejected).
        tasks.MapGet("/{taskId:guid}/dependencies", async (
                Guid taskId, ProductionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListDependenciesAsync(ctx, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListTaskDependencies").RequireAuthorization("perm:tasks.read");

        tasks.MapPost("/{taskId:guid}/dependencies", async (
                Guid taskId, Cases.AddTaskDependencyRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddDependencyAsync(ctx, taskId, dto.DependsOnTaskId, ct);
                return outcome.IsSuccess ? Results.Created($"/api/v1/tasks/{taskId}/dependencies", outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AddTaskDependency").RequireAuthorization("perm:tasks.update")
            .AddEndpointFilter<ValidationFilter<Cases.AddTaskDependencyRequest>>();

        tasks.MapDelete("/{taskId:guid}/dependencies/{dependsOnTaskId:guid}", async (
                Guid taskId, Guid dependsOnTaskId, ProductionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RemoveDependencyAsync(ctx, taskId, dependsOnTaskId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RemoveTaskDependency").RequireAuthorization("perm:tasks.update");

        // G13: task checklists with a server-enforced completion guardrail.
        tasks.MapGet("/{taskId:guid}/checklist", async (
                Guid taskId, ProductionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListChecklistAsync(ctx, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListTaskChecklist").RequireAuthorization("perm:tasks.read");

        tasks.MapPost("/{taskId:guid}/checklist", async (
                Guid taskId, Cases.AddChecklistItemRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddChecklistItemAsync(ctx, taskId, dto.Text, ct);
                return outcome.IsSuccess ? Results.Created($"/api/v1/tasks/{taskId}/checklist/{outcome.Value.ItemId}", outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AddTaskChecklistItem").RequireAuthorization("perm:tasks.update")
            .AddEndpointFilter<ValidationFilter<Cases.AddChecklistItemRequest>>();

        tasks.MapPatch("/{taskId:guid}/checklist/{itemId:guid}", async (
                Guid taskId, Guid itemId, Cases.SetChecklistItemRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetChecklistItemDoneAsync(ctx, taskId, itemId, dto.Done, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetTaskChecklistItem").RequireAuthorization("perm:tasks.update")
            .AddEndpointFilter<ValidationFilter<Cases.SetChecklistItemRequest>>();

        tasks.MapDelete("/{taskId:guid}/checklist/{itemId:guid}", async (
                Guid taskId, Guid itemId, ProductionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RemoveChecklistItemAsync(ctx, taskId, itemId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RemoveTaskChecklistItem").RequireAuthorization("perm:tasks.update");

        // Task discussion: flat append-only thread per task.
        tasks.MapGet("/{taskId:guid}/comments", async (
                Guid taskId, ProductionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListCommentsAsync(ctx, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListTaskComments").RequireAuthorization("perm:tasks.read");

        tasks.MapPost("/{taskId:guid}/comments", async (
                Guid taskId, Cases.TaskCommentRequest dto, ProductionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PostCommentAsync(ctx, taskId, dto.Body, dto.AttachmentAssetId, ct);
                return outcome.IsSuccess ? Results.Created($"/api/v1/tasks/{taskId}/comments/{outcome.Value.CommentId}", outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PostTaskComment").RequireAuthorization("perm:tasks.update")
            .AddEndpointFilter<ValidationFilter<Cases.TaskCommentRequest>>();

        // G37: ticket lifecycle endpoints (support.manage; assignment needs support.assign).
        var tickets = app.MapGroup("/api/v1/tickets").WithTags("Support").RequireAuthorization();

        tickets.MapGet("/{ticketId:guid}", async (
                Guid ticketId, SupportDeskService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, ticketId, ct);
                return outcome.IsSuccess ? Results.Ok(ToTicketDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("GetTicket").RequireAuthorization("perm:support.manage");

        tickets.MapPost("/{ticketId:guid}/assign", async (
                Guid ticketId, Cases.TicketAssignRequest dto, SupportDeskService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AssignAsync(ctx, ticketId, dto.OwnerMembershipId, ct);
                return outcome.IsSuccess ? Results.Ok(ToTicketDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("AssignTicket").RequireAuthorization("perm:support.assign");

        tickets.MapPost("/{ticketId:guid}/start", async (
                Guid ticketId, SupportDeskService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.StartAsync(ctx, ticketId, ct);
                return outcome.IsSuccess ? Results.Ok(ToTicketDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("StartTicket").RequireAuthorization("perm:support.manage");

        tickets.MapPost("/{ticketId:guid}/wait", async (
                Guid ticketId, Cases.TaskReasonRequest dto, SupportDeskService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.WaitAsync(ctx, ticketId, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(ToTicketDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("WaitTicket").RequireAuthorization("perm:support.manage")
            .AddEndpointFilter<ValidationFilter<Cases.TaskReasonRequest>>();

        tickets.MapPost("/{ticketId:guid}/resume", async (
                Guid ticketId, SupportDeskService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ResumeAsync(ctx, ticketId, ct);
                return outcome.IsSuccess ? Results.Ok(ToTicketDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("ResumeTicket").RequireAuthorization("perm:support.manage");

        tickets.MapPost("/{ticketId:guid}/resolve", async (
                Guid ticketId, Cases.TicketResolutionRequest dto, SupportDeskService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ResolveAsync(ctx, ticketId, dto.Resolution, ct);
                return outcome.IsSuccess ? Results.Ok(ToTicketDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("ResolveTicket").RequireAuthorization("perm:support.manage")
            .AddEndpointFilter<ValidationFilter<Cases.TicketResolutionRequest>>();

        tickets.MapPost("/{ticketId:guid}/close", async (
                Guid ticketId, SupportDeskService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CloseAsync(ctx, ticketId, ct);
                return outcome.IsSuccess ? Results.Ok(ToTicketDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("CloseTicket").RequireAuthorization("perm:support.manage");

        tickets.MapPost("/{ticketId:guid}/cancel", async (
                Guid ticketId, Cases.TaskReasonRequest dto, SupportDeskService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelAsync(ctx, ticketId, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(ToTicketDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("CancelTicket").RequireAuthorization("perm:support.manage")
            .AddEndpointFilter<ValidationFilter<Cases.TaskReasonRequest>>();

        return app;
    }

    private static object ToTaskEntityDto(DentalLab.Domain.Cases.ProductionTask t) => new
    {
        taskId = t.TaskId,
        caseId = t.CaseId,
        kind = t.Kind.ToString(),
        sourceInspectionId = t.SourceInspectionId,
        parentTaskId = t.ParentTaskId,
        title = t.Title,
        notes = t.Notes,
        status = t.Status.ToString(),
        priority = t.Priority.ToString(),
        assignedMembershipId = t.AssignedMembershipId,
        requiredSkillId = t.RequiredSkillId,
        dueDate = t.DueDate,
        statusNote = t.StatusNote,
        createdByMembershipId = t.CreatedByMembershipId,
        createdAtUtc = t.CreatedAtUtc,
        startedAtUtc = t.StartedAtUtc,
        completedAtUtc = t.CompletedAtUtc,
        // Base64 rowversion token: echo as expectedRowVersion on task updates.
        rowVersion = RowVersionCodec.ToToken(t.RowVersion)
    };

    private static object ToTaskDto(TaskDetails d) => new
    {
        taskId = d.TaskId,
        caseId = d.CaseId,
        kind = d.Kind,
        sourceInspectionId = d.SourceInspectionId,
        parentTaskId = d.ParentTaskId,
        title = d.Title,
        notes = d.Notes,
        status = d.Status,
        priority = d.Priority,
        assignedMembershipId = d.AssignedMembershipId,
        requiredSkillId = d.RequiredSkillId,
        dueDate = d.DueDate,
        statusNote = d.StatusNote,
        createdByMembershipId = d.CreatedByMembershipId,
        createdAtUtc = d.CreatedAtUtc,
        startedAtUtc = d.StartedAtUtc,
        completedAtUtc = d.CompletedAtUtc,
        rowVersion = d.RowVersion
    };

    private static object ToTaskViewDto(TaskViewDetails d) => new
    {
        viewId = d.ViewId,
        name = d.Name,
        assignedTo = d.AssignedTo,
        status = d.Status,
        overdueOnly = d.OverdueOnly,
        createdAtUtc = d.CreatedAtUtc,
        updatedAtUtc = d.UpdatedAtUtc
    };

    private static object ToBulkTaskDto(BulkTaskResult r) => new
    {
        succeeded = r.Succeeded.Select(s => new { taskId = s.TaskId, status = s.Status }),
        failed = r.Failed.Select(f => new { taskId = f.TaskId, code = f.Code, message = f.Message })
    };

    private static object ToTicketEntityDto(DentalLab.Domain.Cases.SupportTicket t) => new
    {
        ticketId = t.TicketId,
        caseId = t.CaseId,
        clinicId = t.ClinicId,
        category = t.Category.ToString(),
        priority = t.Priority.ToString(),
        title = t.Title,
        status = t.Status.ToString(),
        ownerMembershipId = t.OwnerMembershipId,
        dueDate = t.DueDate,
        createdAtUtc = t.CreatedAtUtc,
        firstResponseAtUtc = t.FirstResponseAtUtc,
        resolvedAtUtc = t.ResolvedAtUtc,
        closedAtUtc = t.ClosedAtUtc
    };

    private static object ToTicketDto(TicketDetails d) => new
    {
        ticketId = d.TicketId,
        caseId = d.CaseId,
        clinicId = d.ClinicId,
        category = d.Category,
        priority = d.Priority,
        title = d.Title,
        description = d.Description,
        status = d.Status,
        ownerMembershipId = d.OwnerMembershipId,
        shipmentId = d.ShipmentId,
        dueDate = d.DueDate,
        statusNote = d.StatusNote,
        overdue = d.Overdue,
        createdByMembershipId = d.CreatedByMembershipId,
        createdAtUtc = d.CreatedAtUtc,
        firstResponseAtUtc = d.FirstResponseAtUtc,
        resolvedAtUtc = d.ResolvedAtUtc,
        closedAtUtc = d.ClosedAtUtc
    };

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
