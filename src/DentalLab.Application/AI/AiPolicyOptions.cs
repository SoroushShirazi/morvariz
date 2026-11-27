// MP21: AI governance policy (budget caps + kill-switch, ADR-0020). Bound from
// the same "Ai" configuration section as Infrastructure AiOptions; the fields
// mirror AiOptions so both hosts validate identically. Application owns this
// shape so CopilotService can enforce it without referencing Infrastructure.
//
// W3-ai-guard safety contract (see docs/engineering/ai-safety.md):
// - AiEnabled=false denies ALL provider composition (template only).
// - Structured PII (mobiles, national codes, emails, cards, IBANs) is
//   scrubbed by AiRedaction BEFORE any provider call, unconditionally.
// - Clinical/diagnostic requests are refused before any record read, tool
//   run, or provider call (AiClinicalGuard, OQ-S7 red line).
// - Composed output is validated fail-closed (AiOutputValidator): a reject
//   drops the answer and returns a generic error, never the raw output.

using System.ComponentModel.DataAnnotations;

namespace DentalLab.Application.AI;

public sealed class AiPolicyOptions
{
    public const string SectionName = "Ai";

    /// <summary>Kill-switch: false denies provider composition (template only).</summary>
    public bool AiEnabled { get; init; } = true;

    /// <summary>Max copilot asks per organization per UTC day (audit-counted).</summary>
    [Range(1, 100000)]
    public int DailyRequestCap { get; init; } = 500;

    /// <summary>Max provider input chars per organization per UTC month.</summary>
    [Range(1000, 100_000_000)]
    public int MonthlyInputCharBudget { get; init; } = 5_000_000;
}
