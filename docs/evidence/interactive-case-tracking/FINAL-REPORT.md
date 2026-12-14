# Feature 37 — FINAL-REPORT.md

## 1. Executive summary

Feature 37 **Interactive Case Tracking** is implemented as a read projection
over the authoritative Case/production/quality/scheduling/shipment/asset/
notification domains and delivered inside the existing Premium Clinic Portal.
All eleven roadmap capabilities are implemented and verified with unit,
integration, security, streaming and browser evidence; honest
“unavailable”/“Unknown” states are used where no valid source exists, and
remaining gaps are listed in LIMITATIONS.md. Nothing was committed or pushed;
no production database was touched.

## 2. Repository baseline

Branch `master`, HEAD `0fc46e3ff2780470659eda814420f5b75d702f28` (unchanged).
Feature 36 portal governance and unrelated user work remain uncommitted and
preserved. Feature 37 adds 16 new files, modifies 17, and adds migration
`M115_CaseAssetPortalVisibility`.

## 3. Roadmap confirmation

Group 5, Feature ID 37, name **Interactive Case Tracking** — unchanged.
All eleven capabilities (37.01–37.11) implemented; see REQUIREMENT-MATRIX.md.

## 4. Feature 36 dependency

Reused the real portal: shell, account gating, clinic scope, notes/files/
shipments routes, intake clarifications, i18n/RTL, session guards. No second
portal, login, or clinic identity was created.

## 5. Case domain ownership

`Case`/`CaseEvent` remain the authority; tracking adds no status writes and no
status table. Customer actions (`submit-order`, clarification respond) call
the existing owner services; every production/quality/shipment mutation by a
clinic token is denied (403) — verified.

## 6. Current production status

`CaseTrackingProjectionBuilder` maps real task/inspection/hold/shipment facts
into 17 customer statuses with one tested mapping (STATUS-MAPPING.md).
Unknown internal states map to `Unknown`, never success.

## 7. Case timeline

Real sources only: whitelisted CaseEvents, aggregate production timestamps,
inspection review approval, active holds, shipment transitions, Message
notes, portal-visible assets, clarifications, revisions. Opaque ids,
oldest-first deterministic ordering, cursor pagination, internal-exclusion
tests.

## 8. Status history

Derived transitions over the timeline plus the final current projection;
append-only sources guarantee no history rewriting; legacy gaps use
`CaseRevision` only where no event exists.

## 9. Estimated completion

Level A only: published schedule must cover every active task, else explicit
`unavailable` reasons. Estimate history from published/superseded schedule
versions. DueDate, planned, dispatch and delivery stay separate fields.

## 10. Delay notifications

Three verified rules (delivery-issue, target-date-exceeded,
schedule-later-than-target); episodes materialized as idempotent in-app
notification rows with fingerprint keys; resolution rows on source recovery;
bounded background monitor; recipient re-resolution and account gating.

## 11. Milestones

7 fixed stages; Completion only from real source timestamps; states include
Blocked/Unknown/NotApplicable; rework reopens production without erasing
history; counts shown, never percentages.

## 12. Attachments

Digital Asset pipeline reused; new explicit `PortalVisible` per case link
(migration M115 with behavior-preserving backfill); downloads revalidate the
flag; sharing/revocation endpoint under `assets.share`.

## 13. Comments

`CaseNote` Message kind = customer conversation; Decision/Approval stay
internal (verified); replies from staff appear as “Laboratory”; customer
comments notify the responsible internal member; QMS stays separate.

## 14. Clinic visibility

Tenant → org → membership → portal clinic scope → case, revalidated on every
read and before every streamed event; parent orgs gain nothing implicitly;
multi-clinic is per-membership by design.

## 15. Real-time

Authorized per-case SSE with an in-process broker; publish hooks after
committed transactions in Case/Production/Shipment/Portal/Intake; opaque
hints + REST reconciliation; access-revoked on revocation; honest
live/connecting/paused states; single-instance limitation documented.

## 16. Status transition validation

Tracking is read-only. Customer state changes happen only through the owning
workflows (idempotent draft submit, clarification responses); no endpoint
accepts client status/progress/ETA/milestone input (verified 403/404 tests).

## 17. Backend implementation (key symbols)

