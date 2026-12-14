# Customer Usage Baseline (Actual Evidence)

Classification: VERIFIED (absence) | MEASURED (lab residue) — no values estimated or invented

## Finding: zero customer usage exists

- VERIFIED — No authorized commercial operation, pilot, or customer onboarding has occurred (Batches 50–53). No production telemetry, staging metrics, or customer records exist. Only `DentalLabOs_Dev` + `DentalLabOs_Test` databases exist; no staging/pilot/production DBs.
- MEASURED (Test DB residue, read-only `COUNT(*)` at Batch 54 entry): 1 org, 2 memberships, 2 cases, 0 assets, 20 outbox rows, 0 jobs, 0 audit rows — leftover synthetic fixture rows from prior test runs (Respawn-clean state varies by last run), NOT customer usage. Row counts are never treated as usage evidence.

## Per-statistic record (all categories)

Active organizations/users/clinics, case/asset/upload/job/outbox/analytics/API/manufacturing/QC/integration volumes: **0 measured, 0 estimated** — collection method N/A, tenant scope N/A, completeness N/A. Any workload figure in this batch (`workload-models.md`, `load-and-resilience-results.md`) is an explicitly labeled SYNTHETIC fixture or ASSUMPTION, never a market fact.

## Dev DB note

`DentalLabOs_Dev` holds local-development residue (e.g., ~8.7k orgs from iterative local runs). This is developer scratch data, not active customer usage, and must never be cited as adoption, volume, or demand evidence.
