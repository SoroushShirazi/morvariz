# Morvariz — Commercial Readiness Pack (staging-verified, NOT a launch)

> Status: preparation only. No real customers, no live billing, no published
> pricing, no external claims. Everything below is either measured on the
> isolated stack or explicitly marked PROPOSAL / UNVERIFIED.

## 1. Positioning (grounded, no superlatives)

Morvariz is a **dental-laboratory operating system**: one auditable case
record from prescription intake to delivery, with production, QC, files,
inventory, equipment, clinic collaboration, invoicing and reporting attached
to that record. Verified differentiators (each has passing E2E/API evidence
in phases 3–4):

- Tenant-scoped everything: 13/13 cross-tenant isolation checks green
  (direct-ID access, wrong-org paths, search leakage, portal clinic scope).
- Idempotent money and stock: duplicate payment returns the original row
  (200); duplicate receipt replays without double-posting (200 + replay flag).
- RowVersion concurrency with 409s; audit trail exportable as CSV.
- Honest empty/error states; no fake metrics found in product surfaces.

What it is NOT (do not claim): a CAD/CAM design suite (viewer + measurement
only — visualization, honestly labeled), an offline PWA (online-only by
design), a migration tool for arbitrary competitor systems.

## 2. Packaging — mapped to the REAL catalog (read-only mirror, do not edit)

Source of truth is `SaasPlanCatalog` (backend constant). Current plans:

- **starter** — single site core: studio, asset.library, quality,
  api.access, webhooks. No branches, no advanced analytics/workforce.
- **growth** — starter + enterprise.branches, analytics.advanced,
  reporting.advanced, workforce.
- **enterprise** — all 12 keys incl. studio.3d.advanced,
  inventory.multiwarehouse, connectors.cadcam.

Enforcement reality (verified in code + live probes): only TWO features are
backend-gated today — `enterprise.branches` (quota + entitlement check on
create) and `api.access` (Partner API + dentists portal scope). The other 10
are evaluated and displayed (`EvaluateAllAsync`, reasons like
`not-in-plan`, `trial-expired`, `grace-expired`) but do NOT gate their
modules. Packaging MUST NOT sell gating that does not exist; either extend
gates per approved policy or sell the two enforced boundaries honestly.

Legacy rule (verified live): orgs WITHOUT a subscription evaluate every
feature as allowed (`source: legacy`). Conversion to paid plans is therefore
the enforcement trigger — the business must plan migration explicitly.

## 3. Trial / subscription lifecycle (PROPOSAL — needs owner sign-off)

States implemented and tested in sandbox (mp45 evidence + phase-3 walks):
Draft → PendingActivation → Trialing (expiry-checked) → Active →
PastDue (grace-checked) / CancellationPending (works till period end) →
Suspended / Cancelled / Expired (all deny). Override system exists but
cannot resurrect dead tenants (fail-closed, verified in code).
Proposals (not policy): 30-day trial of growth; grace 7 days then read-only;
cancel keeps read + export for 90 days then anonymize (REQUIRES legal +
retention review before anyone promises it). Never promise what is not
implemented: no automatic proration display, no self-serve card update UI
verified — billing changes go through the tested sandbox flows only.

## 4. Demo script (15 minutes, synthetic data only, reproducible)

1. Doctor portal: new order wizard (patient → restoration → review → submit)
   — shows the submitted case number on success (fixed in Phase 5).
2. Lab: case appears in queue → submit → accept (permission-gated).
3. Production: assign → start (assignment required) → complete with note.
4. QC: Fail with reason → rework task → re-inspect Pass (history visible).
5. Inventory: receive lot → QC lot-accept → reserve → consume; balances reconcile.
6. Finance: invoice → issue → pay (idempotent replay demo) → statement zero.
7. Isolation story: cross-org direct access 404s (auditor view).

## 5. Metric dictionary (every metric needs source + window — no vanity)

| Metric | Source | Window | Caveat |
|---|---|---|---|
| Orgs onboarded | `tenants` registry | all-time | counts test orgs too — tag pilot orgs |
| Active orgs (WAU) | auth logins per org | 7d rolling | login ≠ value; pair with workflows |
| Cases submitted/accepted | cases table by status | daily | by clinic for doctor engagement |
| Rework rate | inspections Fail / total | 30d | quality signal, not blame |
| Stock accuracy | balances vs movements reconciliation | on demand | must stay exact; any mismatch = P0 |
| Invoice reconciliation | invoices vs payments vs statements | on demand | must stay exact |
| Authz denials (403/404 ratio) | API metrics | 1h | spike = misconfig or attack probe |

Do NOT collect: patient content for analytics, keystroke behavior, cross-org
aggregates without purpose. Analytics endpoints exist (`/analytics/*`);
product-event telemetry beyond audit logs does NOT exist — do not claim it.

## 6. Support model (proposal, staffed by the lab vendor team for pilot)

Categories: incident (service down/data risk) · functional bug (with
reproduction) · configuration · training · data issue · feature request ·
billing. Channels: in-app support desk (exists: tickets/assignments) +
documented escalation (pause → protect data → investigate → fix → verify →
owner sign-off to resume; see pilot plan). No SLA is offered until measured.

## 7. Offboarding (current capability, no promises beyond it)

Verified today: audit CSV export works (200, headers + truncation flags).
Per-entity exports exist for reports/production/integration packages; tenant
data export (`/saas/exports` request/ready/cancel flow) exists but was NOT
end-to-end verified this phase. Cancellation semantics implemented
(CancellationPending honors the paid period). Retention/deletion policy:
UNDEFINED — owner + legal review required before any promise.

## 8. Open owner decisions (BLOCKING commercial claims, not engineering)

1. Portal file upload/download for clinic users (P1): extend portal ceiling
   vs scoped per-case grant. Until decided: doctors cannot attach files.
2. Missing Cancel-case route (P2): service exists, no endpoint.
3. Trial length, grace length, post-cancel retention (legal input needed).
4. Prices: NO prices are proposed here; the price book is
   operator-published (`PublishPlanPrice`) and currently unpublished.
5. Which of the 10 display-only entitlements become enforced gates.
