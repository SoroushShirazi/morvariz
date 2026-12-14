# Decisions Required

Classification: DECISION REQUIRED | PROPOSED | EXTERNAL

## Product

1. Portal note-post under `portal.read` (F-05): introduce `portal.notes.create` or accept current shape.
2. Antimalware scanner (F-06): vendor, version/checksum pinning, quarantine behavior, per-asset verdict binding.
3. CSP/HSTS policies (F-07): per-environment rollout with page verification (Vite HMR constraint).
4. Per-org quotas / queue fairness / export budgets: resource-by-resource approval (never price-gated without Finance).
5. Cross-org analytics, group model, site-scoped resources, config catalogs, shared commercial: prior batches' gates stand.
6. AI copilot UI: renderer sanitization test required before shipping; provider DPA/retention before any external model.

## Security / Platform

7. CI secret-scan workflow + Dependabot/Renovate + migration-review gate + artifact provenance (repo has none).
8. Least-privilege DB identities (runtime vs migration vs reporting) if wanted.
9. Credential-rotation runbook owner (signing key/pepper); backup/restore RPO/RTO + phase-509 drill.

## Legal / Privacy / Compliance (EXTERNAL)

10. Retention windows, erasure workflow, portability format, controller/processor mapping, residency, subject-rights handling, processor agreements, breach-notification ownership and timelines.
11. No regime certification claimed; any ISO/SOC 2/HIPAA/GDPR assertion needs qualified assessment — engineering evidence here is input only.
