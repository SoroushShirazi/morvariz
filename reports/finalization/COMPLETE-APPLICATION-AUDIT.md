# Complete Application Audit (map, not history invention)

## Architecture map
- Frontend: Router (App.tsx + KeyedBoundary + Suspense) → AppShell (nav/TopBar/palette/drawer/bottom-nav) → 50-route
  workspace (cases/intake/queue/production/control/scheduling/cadcam/shipments/procurement/finance/reports/exceptions/
  quality/desk/release + digital: studio/design/assets/intelligence/measure/compare/reviews + org: members/roles/invites/
  branches/audit/records + commercial/saas/analytics/partners) + portal shell (`/portal/*`) + public (welcome/login/
  register/recovery/confirm/invitations/orgs-new). State: useApi + auth/lang/theme/display contexts + `dl.*` storage.
  API client (bearer memory-only, HttpOnly refresh, single-flight, CSRF re-mint, timeouts, problem mapping). i18n 4 dicts.
  PWA native SW (`/sw.js`, scope `/`). 3D: ModelViewport per pane + Studio/Design/Mesh/Precision/Comparison/ReviewRoom pages.
- Backend: `Program.cs` 60+ `Map*` (thin Ctx→org-match→service→Results/Fail) + policies `perm:*` + 6 rate limits;
  Application services (~50 domains) + Domain + Infrastructure (EF one context, ~280 sets, fail-closed tenant filters;
  Files tenant-keyed + sniff; Outbox+Jobs+7 pollers; audit append-only; delivery redacted). No cross-schema FKs.
- Infra: SQL Server (Dev/Test/Test_E2E), LocalFileStore (`filestore/`, 200MB cap), reverse-proxy TLS/static (no in-proc
  HSTS), deploy local+windows (no Docker), CI gates (build+verify+audit).

## Module inventory (status = this phase)
Auth/session/membership/roles/orgs/branches: VERIFIED base (memberless/member flows 37/37 E2E) + open H1/H3.
Clinics/doctors/patients/cases/intake/chart/job-pack: VERIFIED base + 3 stale cases selectors (31/34) + chart port.
Files/assets/attachments/roles/visibility: VERIFIED base (allowlist+sniff+tenant+PortalVisible) + buffering/retention gaps.
Studio/Design/Mesh/Precision/Comparison/Reviews/CadCam: VERIFIED base (studio 11/11) + Items 01–02 PARTIAL + 03–10 unit-only.
Production/scheduling/execution/control/forecasting: base intact (not re-run) + EquipmentCenter paging + poller/index notes.
Quality/inspections/releases/NCR/CAPA/holds/genealogy: base intact + ≤8-sample disclosure rule.
Finance/invoices/payments/price/commercial/procurement/shipments/delivery: base intact + idempotency verified historically.
Inventory/materials/lots/counts/intelligence: base intact + serializable-409 + 20k-cap notes.
Workforce/scheduling/leave: base intact. SaaS/billing/subscription/platform: base intact + M2 DevEmailDomain guard needed.
Portal (cases/order/detail/tracking/collab/approvals/branding): base intact + ceiling enforced + H2-adjacent analytics fix.
Notifications/delivery/outbox/jobs/automation/webhooks/integrations: base intact + claim/lease + jitter/backoff notes.
Knowledge/AI/copilot/search/onboarding/academy/analytics/reports/governance/records/audit/imports/ops: base intact (not
re-run); reports mutations need H3; analytics executive needed H2 (fixed).
PWA: decision C (manifest valid, SW fix applied, device proof pending).

## Data flows (representative)
Login (email+password→tokens/memberless-or-selection) → gate (session/portal/org) → AppShell (perms/roster) → case intake
(clinic/dentist/patient/lines-FDI/shade→submit→accept(snapshot+pricing)→revise→complete, idempotent) → scan upload (allowlist+
sniff+SHA+link+role) → Studio (banner/attachments/bytes→parse/measure/note/handoff/role) → production tasks → QC →
finance → shipment → portal tracking (scope+visibility gates) → notifications (dedupe) → audit (append-only).

## Evolution note
History below is `git log` on this clone (HEAD af05433): shipment-UX → batch3-finalize → batch3-integrate → batch3-followup.
Older claims in docs (217/366/604-test baselines, batch-54/58/62/63/73/100-108) are historical vs dirty tree — current-tree
numbers in TEST report supersede them. No history rewritten in this phase.

## Weaknesses / risks / recommendations
Per BACKEND + PERFORMANCE + SECURITY reports: H1/H3, Paged wiring, M135–M137, Uploads/Expensive enforcement, mesh buffering,
500-mapping, in-memory paging, fan-outs, branch-helper, validator drift, history gaps, poller/index follow-ups, orphan/retention,
three duplication, useApi abort, shell complexity. Fix order in REMAINING-ROADMAP (P0→P3).
