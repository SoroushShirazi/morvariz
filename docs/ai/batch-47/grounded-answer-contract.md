# Grounded Answer Contract

Classification: IMPLEMENTED

## Shape (`AiGroundedAnswer`)

`{ UseCase, AnswerMarkdown, Sources[{Kind,Id,Label,OccurredAtUtc?}], Limitations[], FollowUp?, HumanReviewWarning?, DataAsOfUtc, GeneratedAtUtc, Provider, Model, Confidence? }`

- `Provider=local-deterministic`, `Model=rule-template-v1` for all Batch 47 outputs.
- `Confidence` is null (not meaningfully calibrated; never invented).

## Provenance (`AiClaimKind`)

- `VerifiedRecord`: direct persisted row (case status, event count, asset version, verdict).
- `DerivedCalculation`: server-side counts/totals (open tasks, fails, depths).
- `AiSummary`: deterministic condensation of recorded text (thread list).
- `AiInference`: NOT USED in Batch 47 outputs (any inference would be labeled + limited).
- `MissingInformation`: explicit gaps ("No inspections recorded", "in-flight activity may change counts").

## Rules

1. Every factual claim about the app traces to ≥1 `Source` (IDs are validated: `SafeIdPattern`, ≤200 chars) or is labeled missing.
2. Metrics come from server-calculated results (store counts), never model arithmetic over raw rows.
3. The model may and does say evidence is insufficient (empty lists produce explicit "none recorded" text).
4. Never fabricate: case details, task states, QC results, asset versions, manufacturing evidence, statistics.
5. UI MUST render `Sources`, `Limitations`, and `HumanReviewWarning` alongside `AnswerMarkdown` (see `laboratory-copilot-design.md`).

## Validation

`AiOutputValidator.Validate` enforces shape + bounds; violations return `unexpected` instead of an answer. Covered by `AiOutputValidatorTests` (9) + `AiCopilotTests` (validator-clean assertions).
