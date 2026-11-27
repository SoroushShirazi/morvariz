// G14-S1: equipment validation (mirrors EquipmentService guards so API and service never disagree).

using FluentValidation;

namespace DentalLab.Api.Equipment;

public sealed class RegisterEquipmentRequestValidator : AbstractValidator<RegisterEquipmentRequest>
{
    public RegisterEquipmentRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(1).MaximumLength(200);
        RuleFor(x => x.Model).MaximumLength(100);
        RuleFor(x => x.Serial).NotEmpty().MinimumLength(1).MaximumLength(100);
        RuleFor(x => x.Location).MaximumLength(200);
    }
}

public sealed class EquipmentStatusRequestValidator : AbstractValidator<EquipmentStatusRequest>
{
    public EquipmentStatusRequestValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}

public sealed class ScheduleMaintenanceRequestValidator : AbstractValidator<ScheduleMaintenanceRequest>
{
    public ScheduleMaintenanceRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(1).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class CloseMaintenanceRequestValidator : AbstractValidator<CloseMaintenanceRequest>
{
    public CloseMaintenanceRequestValidator()
    {
        RuleFor(x => x.Note).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed class LinkEquipmentAssetRequestValidator : AbstractValidator<LinkEquipmentAssetRequest>
{
    public LinkEquipmentAssetRequestValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
    }
}

public sealed class RecordCalibrationRequestValidator : AbstractValidator<RecordCalibrationRequest>
{
    public RecordCalibrationRequestValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500);
    }
}
