// Phase 32: typed equipment eligibility. The result is explainable and never
// inferred from a name/category. Capability must be explicitly approved and
// effective; availability comes from the single availability calculator;
// qualification is consulted only when an explicit mandatory training
// requirement exists for this equipment.

using DentalLab.Application.Equipment.Ports;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Workforce;
using DomainEquipment = DentalLab.Domain.Equipment.Equipment;

namespace DentalLab.Application.Equipment;

public static class EligibilityDecisions
{
    public const string Eligible = "Eligible";
    public const string Ineligible = "Ineligible";
    public const string Restricted = "Restricted";
    public const string Unknown = "Unknown";
    public const string RequiresReview = "RequiresReview";
}

public sealed record EquipmentEligibilityView(
    Guid EquipmentId,
    string OperationCode,
    string Decision,
    IReadOnlyList<AvailabilityReasonView> Reasons,
    IReadOnlyList<string> CapabilitySources,
    string? QualificationState,
    DateTimeOffset EvaluatedAtUtc,
    string EquipmentRowVersion);

public static class EquipmentEligibilityEvaluator
{
    public static EquipmentEligibilityView Evaluate(
        DomainEquipment equipment,
        string operationCode,
        EquipmentCenterFacts facts,
        EquipmentAvailabilityView availability,
        IReadOnlyList<EquipmentAuthorization> authorizations,
        bool requiresOperatorAuthorization,
        Guid? operatorMembershipId,
        DateTimeOffset now)
    {
        var reasons = new List<AvailabilityReasonView>();
        var sources = new List<string>();
        var operation = (operationCode ?? string.Empty).Trim();
        var capabilities = facts.Capabilities
            .Where(c => c.EquipmentId == equipment.EquipmentId
                && string.Equals(c.OperationCode.Trim(), operation, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var effective = capabilities.Where(c => c.EffectiveFrom <= today
            && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= today)).ToList();
        var approved = effective.Where(c => c.Approved).ToList();
        string decision;

        if (capabilities.Count == 0)
        {
            decision = EligibilityDecisions.Unknown;
            reasons.Add(new("capability-not-configured",
                $"No capability record exists for operation '{operation}'.",
                ReasonSeverity.Blocking, "capability", null, null));
        }
        else if (effective.Count == 0)
        {
            decision = EligibilityDecisions.Ineligible;
            reasons.Add(new("capability-expired",
                $"Every capability record for '{operation}' is outside its effective date range.",
                ReasonSeverity.Blocking, "capability", capabilities[0].CapabilityId, null));
        }
        else if (approved.Count == 0)
        {
            decision = EligibilityDecisions.RequiresReview;
            reasons.Add(new("capability-not-approved",
                $"Capability records for '{operation}' exist but none is approved.",
                ReasonSeverity.Blocking, "capability", effective[0].CapabilityId, null));
        }
        else
        {
            decision = EligibilityDecisions.Eligible;
            sources.AddRange(approved.Select(c => c.Source.Trim()).Distinct(StringComparer.OrdinalIgnoreCase));
        }

        foreach (var reason in availability.Reasons.Where(r => r.Severity == ReasonSeverity.Blocking))
            reasons.Add(reason);

        if (availability.State == AvailabilityStates.Unavailable)
            decision = EligibilityDecisions.Ineligible;
        else if (availability.State == AvailabilityStates.RequiresReview
                 && decision == EligibilityDecisions.Eligible)
            decision = EligibilityDecisions.RequiresReview;
        else if (availability.State == AvailabilityStates.Restricted
                 && decision == EligibilityDecisions.Eligible)
            decision = EligibilityDecisions.Restricted;

        string? qualificationState = null;
        if (requiresOperatorAuthorization)
        {
            if (!operatorMembershipId.HasValue)
            {
                qualificationState = "NotProvided";
                reasons.Add(new("qualification-required",
                    "This equipment has a mandatory training requirement; an operator membership is required for evaluation.",
                    ReasonSeverity.Warning, "qualification", null, null));
                if (decision == EligibilityDecisions.Eligible)
                    decision = EligibilityDecisions.RequiresReview;
            }
            else
            {
                var matching = authorizations
                    .Where(a => a.EquipmentId == equipment.EquipmentId
                        && a.MembershipId == operatorMembershipId.Value
                        && string.Equals(a.Operation.Trim(), operation, StringComparison.OrdinalIgnoreCase)
                        && a.Status == AuthorizationStatus.Active
                        && (!a.ValidUntilUtc.HasValue || a.ValidUntilUtc.Value >= now))
                    .OrderByDescending(a => a.ValidUntilUtc).FirstOrDefault();
                qualificationState = matching is null ? "Missing" : "Valid";
                if (matching is null)
                {
                    reasons.Add(new("qualification-missing",
                        "No active, unexpired equipment authorization covers this operator and operation.",
                        ReasonSeverity.Blocking, "qualification", null, null));
                    if (decision == EligibilityDecisions.Eligible)
                        decision = EligibilityDecisions.Ineligible;
                }
            }
        }
        else
        {
            qualificationState = "NotRequired";
        }

        return new EquipmentEligibilityView(equipment.EquipmentId, operation, decision, reasons,
            sources, qualificationState, now, Convert.ToBase64String(equipment.RowVersion));
    }
}
