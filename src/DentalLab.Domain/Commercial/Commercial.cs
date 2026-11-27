// Feature 42: advanced commercial domain. Tenant == OrgId; clinic/item/list/
// contract links are Guid references re-checked by services (ADR-0008: no
// cross-schema FKs). Money is decimal. History rows are append-only; issued
// invoice snapshots are never recalculated (A1).

namespace DentalLab.Domain.Commercial;

public static class PriceRuleTypes
{
    public const string Percentage = "Percentage";
    public const string FixedAmount = "FixedAmount";
    public static readonly string[] All = [Percentage, FixedAmount];
}

public static class PriceRuleScopes
{
    public const string All = "All";
    public const string Service = "Service";
    public const string Category = "Category";
    public static readonly string[] All_ = [All, Service, Category];
}

public static class CommercialStatuses
{
    public const string Draft = "Draft";
    public const string Active = "Active";
    public const string Archived = "Archived";
}

/// <summary>Deterministic pricing rule: percentage or fixed adjustment with
/// explicit priority and optional clinic scope. Rules never override
/// negotiated/contract/list prices — they layer on top (see engine).</summary>
public sealed class PriceRule
{
    public Guid RuleId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = PriceRuleTypes.Percentage;
    public decimal Value { get; set; }
    public string Scope { get; set; } = PriceRuleScopes.All;
    /// <summary>Scope targets: item ids (Service) or category names (Category), JSON.</summary>
    public string TargetJson { get; set; } = "[]";
    /// <summary>Optional clinic scope (empty = all clinics).</summary>
    public string ClinicScopeJson { get; set; } = "[]";
    public int Priority { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; }
    public string Status { get; set; } = CommercialStatuses.Active;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class ContractStatuses
{
    public const string Draft = "Draft";
    public const string Active = "Active";
    public const string Suspended = "Suspended";
    public const string Expired = "Expired";
    public const string Terminated = "Terminated";
    public const string Archived = "Archived";
    public static readonly string[] All = [Draft, Active, Suspended, Expired, Terminated, Archived];
}

public sealed class Contract
{
    public Guid ContractId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    public string Number { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Currency { get; set; } = "USD";
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Status { get; set; } = ContractStatuses.Draft;
    public Guid? PriceListId { get; set; }
    public int Version { get; set; } = 1;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Structured commercial term: per-item unit price and/or discount
/// percent. Active contract lines participate in pricing precedence.</summary>
public sealed class ContractLine
{
    public Guid ContractLineId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ContractId { get; set; }
    public Guid ItemId { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal? DiscountPercent { get; set; }
}

/// <summary>Immutable amendment snapshot (lines as JSON). Old versions never
/// change; historical invoices keep their accept-time values anyway (A1).</summary>
public sealed class ContractVersion
{
    public Guid ContractVersionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ContractId { get; set; }
    public int Version { get; set; }
    public string SnapshotJson { get; set; } = "{}";
    public string Reason { get; set; } = string.Empty;
    public Guid ChangedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public static class DiscountTypes
{
    public const string Percentage = "Percentage";
    public const string FixedAmount = "FixedAmount";
    public static readonly string[] All = [Percentage, FixedAmount];
}

public static class DiscountStacking
{
    public const string None = "None";
    public const string BestOnly = "BestOnly";
    public const string All = "All";
    public static readonly string[] All_ = [None, BestOnly, All];
}

public sealed class Discount
{
    public Guid DiscountId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = DiscountTypes.Percentage;
    public decimal Value { get; set; }
    public decimal MinAmount { get; set; }
    public int MinQuantity { get; set; }
    public string ItemScopeJson { get; set; } = "[]";
    public string CategoryScopeJson { get; set; } = "[]";
    public string ClinicScopeJson { get; set; } = "[]";
    public string Stacking { get; set; } = DiscountStacking.None;
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; }
    public string Status { get; set; } = CommercialStatuses.Active;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class NegotiatedStatuses
{
    public const string Proposed = "Proposed";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Active = "Active";
    public const string Expired = "Expired";
    public const string Superseded = "Superseded";
    public const string Rejected = "Rejected";
    public static readonly string[] All =
        [Proposed, PendingApproval, Approved, Active, Expired, Superseded, Rejected];
}

/// <summary>Explicitly agreed clinic/service price with traceable approval and
/// validity. Only Approved/Active rows participate in pricing.</summary>
public sealed class NegotiatedPrice
{
    public Guid NegotiationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    public Guid ItemId { get; set; }
    public decimal UnitPrice { get; set; }
    public string Currency { get; set; } = "USD";
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; }
    public Guid? ContractId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = NegotiatedStatuses.Proposed;
    public int Version { get; set; } = 1;
    public Guid CreatedByMembershipId { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Append-only effective-price history (half-open intervals: a row is
/// valid from ValidFrom inclusive to ValidTo exclusive). Written by every
/// effective-price mutation in the commercial domain.</summary>
public sealed class CommercialPriceHistory
{
    public Guid HistoryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ItemId { get; set; }
    public Guid? ClinicId { get; set; }
    public Guid? ListId { get; set; }
    public Guid? ContractId { get; set; }
    public Guid? NegotiationId { get; set; }
    public decimal UnitPrice { get; set; }
    public string Currency { get; set; } = "USD";
    public string Source { get; set; } = string.Empty;
    public DateOnly ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
    public int Version { get; set; } = 1;
    public string Reason { get; set; } = string.Empty;
    public Guid ChangedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public static class PriceChangeStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Scheduled = "Scheduled";
    public const string Applied = "Applied";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Draft, Submitted, Approved, Rejected, Scheduled, Applied, Cancelled];
}

public sealed class PriceChangeRequest
{
    public Guid ChangeId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? ListId { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = PriceChangeStatuses.Draft;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? AppliedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PriceChangeLine
{
    public Guid ChangeLineId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ChangeId { get; set; }
    public Guid ItemId { get; set; }
    public decimal OldPrice { get; set; }
    public decimal NewPrice { get; set; }
}

public static class ApprovalTargets
{
    public const string PriceChange = "price-change";
    public const string NegotiatedPrice = "negotiated-price";
    public const string Contract = "contract";
    public const string PriceList = "price-list";
}

public static class ApprovalStatuses
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public const string Superseded = "Superseded";
    public static readonly string[] All = [Pending, Approved, Rejected, Cancelled, Superseded];
}

/// <summary>Generic commercial approval decision record (reuses the existing
/// audit infrastructure; this is the decision state, not a second engine).</summary>
public sealed class CommercialApproval
{
    public Guid ApprovalId { get; set; }
    public Guid OrgId { get; set; }
    public string TargetKind { get; set; } = string.Empty;
    public Guid TargetId { get; set; }
    public string Status { get; set; } = ApprovalStatuses.Pending;
    public Guid RequestedByMembershipId { get; set; }
    public Guid? DecidedByMembershipId { get; set; }
    public string? DecisionReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class ApprovalDimensions
{
    public const string PriceChangePercent = "price-change-percent";
    public const string PriceChangeAbsolute = "price-change-absolute";
    public const string NegotiatedDeviationPercent = "negotiated-deviation-percent";
    public const string DiscountPercent = "discount-percent";
    public static readonly string[] All =
        [PriceChangePercent, PriceChangeAbsolute, NegotiatedDeviationPercent, DiscountPercent];
}

/// <summary>Configurable approval policy: when a change exceeds the threshold
/// on a dimension, the change requires approval (pricing.approve).</summary>
public sealed class ApprovalPolicy
{
    public Guid PolicyId { get; set; }
    public Guid OrgId { get; set; }
    public string Dimension { get; set; } = ApprovalDimensions.PriceChangePercent;
    public decimal Threshold { get; set; }
    public bool Enabled { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class OrgPriceListAssignment
{
    public Guid AssignmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    public Guid ListId { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
    public string Status { get; set; } = CommercialStatuses.Active;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Pure rule helpers for approval-policy evaluation (unit-tested).</summary>
public static class CommercialRules
{
    public static bool RequiresApproval(
        IReadOnlyList<ApprovalPolicy> policies, string dimension, decimal value)
    {
        var applicable = policies
            .Where(p => p.Enabled && p.Dimension == dimension)
            .OrderBy(p => p.Threshold)
            .ToList();
        return applicable.Count > 0 && value > applicable[0].Threshold;
    }

    public static decimal? PercentageDifference(decimal oldPrice, decimal newPrice)
    {
        if (oldPrice == 0) return null;
        return (newPrice - oldPrice) / oldPrice * 100m;
    }

    /// <summary>Half-open interval overlap check.</summary>
    public static bool Overlaps(DateOnly aFrom, DateOnly? aTo, DateOnly bFrom, DateOnly? bTo)
    {
        var aEnd = aTo ?? DateOnly.MaxValue;
        var bEnd = bTo ?? DateOnly.MaxValue;
        return aFrom < bEnd && bFrom < aEnd;
    }

    /// <summary>Valid commercial contract state transitions (everything else is rejected).</summary>
    public static bool IsValidContractTransition(string from, string to) => (from, to) switch
    {
        (ContractStatuses.Draft, ContractStatuses.Active) => true,
        (ContractStatuses.Draft, ContractStatuses.Archived) => true,
        (ContractStatuses.Active, ContractStatuses.Suspended) => true,
        (ContractStatuses.Active, ContractStatuses.Terminated) => true,
        (ContractStatuses.Active, ContractStatuses.Expired) => true,
        (ContractStatuses.Suspended, ContractStatuses.Active) => true,
        (ContractStatuses.Suspended, ContractStatuses.Terminated) => true,
        (ContractStatuses.Terminated, ContractStatuses.Archived) => true,
        (ContractStatuses.Expired, ContractStatuses.Archived) => true,
        _ => false
    };
}
