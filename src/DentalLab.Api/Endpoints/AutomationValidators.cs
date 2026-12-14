// Phase 28: automation authoring validation. Limits mirror the EF columns:
// AutomationDefinitions.Name(160)/Description(2000)/Category(64) and
// AutomationVersions.TriggerKey(80).

using DentalLab.Application.Automation;
using FluentValidation;

namespace DentalLab.Api.Endpoints;

public sealed class AutomationDefinitionInputValidator : AbstractValidator<AutomationDefinitionInput>
{
    public AutomationDefinitionInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Category).MaximumLength(64);
        RuleFor(x => x.TriggerKey).MaximumLength(80);
    }
}
