# Integration Release Matrix

Classification: REAL AND VERIFIED | INTERNAL FOUNDATION ONLY | PROVIDER REQUIRED | NOT REQUIRED FOR INITIAL RELEASE

| Integration | Contract | Auth | Sandbox | Prod | Status |
|---|---|---|---|---|---|
| CSV import (catalog) | file + mapping form, 2MiB/1000/32/2000 | `catalog.manage` | n/a (local) | n/a | REAL AND VERIFIED (suites + caps + injection-safe) |
| File upload/download | allowlist + sniff + tenant keys | `assets.*` / portal scope | n/a (local) | n/a | REAL AND VERIFIED |
| Invoice PDF | local SkiaSharp render, no external calls | `finance.read` | n/a | n/a | REAL AND VERIFIED |
| Email/SMS delivery | `IUserTokenSender` file/dev, prod metadata-only; SMS fail-closed | service-internal | Test inbox only | none | INTERNAL FOUNDATION ONLY — PROVIDER REQUIRED for real delivery |
| Scanner/CAD-CAM integration | none | — | none | none | NOT REQUIRED (file import is NOT scanner integration — do not claim) |
| Carrier/payment integrations | none | — | none | none | NOT REQUIRED (manual status/A-R only — do not claim telemetry/billing) |
| Webhooks (in/out) | none | — | none | none | NOT REQUIRED (no routes; do not claim) |
| Manufacturing devices | none | — | none | H/W REQUIRED (none present) | NOT REQUIRED (status tracking only) |
| AI providers | none approved | local-only | none | CREDENTIALS REQUIRED (DPA first) | INTERNAL FOUNDATION ONLY (deterministic templates) |

No mocked provider response is described as real. No sandbox/production verification exists for external providers because none are integrated. Failure/retry/monitoring/tenant/runbook columns apply only to REAL rows (all local, all covered by suites); the rest are explicitly out of launch scope.
