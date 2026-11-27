# AI Output Validation

Classification: IMPLEMENTED

## Where

`DentalLab.Application/AI/AiOutputValidator.cs` — called by `LaboratoryCopilotService` before every return. Failures surface as `unexpected` (no partial answer).

## Checks

- Strict use-case allowlist (`AiUseCases.All`; unknown → reject).
- Non-empty answer; `≤ MaxAnswerChars` (4000 default from `AiOptions`).
- Source count `≤ MaxSources` (20); each source: kind non-empty ≤64, id matches `^[A-Za-z0-9][A-Za-z0-9\-_:.]{0,199}$`, label non-empty ≤300.
- Limitations ≤20 entries, each ≤500 chars.
- `FollowUp`/`HumanReviewWarning` ≤500; `Confidence` ≤120 (null in practice).
- Disallowed markup: `<script|iframe|object|embed|form|style` and `javascript:` URIs in answer/sources/limitations.
- Enum-typed suggestions: `IsAllowedValue` against explicit allowlists (used by future drafting; current advisor emits no enums).

## Command-injection guard

AI output is NEVER executed. `AiAutomationAdvisor` returns `CanActivate=false` with problems only. Any future suggested operation must pass the existing service (`cases.update`, `quality.inspect`, …) with authZ/validation/concurrency — the suggestion itself grants nothing.

## Tests

`AiOutputValidatorTests` (9): valid pass, unknown use-case, script, JS-URI, oversize, bad ID, PatientRef withholding, angle-bracket stripping, failure classification. `AiCopilotTests` asserts validator-clean on discussion/failure/case paths.
