// Phase 32: Equipment Center request validation. Mirrors service guards; both
// layers enforce the same limits so API and domain never disagree.

using FluentValidation;

namespace DentalLab.Api.Equipment;

public sealed class RegisterCenterEquipmentRequestValidator : AbstractValidator<RegisterCenterEquipmentRequest>
{
    public RegisterCenterEquipmentRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Model).MaximumLength(100);
        RuleFor(x => x.Serial).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Location).MaximumLength(200);
        RuleFor(x => x.Category).MaximumLength(80);
        RuleFor(x => x.Manufacturer).MaximumLength(120);
        RuleFor(x => x.AssetTag).MaximumLength(64);
        RuleFor(x => x.Criticality).NotEmpty().MaximumLength(16);
        RuleFor(x => x.CalibrationApplicability).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Vendor).MaximumLength(120);
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}

public sealed class UpdateCenterEquipmentRequestValidator : AbstractValidator<UpdateCenterEquipmentRequest>
{
    public UpdateCenterEquipmentRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Model).MaximumLength(100);
        RuleFor(x => x.Location).MaximumLength(200);
        RuleFor(x => x.Category).MaximumLength(80);
        RuleFor(x => x.Manufacturer).MaximumLength(120);
        RuleFor(x => x.AssetTag).MaximumLength(64);
        RuleFor(x => x.Criticality).NotEmpty().MaximumLength(16);
        RuleFor(x => x.CalibrationApplicability).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Vendor).MaximumLength(120);
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}

public sealed class CommissionEquipmentRequestValidator : AbstractValidator<CommissionEquipmentRequest>
{
    public CommissionEquipmentRequestValidator() => RuleFor(x => x.Note).MaximumLength(1000);
}

public sealed class AssignWorkcellRequestValidator : AbstractValidator<AssignWorkcellRequest>
{
    public AssignWorkcellRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class RelocateEquipmentRequestValidator : AbstractValidator<RelocateEquipmentRequest>
{
    public RelocateEquipmentRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.Location).MaximumLength(200);
    }
}

