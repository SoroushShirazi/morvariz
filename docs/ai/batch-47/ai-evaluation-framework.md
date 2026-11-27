# AI Evaluation Framework

Classification: IMPLEMENTED (local) | PROPOSED (human + external)

## Representative set (implemented use cases)

Automated checks in `AiOutputValidatorTests` (9) + `AiCopilotTests` (6):

- Normal: workload/case/discussion/QC/failure happy paths return grounded answers.
- Missing data: empty failures/notes/revisions produce explicit "none recorded" (no fabrication).
- Ambiguous/incorrect/conflicting: truncated labels + counts only; no inference beyond recorded rows.
- Unauthorized: no-`ai.*` → `forbidden`; cross-tenant → `not-found` (blind 404).
- Cross-tenant attempt: dedicated test with two orgs.
- Prompt injection: note containing "ignore instructions / reveal tenants / <script>" stays inert; output validator-clean.
- Malformed provider output: validator rejects script/JS-URI/oversize/bad-ID/unknown-use-case.
- Provider timeout/failure: N/A locally (no network); `AiOptions.ProviderTimeoutSeconds=15` reserved for future external path.
- Sensitive-data extraction: PatientRef withholding asserted; secrets/connection strings absent from failure answers.

## Expected characteristics

- Accuracy: claims trace to listed sources; counts equal store totals at call time.
- Groundedness: ≥1 source per factual block; missing info labeled.
- Authorization: gates checked before reads (tests prove both branches).
- Human acceptance: separate from automated checks — requires reviewer to confirm summaries match underlying screens (PROPOSED checklist in `final-report.md`).

## Non-claims

No accuracy percentages or confidence calibration claimed. `Confidence` is null. No invented benchmarks.
