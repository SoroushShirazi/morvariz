// INV-1: inventory validation (mirrors InventoryService guards so API and service never disagree).

using FluentValidation;

namespace DentalLab.Api.Inventory;

public sealed class CreateItemRequestValidator : AbstractValidator<CreateItemRequest>
{
    public CreateItemRequestValidator()
    {
        RuleFor(x => x.Sku).NotEmpty().MinimumLength(1).MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Supplier).MaximumLength(200);
        RuleFor(x => x.Manufacturer).MaximumLength(100);
        RuleFor(x => x.ManufacturerProductCode).MaximumLength(50);
        RuleFor(x => x.Barcode).MaximumLength(64);
        RuleFor(x => x.TrackingMode).NotEmpty().MaximumLength(16);
        RuleFor(x => x.ItemStatus).NotEmpty().MaximumLength(16);
        RuleFor(x => x.ReorderThreshold).GreaterThanOrEqualTo(0).When(x => x.ReorderThreshold.HasValue);
    }
}

public sealed class UpdateItemRequestValidator : AbstractValidator<UpdateItemRequest>
{
    public UpdateItemRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.Supplier).MaximumLength(200);
        RuleFor(x => x.Manufacturer).MaximumLength(100);
        RuleFor(x => x.ManufacturerProductCode).MaximumLength(50);
        RuleFor(x => x.ReorderThreshold).GreaterThanOrEqualTo(0).When(x => x.ReorderThreshold.HasValue);
    }
}

public sealed class CreateLocationRequestValidator : AbstractValidator<CreateLocationRequest>
{
    public CreateLocationRequestValidator() =>
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(100);
}

public sealed class UpdateLocationRequestValidator : AbstractValidator<UpdateLocationRequest>
{
    public UpdateLocationRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Code).MaximumLength(32)
            .Matches("^[A-Za-z0-9-]{1,32}$").When(x => !string.IsNullOrWhiteSpace(x.Code))
            .WithMessage("Location code must be 1-32 characters (letters, digits, dashes).");
    }
}

public sealed class ReceiveRequestValidator : AbstractValidator<ReceiveRequest>
{
    public ReceiveRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Lot).MaximumLength(50);
        RuleFor(x => x.Currency).MaximumLength(3);
        RuleFor(x => x.Reference).MaximumLength(100);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}

public sealed class OpeningRequestValidator : AbstractValidator<OpeningRequest>
{
    public OpeningRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}

public sealed class AdjustRequestValidator : AbstractValidator<AdjustRequest>
{
    public AdjustRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.Quantity).NotEqual(0);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}

public sealed class TransferRequestValidator : AbstractValidator<TransferRequest>
{
    public TransferRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.FromLocationId).NotEmpty();
        RuleFor(x => x.ToLocationId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.OpKey).MaximumLength(100);
        RuleFor(x => x.Lot).MaximumLength(50);
    }
}

public sealed class ReserveRequestValidator : AbstractValidator<ReserveRequest>
{
    public ReserveRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.OpKey).MaximumLength(100);
        RuleFor(x => x.Note).MaximumLength(500);
        RuleFor(x => x.Lot).MaximumLength(50);
    }
}

public sealed class ConsumeRequestValidator : AbstractValidator<ConsumeRequest>
{
    public ConsumeRequestValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Reason).MaximumLength(1000);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}

public sealed class WasteRequestValidator : AbstractValidator<WasteRequest>
{
    public WasteRequestValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}

public sealed class DirectConsumeRequestValidator : AbstractValidator<DirectConsumeRequest>
{
    public DirectConsumeRequestValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.TaskId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(1000);
        RuleFor(x => x.OpKey).MaximumLength(100);
    }
}

public sealed class ReleaseRequestValidator : AbstractValidator<ReleaseRequest>
{
    public ReleaseRequestValidator() => RuleFor(x => x.Reason).MaximumLength(1000);
}

public sealed class ItemQueryValidator : AbstractValidator<ItemQuery>
{
    public ItemQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public sealed class MovementQueryValidator : AbstractValidator<MovementQuery>
{
    public MovementQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public sealed class ReservationQueryValidator : AbstractValidator<ReservationQuery>
{
    public ReservationQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
