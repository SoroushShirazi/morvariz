// M05: FluentValidation for CRM + catalog contracts (same problem+json shape via ValidationFilter).

using FluentValidation;

namespace DentalLab.Api.Crm;

public sealed class CreateClinicValidator : AbstractValidator<CreateClinicRequest>
{
    public CreateClinicValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.ContactName).MaximumLength(200);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(320).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.Preferences).MaximumLength(1000);
        RuleFor(x => x.PreferredChannel).MaximumLength(50);
    }
}

public sealed class UpdateClinicValidator : AbstractValidator<UpdateClinicRequest>
{
    public UpdateClinicValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.ContactName).MaximumLength(200);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(320).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.Preferences).MaximumLength(1000);
        RuleFor(x => x.PreferredChannel).MaximumLength(50);
    }
}

public sealed class ClinicDeactivateValidator : AbstractValidator<DeactivateRequest>
{
    public ClinicDeactivateValidator() => RuleFor(x => x.Reason).NotEmpty().MinimumLength(3).MaximumLength(1000);
}

public sealed class CreateDentistValidator : AbstractValidator<CreateDentistRequest>
{
    public CreateDentistValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(320).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Specialty).MaximumLength(100);
    }
}

public sealed class UpdateDentistValidator : AbstractValidator<UpdateDentistRequest>
{
    public UpdateDentistValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(320).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Specialty).MaximumLength(100);
    }
}

public sealed class ClinicQueryValidator : AbstractValidator<ClinicQuery>
{
    public ClinicQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public sealed class CreateCatalogItemValidator : AbstractValidator<CreateCatalogItemRequest>
{
    public CreateCatalogItemValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MinimumLength(2).MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Category).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(32);
        RuleFor(x => x.BasePrice).GreaterThanOrEqualTo(0).LessThanOrEqualTo(999_999_999);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

public sealed class UpdateCatalogItemValidator : AbstractValidator<UpdateCatalogItemRequest>
{
    public UpdateCatalogItemValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Category).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(32);
        RuleFor(x => x.BasePrice).GreaterThanOrEqualTo(0).LessThanOrEqualTo(999_999_999);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

public sealed class CatalogQueryValidator : AbstractValidator<CatalogQuery>
{
    public CatalogQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
        RuleFor(x => x.Category).MaximumLength(100);
    }
}

public sealed class CreatePriceListValidator : AbstractValidator<CreatePriceListRequest>
{
    public CreatePriceListValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.ValidFrom).LessThanOrEqualTo(x => x.ValidTo);
    }
}

public sealed class SetListPriceValidator : AbstractValidator<SetListPriceRequest>
{
    public SetListPriceValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0).LessThanOrEqualTo(999_999_999);
    }
}

public sealed class SetClinicOverrideValidator : AbstractValidator<SetClinicOverrideRequest>
{
    public SetClinicOverrideValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0).LessThanOrEqualTo(999_999_999);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}
