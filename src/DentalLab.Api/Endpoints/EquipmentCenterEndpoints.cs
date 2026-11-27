// Phase 32: Equipment Intelligence Center endpoints. Every route is
// authenticated and permission-gated; the application service repeats the
// authorization and tenant/branch checks (defense in depth). Cross-tenant and
// out-of-branch ids are blind 404s.

using DentalLab.Api.Authorization;
using DentalLab.Api.Equipment;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Equipment;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class EquipmentCenterEndpoints
{
    public static IEndpointRouteBuilder MapEquipmentCenter(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs/{orgId:guid}/equipment-center")
            .WithTags("Equipment Intelligence Center").RequireAuthorization();

        orgs.MapGet("/", async (Guid orgId, EquipmentCenterService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetOverviewAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetEquipmentCenterOverview").RequireAuthorization("perm:equipment.read");

        orgs.MapGet("/registry", async (Guid orgId, EquipmentCenterService service, HttpContext http,
            string? q = null, Guid? branchId = null, string? category = null, string? status = null,
            string? lifecycle = null, string? availability = null, int page = 1, int pageSize = 25,
            CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetRegistryAsync(ctx, q, branchId, category, status, lifecycle,
                availability, page, pageSize, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SearchEquipmentCenterRegistry").RequireAuthorization("perm:equipment.read");

        orgs.MapGet("/equipment/{equipmentId:guid}", async (Guid orgId, Guid equipmentId,
            EquipmentCenterService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetDetailAsync(ctx, equipmentId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetEquipmentCenterDetail").RequireAuthorization("perm:equipment.read");

        orgs.MapGet("/equipment/{equipmentId:guid}/eligibility", async (Guid orgId, Guid equipmentId,
            EquipmentCenterService service, HttpContext http, string operation, Guid? operatorMembershipId = null,
            CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.EvaluateEligibilityAsync(ctx, equipmentId, operation, operatorMembershipId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("EvaluateEquipmentEligibility").RequireAuthorization("perm:equipment.read");

        orgs.MapGet("/scheduling-resources", async (Guid orgId, EquipmentCenterService service,
            HttpContext http, Guid? branchId = null, CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetSchedulingResourcesAsync(ctx, branchId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetEquipmentSchedulingResources").RequireAuthorization("perm:equipment.read")
            .RequireAuthorization("perm:scheduling.read");

        orgs.MapGet("/work-orders", async (Guid orgId, EquipmentCenterService service, HttpContext http,
            string? status = null, bool assignedToMe = false, CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetMaintenanceQueueAsync(ctx, status, assignedToMe, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListEquipmentCenterWorkOrders").RequireAuthorization("perm:equipment.read");

        orgs.MapGet("/incidents", async (Guid orgId, EquipmentCenterService service, HttpContext http,
            string? status = null, string? severity = null, CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetIncidentQueueAsync(ctx, status, severity, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListEquipmentCenterIncidents").RequireAuthorization("perm:equipment.read");

        orgs.MapGet("/calibrations", async (Guid orgId, EquipmentCenterService service, HttpContext http,
            string? reviewStatus = null, string? result = null, CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCalibrationQueueAsync(ctx, reviewStatus, result, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListEquipmentCenterCalibrations").RequireAuthorization("perm:equipment.read");

        orgs.MapPost("/equipment", async (Guid orgId, RegisterCenterEquipmentRequest dto,
            EquipmentCenterService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RegisterAsync(ctx, new EquipmentRegistrationInput(
                dto.Name, dto.Model, dto.Serial, dto.Location, dto.BranchId, dto.Category,
                dto.Manufacturer, dto.AssetTag, dto.Criticality, dto.CalibrationApplicability,
                dto.RequiresReturnToService, dto.Vendor, dto.WarrantyEndDate, dto.Reason), ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/equipment-center/equipment/{outcome.Value.EquipmentId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("RegisterCenterEquipment").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<RegisterCenterEquipmentRequest>>();

        orgs.MapPut("/equipment/{equipmentId:guid}", async (Guid orgId, Guid equipmentId,
            UpdateCenterEquipmentRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateProfileAsync(ctx, equipmentId, new EquipmentProfileInput(
                dto.Name, dto.Model, dto.Location, dto.BranchId, dto.Category, dto.Manufacturer,
                dto.AssetTag, dto.Criticality, dto.CalibrationApplicability,
                dto.RequiresReturnToService, dto.Vendor, dto.WarrantyEndDate, dto.Reason), ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCenterEquipment").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<UpdateCenterEquipmentRequest>>();

        orgs.MapPost("/equipment/{equipmentId:guid}/commission", async (Guid orgId, Guid equipmentId,
            CommissionEquipmentRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CommissionAsync(ctx, equipmentId, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
        }).WithName("CommissionEquipment").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<CommissionEquipmentRequest>>();

        orgs.MapPost("/equipment/{equipmentId:guid}/workcell", async (Guid orgId, Guid equipmentId,
            AssignWorkcellRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AssignWorkcellAsync(ctx, equipmentId, dto.WorkcellId, dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
        }).WithName("AssignEquipmentWorkcell").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<AssignWorkcellRequest>>();

        orgs.MapPost("/equipment/{equipmentId:guid}/relocate", async (Guid orgId, Guid equipmentId,
            RelocateEquipmentRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RelocateAsync(ctx, equipmentId, dto.BranchId, dto.Location, dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
        }).WithName("RelocateEquipment").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<RelocateEquipmentRequest>>();

        orgs.MapPost("/equipment/{equipmentId:guid}/retire", async (Guid orgId, Guid equipmentId,
            RetireCenterEquipmentRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RetireCenterAsync(ctx, equipmentId, dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
        }).WithName("RetireCenterEquipment").RequireAuthorization("perm:equipment.retire")
            .AddEndpointFilter<ValidationFilter<RetireCenterEquipmentRequest>>();

        orgs.MapPost("/equipment/{equipmentId:guid}/capabilities", async (Guid orgId, Guid equipmentId,
            CapabilityRequest dto, EquipmentCenterService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddCapabilityAsync(ctx, equipmentId, dto.OperationCode, dto.Source,
                dto.SourceReference, dto.Approved, dto.EffectiveFrom, dto.EffectiveTo, dto.Notes, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/equipment-center/capabilities/{outcome.Value.CapabilityId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("AddEquipmentCapability").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<CapabilityRequest>>();

        orgs.MapPost("/capabilities/{capabilityId:guid}/approval", async (Guid orgId, Guid capabilityId,
            CapabilityApprovalRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SetCapabilityApprovalAsync(ctx, capabilityId, dto.Approved, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SetEquipmentCapabilityApproval").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<CapabilityApprovalRequest>>();

        orgs.MapPost("/capabilities/{capabilityId:guid}/expire", async (Guid orgId, Guid capabilityId,
            CapabilityExpireRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ExpireCapabilityAsync(ctx, capabilityId, dto.EffectiveTo, dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ExpireEquipmentCapability").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<CapabilityExpireRequest>>();

        orgs.MapPost("/equipment/{equipmentId:guid}/incidents", async (Guid orgId, Guid equipmentId,
            ReportEquipmentIncidentRequest dto, EquipmentCenterService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReportIncidentAsync(ctx, equipmentId, dto.SymptomCategory,
                dto.Description, dto.Severity, dto.DetectedAtUtc, dto.StartDowntime,
                dto.ExpectedEndAtUtc, dto.DowntimeNotes, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/equipment-center/incidents/{outcome.Value.IncidentId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("ReportEquipmentIncident").RequireAuthorization("perm:downtime.record")
            .AddEndpointFilter<ValidationFilter<ReportEquipmentIncidentRequest>>();

        orgs.MapPost("/incidents/{incidentId:guid}/status", async (Guid orgId, Guid incidentId,
            IncidentStatusRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SetIncidentStatusAsync(ctx, incidentId, dto.Status, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SetEquipmentIncidentStatus").RequireAuthorization("perm:downtime.record")
            .AddEndpointFilter<ValidationFilter<IncidentStatusRequest>>();

        orgs.MapPost("/incidents/{incidentId:guid}/assign", async (Guid orgId, Guid incidentId,
            AssignRequest dto, EquipmentCenterService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AssignIncidentAsync(ctx, incidentId, dto.MembershipId, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AssignEquipmentIncident").RequireAuthorization("perm:downtime.record")
            .AddEndpointFilter<ValidationFilter<AssignRequest>>();

        orgs.MapPost("/incidents/{incidentId:guid}/diagnosis", async (Guid orgId, Guid incidentId,
            IncidentDiagnosisRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SetIncidentDiagnosisAsync(ctx, incidentId, dto.Diagnosis, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SetEquipmentIncidentDiagnosis").RequireAuthorization("perm:downtime.record")
            .AddEndpointFilter<ValidationFilter<IncidentDiagnosisRequest>>();

        orgs.MapPost("/incidents/{incidentId:guid}/cause", async (Guid orgId, Guid incidentId,
            ConfirmCauseRequest dto, EquipmentCenterService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ConfirmIncidentCauseAsync(ctx, incidentId, dto.Cause, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ConfirmEquipmentIncidentCause").RequireAuthorization("perm:downtime.record")
            .AddEndpointFilter<ValidationFilter<ConfirmCauseRequest>>();

        orgs.MapPost("/equipment/{equipmentId:guid}/downtime", async (Guid orgId, Guid equipmentId,
            StartDowntimeRequest dto, EquipmentCenterService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.StartDowntimeAsync(ctx, equipmentId, dto.IncidentId,
                dto.StartedAtUtc, dto.ExpectedEndAtUtc, dto.StartSource, dto.Reason, dto.Notes, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/equipment-center/downtime/{outcome.Value.DowntimeId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("StartEquipmentDowntime").RequireAuthorization("perm:downtime.record")
            .AddEndpointFilter<ValidationFilter<StartDowntimeRequest>>();

        orgs.MapPost("/downtime/{downtimeId:guid}/extend", async (Guid orgId, Guid downtimeId,
            ExtendDowntimeRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ExtendDowntimeAsync(ctx, downtimeId, dto.ExpectedEndAtUtc, dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ExtendEquipmentDowntime").RequireAuthorization("perm:downtime.record")
            .AddEndpointFilter<ValidationFilter<ExtendDowntimeRequest>>();

        orgs.MapPost("/downtime/{downtimeId:guid}/end", async (Guid orgId, Guid downtimeId,
            EndDowntimeRequest dto, EquipmentCenterService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.EndDowntimeAsync(ctx, downtimeId, dto.EndedAtUtc, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("EndEquipmentDowntime").RequireAuthorization("perm:downtime.record")
            .AddEndpointFilter<ValidationFilter<EndDowntimeRequest>>();

        orgs.MapPost("/equipment/{equipmentId:guid}/work-orders", async (Guid orgId, Guid equipmentId,
            CreateWorkOrderRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateWorkOrderAsync(ctx, equipmentId, dto.Title, dto.Notes,
                dto.DueDate, dto.Kind, dto.Priority, dto.PolicySource, dto.IncidentId,
                dto.AssignedMembershipId, dto.RequiresReturnToService, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/equipment-center/work-orders/{outcome.Value.OrderId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateEquipmentWorkOrder").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<CreateWorkOrderRequest>>();

        orgs.MapPost("/work-orders/{orderId:guid}/assign", async (Guid orgId, Guid orderId,
            AssignRequest dto, EquipmentCenterService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AssignWorkOrderAsync(ctx, orderId, dto.MembershipId, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AssignEquipmentWorkOrder").RequireAuthorization("perm:maintenance.execute")
            .AddEndpointFilter<ValidationFilter<AssignRequest>>();

        orgs.MapPost("/work-orders/{orderId:guid}/start", async (Guid orgId, Guid orderId,
            EquipmentCenterService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.StartWorkOrderAsync(ctx, orderId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("StartEquipmentWorkOrder").RequireAuthorization("perm:maintenance.execute");

        orgs.MapPost("/work-orders/{orderId:guid}/block", async (Guid orgId, Guid orderId,
            BlockWorkOrderRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.BlockWorkOrderAsync(ctx, orderId, dto.Status, dto.Reason, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("BlockEquipmentWorkOrder").RequireAuthorization("perm:maintenance.execute")
            .AddEndpointFilter<ValidationFilter<BlockWorkOrderRequest>>();

        orgs.MapPost("/work-orders/{orderId:guid}/complete", async (Guid orgId, Guid orderId,
            CompleteWorkOrderRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CompleteWorkOrderAsync(ctx, orderId, dto.WorkPerformed, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CompleteEquipmentWorkOrder").RequireAuthorization("perm:maintenance.execute")
            .AddEndpointFilter<ValidationFilter<CompleteWorkOrderRequest>>();

        orgs.MapPost("/work-orders/{orderId:guid}/checklist", async (Guid orgId, Guid orderId,
            ChecklistItemRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddChecklistItemAsync(ctx, orderId, dto.Instruction,
                dto.ProcedureReference, dto.Required, ct);
            return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
        }).WithName("AddEquipmentChecklistItem").RequireAuthorization("perm:maintenance.execute")
            .AddEndpointFilter<ValidationFilter<ChecklistItemRequest>>();

        orgs.MapPost("/checklist/{checklistItemId:guid}/result", async (Guid orgId, Guid checklistItemId,
            ChecklistResultRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RecordChecklistItemAsync(ctx, checklistItemId,
                dto.Result, dto.Observation, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RecordEquipmentChecklistResult").RequireAuthorization("perm:maintenance.execute")
            .AddEndpointFilter<ValidationFilter<ChecklistResultRequest>>();

        orgs.MapPost("/work-orders/{orderId:guid}/parts", async (Guid orgId, Guid orderId,
            MaintenancePartRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddMaintenancePartAsync(ctx, orderId, dto.ItemId,
                dto.StockMovementId, dto.Quantity, dto.Lot, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AddEquipmentMaintenancePart").RequireAuthorization("perm:maintenance.execute")
            .AddEndpointFilter<ValidationFilter<MaintenancePartRequest>>();

        orgs.MapPost("/equipment/{equipmentId:guid}/calibrations", async (Guid orgId, Guid equipmentId,
            CalibrationRecordRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RecordCalibrationAsync(ctx, equipmentId, dto.Kind,
                dto.PerformedAtUtc, dto.PerformedBy, dto.Provider, dto.CertificateReference,
                dto.CertificateAssetId, dto.Result, dto.Measurements,
                dto.AcceptanceCriteriaReference, dto.ProcedureVersion, dto.Deviations,
                dto.ValidFrom, dto.DueAt, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/equipment-center/calibrations/{outcome.Value.CalibrationId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("RecordEquipmentCenterCalibration").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<CalibrationRecordRequest>>();

        orgs.MapPost("/calibrations/{calibrationId:guid}/review", async (Guid orgId, Guid calibrationId,
            CalibrationReviewRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewCalibrationAsync(ctx, calibrationId, dto.Decision, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReviewEquipmentCalibration").RequireAuthorization("perm:equipment.calibrate.approve")
            .AddEndpointFilter<ValidationFilter<CalibrationReviewRequest>>();

        orgs.MapPost("/equipment/{equipmentId:guid}/restrictions", async (Guid orgId, Guid equipmentId,
            EquipmentRestrictionRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApplyRestrictionAsync(ctx, equipmentId, dto.Kind, dto.Reason,
                dto.SourceReference, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/equipment-center/restrictions/{outcome.Value.RestrictionId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("ApplyEquipmentRestriction").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<EquipmentRestrictionRequest>>();

        orgs.MapPost("/restrictions/{restrictionId:guid}/release", async (Guid orgId, Guid restrictionId,
            RestrictionReleaseRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReleaseRestrictionAsync(ctx, restrictionId, dto.Note, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReleaseEquipmentRestriction").RequireAuthorization("perm:equipment.manage")
            .AddEndpointFilter<ValidationFilter<RestrictionReleaseRequest>>();

        orgs.MapPost("/equipment/{equipmentId:guid}/return-to-service", async (Guid orgId, Guid equipmentId,
            ReturnToServiceRequest dto, EquipmentCenterService service, HttpContext http,
            CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.DecideReturnToServiceAsync(ctx, equipmentId, dto.OrderId,
                dto.Outcome, dto.Reason, dto.Restrictions, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("DecideEquipmentReturnToService").RequireAuthorization("perm:equipment.return-to-service")
            .AddEndpointFilter<ValidationFilter<ReturnToServiceRequest>>();

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
