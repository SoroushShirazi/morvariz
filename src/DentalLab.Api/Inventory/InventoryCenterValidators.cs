// Phase 33 validation mirrors service guards.

using FluentValidation;

namespace DentalLab.Api.Inventory;

public sealed class CreateConversionRequestValidator : AbstractValidator<CreateConversionRequest>
{
    public CreateConversionRequestValidator()
    {
        RuleFor(x => x.FromUnit).NotEmpty().MaximumLength(16);
        RuleFor(x => x.ToUnit).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Factor).GreaterThan(0).LessThanOrEqualTo(1_000_000);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public sealed class CreateHierarchyLocationRequestValidator : AbstractValidator<CreateHierarchyLocationRequest>
{
    public CreateHierarchyLocationRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Code).MaximumLength(32);
        RuleFor(x => x.LocationType).NotEmpty().MaximumLength(16);
    }
}

public sealed class LotReceiveRequestValidator : AbstractValidator<LotReceiveRequest>
{
    public LotReceiveRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Unit).MaximumLength(16);
        RuleFor(x => x.LotNumber).MaximumLength(50);
        RuleFor(x => x.SupplierLot).MaximumLength(50);
        RuleFor(x => x.ManufacturerLot).MaximumLength(50);
        RuleFor(x => x.UnitCost).GreaterThanOrEqualTo(0).When(x => x.UnitCost.HasValue);
        RuleFor(x => x.Currency).MaximumLength(3);
        RuleFor(x => x.Reference).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}

public sealed class LotQualityNoteRequestValidator : AbstractValidator<LotQualityNoteRequest>
{
    public LotQualityNoteRequestValidator() => RuleFor(x => x.Note).MaximumLength(1000);
}

public sealed class LotRejectRequestValidator : AbstractValidator<LotRejectRequest>
{
    public LotRejectRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class LotQuarantineRequestValidator : AbstractValidator<LotQuarantineRequest>
{
    public LotQuarantineRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class CreateMaterialIssueRequestValidator : AbstractValidator<CreateMaterialIssueRequest>
{
    public CreateMaterialIssueRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Unit).MaximumLength(16);
        RuleFor(x => x.Reference).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}

public sealed class IssueDispositionRequestValidator : AbstractValidator<IssueDispositionRequest>
{
    public IssueDispositionRequestValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Unit).MaximumLength(16);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.Note).MaximumLength(1000);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}

public sealed class IssueReturnRequestValidator : AbstractValidator<IssueReturnRequest>
{
    public IssueReturnRequestValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Unit).MaximumLength(16);
        RuleFor(x => x.Kind).NotEmpty().MaximumLength(32);
        RuleFor(x => x.DestinationLocationId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.Note).MaximumLength(1000);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}

public sealed class CreateCountRequestValidator : AbstractValidator<CreateCountRequest>
{
    public CreateCountRequestValidator()
    {
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x)
            .Must(x => !x.LotId.HasValue || x.ItemId.HasValue)
            .WithMessage("A lot count requires an item.");
    }
}

public sealed class RecordCountLineRequestValidator : AbstractValidator<RecordCountLineRequest>
{
    public RecordCountLineRequestValidator()
    {
        RuleFor(x => x.CountedQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed class CountDecisionRequestValidator : AbstractValidator<CountDecisionRequest>
{
    public CountDecisionRequestValidator() => RuleFor(x => x.Note).MaximumLength(500);
}

public sealed class DisposeLotRequestValidator : AbstractValidator<DisposeLotRequest>
{
    public DisposeLotRequestValidator()
    {
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Unit).MaximumLength(16);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.ProcessReference).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}