`Portal/CaseTrackingContracts.cs`, `Portal/CaseTrackingProjection.cs`
(pure), `Portal/CaseTrackingService.cs`, `Portal/ICaseTrackingIntegration.cs`,
`Portal/Ports/ICaseTrackingMonitorStore.cs`,
`Api/Endpoints/PortalTrackingEndpoints.cs`, `Api/Realtime/CaseTrackingBroker.cs`,
`Infrastructure/Processing/CaseTrackingMonitor.cs`,
`Infrastructure/Cases/Stores/CaseTrackingMonitorStore.cs`, plus store method
extensions (scheduling, assets, notifications, portal scopes) and migration
M115. Notifications: five new `tracking-*` event types.

## 18. Frontend implementation

`pages/PortalTracking.tsx` (workspace), `pages/PortalUpdates.tsx` (updates
panel + unread badge), `pages/CaseTrackingPreview.tsx` (internal preview +
diagnostics), `components/useCaseTrackingStream.ts` (authenticated SSE),
`i18n/portalTrackingStrings.ts` (fa/en/ar/de), integration into `Portal.tsx`
and `CaseDetail.tsx`; existing files/notes/shipments sections preserved and
kept live via a shared refresh token.

## 19. Database

Migration `M115_CaseAssetPortalVisibility` (additive, backfill, index,
reversible). Target DBs migrated: `DentalLabOs_Test_Mp26`,
`DentalLabOs_Test_Mp33_E2E`. `DentalLabOs_Dev` untouched. No production
change. DATABASE.md has details.

## 20. Integrations

Features 29–33: no consumer contracts needed; Feature 34 QualityHold and
inspections consumed (read-only); Feature 35 not touched; Feature 36 portal
reused; scheduling published allocations consumed; shipment lifecycle
consumed; Digital Asset reused + explicit sharing; identity/membership
reused; notifications reused with new event types.

## 21. Security

See VISIBILITY-AND-SECURITY.md; six dedicated security/integration tests
(cross-clinic, staff, anonymous, file sharing/revocation, internal-note
exclusion, production mutation denial, mid-stream revocation).

## 22. Tests (actual execution)

- Unit: **468 passed**, 0 failed.
- Integration: **738 passed**, 0 failed (4 m 13 s).
- Architecture: **10 passed**, 0 failed.
- Browser E2E (`mp37-evidence.spec.ts`, real Chrome + Kestrel + Vite):
  **2 passed**.
- Frontend: `vite build` passed (590 modules); Feature 37 files type-clean;
  project-wide `tsc` still blocked only by pre-existing `Landing.tsx` errors.
- Exact commands and environment: TEST-REPORT.md.

## 23. Visual evidence

7 genuine screenshots (paths/routes/roles in SCREENSHOTS.md).

## 24. Performance and reliability

Measured informally: tracking detail request completes within the
integration-suite timings (no dedicated benchmark run; no performance claim
made). N+1s bounded (tasks ≤ 200, holds ≤ 50 per case, one scheduling query
per case); timeline response ≤ 100 items; stream buffers bounded.

## 25. Known limitations

LIMITATIONS.md (aggregate production history, manual carrier refs, single-
instance SSE, no Level B ETA algorithm, in-app-only notifications, case-level
item tracking, no bulk list projection, multi-clinic per-membership model).

## 26. Acceptance matrix (Gates)

A Roadmap fidelity PASS · B Case identity/portal PASS · C Timeline PASS ·
D Production status PASS · E Status history PASS · F ETA PASS (honest
unavailable) · G Delay notifications PASS (in-app only) · H Milestones PASS ·
I Attachments PASS · J Comments PASS · K Clinic visibility PASS · L Real-time
PASS (SSE, single instance) · M Transition validation PASS · N UI/UX PASS ·
O Security/reliability PASS · P Testing/evidence PASS · Q DB/release safety
PASS (no production, additive migration).

## 27. Git and database state

Branch `master`, HEAD `0fc46e3…`; Feature 37 changes uncommitted
(16 new files, 17 modified, migration files). DB targets as in §19.

## 28. Continuation point

See CONTINUATION.md. Next roadmap feature: **38 — Digital Prescription
Experience**; this tracking slice gives it the submission/history/live
foundations it will consume.
