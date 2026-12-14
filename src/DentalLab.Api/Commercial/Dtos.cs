// Feature 42: commercial request contracts (DTOs are NOT domain entities).
// Bound per endpoint; the service re-validates everything (defense in depth).

namespace DentalLab.Api.Commercial;

public sealed record RuleRequest(
    string Name, string Type, decimal Value, string Scope,
    string? TargetJson, string? ClinicScopeJson, int Priority,
    DateOnly ValidFrom, DateOnly ValidTo);

public sealed record RuleStatusRequest(string Status);

public sealed record EvaluateRequest(
    Guid ItemId, Guid? ClinicId, int Quantity, DateOnly? On);

public sealed record SimulateRequest(
    Guid ItemId, Guid? ClinicId, int Quantity, DateOnly? On,
    decimal? SimulatedUnitPrice, decimal? SimulatedDiscountPercent,
    decimal? SimulatedRuleAdjustment);

public sealed record ContractRequest(
    Guid ClinicId, string Number, string Title, string Currency,
    DateOnly StartDate, DateOnly EndDate, Guid? PriceListId);

public sealed record ContractStatusRequest(string Status);

public sealed record AmendContractRequest(string Reason);

public sealed record ContractLineRequest(Guid ItemId, decimal? UnitPrice, decimal? DiscountPercent);

public sealed record DiscountRequest(
    string Name, string Type, decimal Value, decimal MinAmount, int MinQuantity,
    string? ItemScopeJson, string? CategoryScopeJson, string? ClinicScopeJson,
    string Stacking, DateOnly ValidFrom, DateOnly ValidTo);

public sealed record DiscountStatusRequest(string Status);

public sealed record NegotiationRequest(
    Guid ClinicId, Guid ItemId, decimal UnitPrice, string Currency,
    DateOnly ValidFrom, DateOnly ValidTo, Guid? ContractId, string Reason);

public sealed record NegotiationDecisionRequest(string Reason);

public sealed record ChangeLineRequest(Guid ItemId, decimal NewPrice);

public sealed record ChangeRequest(
    Guid ListId, DateOnly EffectiveDate, string Reason, List<ChangeLineRequest> Lines);

public sealed record PolicyRequest(string Dimension, decimal Threshold, bool? Enabled);

public sealed record AssignmentRequest(Guid ClinicId, Guid ListId, DateOnly ValidFrom, DateOnly? ValidTo);
