// Feature 42: commercial read shapes. Money is decimal; all dates are date-only
// effective windows (half-open intervals where ValidTo is null). These shapes
// never expose other organizations' data — services always resolve the caller's org.

namespace DentalLab.Application.Commercial;

public sealed record PriceRuleDetails(
    Guid RuleId, string Name, string Type, decimal Value, string Scope,
    string TargetJson, string ClinicScopeJson, int Priority,
    DateOnly ValidFrom, DateOnly ValidTo, string Status, DateTimeOffset CreatedAtUtc);

public sealed record ContractLineDetails(
    Guid ContractLineId, Guid ItemId, string? ItemCode, string? ItemName,
    decimal? UnitPrice, decimal? DiscountPercent);

public sealed record ContractVersionDetails(
    int Version, string Reason, Guid ChangedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record ContractSummary(
    Guid ContractId, string Number, string Title, Guid ClinicId, string? ClinicName,
    string Currency, DateOnly StartDate, DateOnly EndDate, string Status,
    Guid? PriceListId, int Version, DateTimeOffset CreatedAtUtc);

public sealed record ContractDetails(
    Guid ContractId, string Number, string Title, Guid ClinicId, string? ClinicName,
    string Currency, DateOnly StartDate, DateOnly EndDate, string Status,
    Guid? PriceListId, int Version, DateTimeOffset CreatedAtUtc,
    IReadOnlyList<ContractLineDetails> Lines, IReadOnlyList<ContractVersionDetails> Versions);

public sealed record DiscountDetails(
    Guid DiscountId, string Name, string Type, decimal Value,
    decimal MinAmount, int MinQuantity, string ItemScopeJson, string CategoryScopeJson,
    string ClinicScopeJson, string Stacking, DateOnly ValidFrom, DateOnly ValidTo,
    string Status, DateTimeOffset CreatedAtUtc);

public sealed record NegotiationDetails(
    Guid NegotiationId, Guid ClinicId, string? ClinicName, Guid ItemId,
    string? ItemCode, string? ItemName, decimal UnitPrice, string Currency,
    DateOnly ValidFrom, DateOnly ValidTo, Guid? ContractId, string Reason,
    string Status, int Version, Guid CreatedByMembershipId,
    Guid? ApprovedByMembershipId, DateTimeOffset? ApprovedAtUtc, DateTimeOffset CreatedAtUtc,
    decimal? CurrentEffectivePrice, decimal? PercentageDifference);

public sealed record PriceHistoryRow(
    Guid HistoryId, Guid ItemId, string? ItemCode, Guid? ClinicId, Guid? ListId,
    Guid? ContractId, Guid? NegotiationId, decimal UnitPrice, string Currency,
    string Source, DateOnly ValidFrom, DateOnly? ValidTo, int Version,
    string Reason, DateTimeOffset CreatedAtUtc);

public sealed record PriceChangeLineDetails(
    Guid ItemId, string? ItemCode, string? ItemName, decimal OldPrice, decimal NewPrice);

public sealed record PriceChangeDetails(
    Guid ChangeId, Guid? ListId, string? ListName, DateOnly EffectiveDate,
    string Reason, string Status, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? AppliedAtUtc,
    IReadOnlyList<PriceChangeLineDetails> Lines,
    bool RequiresApproval, decimal MaxIncreasePercent);

public sealed record ApprovalDetails(
    Guid ApprovalId, string TargetKind, Guid TargetId, string Status,
    Guid RequestedByMembershipId, Guid? DecidedByMembershipId, string? DecisionReason,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? DecidedAtUtc);

public sealed record PolicyDetails(
    Guid PolicyId, string Dimension, decimal Threshold, bool Enabled, DateTimeOffset CreatedAtUtc);

public sealed record AssignmentDetails(
    Guid AssignmentId, Guid ClinicId, string? ClinicName, Guid ListId, string? ListName,
    DateOnly ValidFrom, DateOnly? ValidTo, string Status, DateTimeOffset CreatedAtUtc);

public sealed record CaseInvoicePreviewLine(
    Guid CaseLineId, Guid ItemId, string? ItemCode, string Description,
    int Quantity, decimal UnitPrice, string Source, string? SourceId, decimal LineTotal);

public sealed record CaseInvoicePreview(
    Guid CaseId, string CaseNumber, Guid ClinicId, string? ClinicName,
    string Currency, decimal Subtotal, decimal EstimatedDiscountTotal,
    DateTimeOffset CalculatedAtUtc, bool IsEstimate,
    IReadOnlyList<CaseInvoicePreviewLine> Lines, string Note);

/// <summary>Change-request submit result: either an approval was created
/// (Pending) or policy auto-approved the change (Approved).</summary>
public sealed record SubmitChangeOutcome(string Status, Guid? ApprovalId, bool ApprovalRequired);
