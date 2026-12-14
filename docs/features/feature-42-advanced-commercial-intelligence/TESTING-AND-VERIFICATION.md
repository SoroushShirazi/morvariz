# Feature 42 — Testing & Verification

Exact commands and outcomes (all on branch `master`, HEAD `f856007`, working tree uncommitted).

## Unit tests

```
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj --no-restore
```
Result: **Passed (full suite)**; commercial subset: **39/39 passed** (`--filter FullyQualifiedName~Commercial`). Covers precedence, rule ordering/ties/scopes/exclusions, discount stacking (None/BestOnly/All + sequential compounding), clamping, 4-dp rounding, determinism, approval thresholds, half-open overlap, contract transitions.

## Architecture tests

```
dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj --no-restore
```
Result: **10/10 passed**.

## Integration tests

```
$env:DentalLab_TestConnection = "Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;"
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --no-build
```
Result: **785/785 passed** (final run 8 m 58 s, log `$env:TEMP\f42-full-integration3.log`, after the invoice-provenance strengthening).

`CommercialTests` (16 tests) cover: standard price-list quote with explanation; org-specific assignment precedence + end; negotiated auto-approval + threshold approval + self-approval block; contract pricing + amendment versioning; contract overlap conflict; discount eligibility + archiving; price increase submit/approve/apply + history; below-threshold auto-approve; rejection leaves prices untouched; cross-org isolation; **issued-invoice immutability — charged amount AND captured commercial terms (price-list source, rule, discount) survive later price changes**; concurrent apply idempotency; case preview estimate; simulation never persists; permission denials.

## Frontend

```
npm run typecheck   → 0 errors
npm run check:i18n  → 0 problems (4349 base keys × 4 locales)
npm run build       → vite build ok
```
(frontend directory)

## Browser E2E

Stack: `scripts/start-e2e-stack.ps1 -Db E2E -ApiPort 5299 -WebPort 5290` (DB `DentalLabOs_Test_E2E`, migrated to M119).

```
$env:E2E_API_URL='http://127.0.0.1:5299/api/v1'; $env:E2E_WEB_URL='http://127.0.0.1:5290'; $env:E2E_DB_NAME='DentalLabOs_Test_E2E'
npx playwright test e2e/mp42-evidence.spec.ts --project=desktop-1280
```
Result: **1/1 passed** (10.7 s). Mobile-390 project: skipped by the shared viewport gate (mobile capture included inside the run).

The spec seeds real data through the API (clinic, catalog item, price list, rule, contract + line + activation, discount, negotiation + auto-approval, price change + apply), asserts the engine's numbers exactly (negotiated 95 → +5% rule = 99.75 unit → 4× = 399 − 10% discount = **359.10**), asserts cross-org 404s, then drives the UI in EN and FA RTL and captures 8 screenshots.

## Migration verification

```
dotnet ef migrations has-pending-model-changes --project src/DentalLab.Infrastructure --startup-project src/DentalLab.Infrastructure
```
Result: **No changes have been made to the model since the last migration.** M119 applied to both test databases.

## Not executed / skipped

- Mobile-390 Playwright project (skipped by the shared viewport gate, by design — same convention as features 37–41).
- No load/perf soak was run; scale guidance lives in KNOWN-LIMITATIONS.md.

## Incident note (integrity)

On 2026-11-10 23:36 local time, an external `git`-level restore reverted tracked-file modifications for features 37–42 mid-implementation (untracked files survived). All lost wiring was rebuilt and re-verified: the full integration suite (785), unit, architecture, frontend and E2E runs above are on the rebuilt code. No production data was touched at any point.