public sealed class RetireCenterEquipmentRequestValidator : AbstractValidator<RetireCenterEquipmentRequest>
{
    public RetireCenterEquipmentRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class CapabilityRequestValidator : AbstractValidator<CapabilityRequest>
{
    public CapabilityRequestValidator()
    {
        RuleFor(x => x.OperationCode).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Source).NotEmpty().MinimumLength(3).MaximumLength(200);
        RuleFor(x => x.SourceReference).MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class CapabilityApprovalRequestValidator : AbstractValidator<CapabilityApprovalRequest>
{
    public CapabilityApprovalRequestValidator() => RuleFor(x => x.Note).MaximumLength(1000);
}

public sealed class CapabilityExpireRequestValidator : AbstractValidator<CapabilityExpireRequest>
{
    public CapabilityExpireRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class ReportEquipmentIncidentRequestValidator : AbstractValidator<ReportEquipmentIncidentRequest>
{
    public ReportEquipmentIncidentRequestValidator()
    {
        RuleFor(x => x.SymptomCategory).NotEmpty().MinimumLength(2).MaximumLength(80);
        RuleFor(x => x.Description).NotEmpty().MinimumLength(5).MaximumLength(4000);
        RuleFor(x => x.Severity).NotEmpty().MaximumLength(16);
        RuleFor(x => x.DowntimeNotes).MaximumLength(2000);
    }
}

public sealed class IncidentStatusRequestValidator : AbstractValidator<IncidentStatusRequest>
{
    public IncidentStatusRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Note).MaximumLength(4000);
    }
}

public sealed class AssignRequestValidator : AbstractValidator<AssignRequest>
{
    public AssignRequestValidator()
    {
        RuleFor(x => x.MembershipId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

public sealed class IncidentDiagnosisRequestValidator : AbstractValidator<IncidentDiagnosisRequest>
{
    public IncidentDiagnosisRequestValidator() => RuleFor(x => x.Diagnosis).NotEmpty().MinimumLength(3).MaximumLength(4000);
}

public sealed class ConfirmCauseRequestValidator : AbstractValidator<ConfirmCauseRequest>
{
    public ConfirmCauseRequestValidator() => RuleFor(x => x.Cause).NotEmpty().MinimumLength(3).MaximumLength(4000);
}

public sealed class StartDowntimeRequestValidator : AbstractValidator<StartDowntimeRequest>
{
    public StartDowntimeRequestValidator()
    {
        RuleFor(x => x.StartSource).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class ExtendDowntimeRequestValidator : AbstractValidator<ExtendDowntimeRequest>
{
    public ExtendDowntimeRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class EndDowntimeRequestValidator : AbstractValidator<EndDowntimeRequest>
{
    public EndDowntimeRequestValidator() => RuleFor(x => x.Note).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class CreateWorkOrderRequestValidator : AbstractValidator<CreateWorkOrderRequest>
{
    public CreateWorkOrderRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Kind).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Priority).NotEmpty().MaximumLength(16);
        RuleFor(x => x.PolicySource).MaximumLength(300);
    }
}

public sealed class BlockWorkOrderRequestValidator : AbstractValidator<BlockWorkOrderRequest>
{
    public BlockWorkOrderRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class CompleteWorkOrderRequestValidator : AbstractValidator<CompleteWorkOrderRequest>
{
    public CompleteWorkOrderRequestValidator()
    {
        RuleFor(x => x.WorkPerformed).NotEmpty().MinimumLength(3).MaximumLength(4000);
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed class ChecklistItemRequestValidator : AbstractValidator<ChecklistItemRequest>
{
    public ChecklistItemRequestValidator()
    {
        RuleFor(x => x.Instruction).NotEmpty().MinimumLength(2).MaximumLength(2000);
        RuleFor(x => x.ProcedureReference).NotEmpty().MinimumLength(2).MaximumLength(300);
    }
}

public sealed class ChecklistResultRequestValidator : AbstractValidator<ChecklistResultRequest>
{
    public ChecklistResultRequestValidator()
    {
        RuleFor(x => x.Result).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Observation).MaximumLength(2000);
    }
}

public sealed class MaintenancePartRequestValidator : AbstractValidator<MaintenancePartRequest>
{
    public MaintenancePartRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.StockMovementId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Lot).MaximumLength(50);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public sealed class CalibrationRecordRequestValidator : AbstractValidator<CalibrationRecordRequest>
{
    public CalibrationRecordRequestValidator()
    {
        RuleFor(x => x.Kind).NotEmpty().MaximumLength(32);
        RuleFor(x => x.PerformedBy).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Provider).MaximumLength(200);
        RuleFor(x => x.CertificateReference).MaximumLength(200);
        RuleFor(x => x.Result).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Measurements).MaximumLength(4000);
        RuleFor(x => x.AcceptanceCriteriaReference).MaximumLength(300);
        RuleFor(x => x.ProcedureVersion).MaximumLength(100);
        RuleFor(x => x.Deviations).MaximumLength(2000);
    }
}

public sealed class CalibrationReviewRequestValidator : AbstractValidator<CalibrationReviewRequest>
{
    public CalibrationReviewRequestValidator()
    {
        RuleFor(x => x.Decision).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed class EquipmentRestrictionRequestValidator : AbstractValidator<EquipmentRestrictionRequest>
{
    public EquipmentRestrictionRequestValidator()
    {
        RuleFor(x => x.Kind).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.SourceReference).MaximumLength(300);
    }
}

public sealed class RestrictionReleaseRequestValidator : AbstractValidator<RestrictionReleaseRequest>
{
    public RestrictionReleaseRequestValidator() => RuleFor(x => x.Note).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class ReturnToServiceRequestValidator : AbstractValidator<ReturnToServiceRequest>
{
    public ReturnToServiceRequestValidator()
    {
        RuleFor(x => x.Outcome).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(2000);
        RuleFor(x => x.Restrictions).MaximumLength(2000);
    }
}
