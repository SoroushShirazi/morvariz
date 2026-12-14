# Batch78 — Digital Manufacturing Job Pack (Track 4, primary investment)

## Previous behavior

Production context for a case was scattered across CaseDetail anchors:
production tasks, approvals, files, reservations (Inventory page),
inspections, events. No single operational package existed; nothing
printable.

## New behavior — `frontend/src/pages/JobPack.tsx`

Route `cases/:caseId/job-pack` (App.tsx), entry link "Job pack" on the
CaseDetail production section header. Read-only assembly of authorized
records only:

1. **Header**: case number/clinic/status + back-to-case link + Print button
   (`window.print`; `jobpack-print` marker; PDF export explicitly deferred
   — no existing PDF helper fits production context, documented in
   limitations).
2. **Readiness summary** (see readiness doc): 4 rule-backed findings.
3. **Tasks**: all case tasks with status/priority/assignee/skill/due,
   notes, parent markers (`↳`), deep links to `#task-` anchors.
4. **Approved design**: the *pinned* approval only (version, decision,
   timestamp), file name from the attachments payload, Studio deep link
   (`studio?caseId=&assetId=`), link to approvals anchor, count of other
   recorded versions. If nothing is pinned: explicit missing state with
   the corrective action (pin an approved version) — never substitutes
   the newest upload.
5. **Models & files**: attachments (capped display at 20, disclosed),
   version badges, per-file Studio links.
6. **Materials**: active reservations by `caseId` (SKU links to catalog
   items, remaining/ordered, location) + latest movement context
   (type/qty from the `caseId` movements query, total shown).
7. **QC**: inspections with Pass/Fail pills + reasons + timestamps.
8. **Timeline**: newest 20 case events (cap disclosed), full history on
   the case.

## Integrity rules honored

- Pinned-version binding: uses `pinnedApprovalId`, never max(version).
- No state mutation: zero POST/PUT/DELETE on the page.
- Authorization: same `cases.read`/`tasks.read`/`inventory.read` endpoints
  as the owning pages; a denied section degrades via ErrorBox, never a
  fabricated zero.
- Freshness: per-section refresh on retry; export carries no sync claim
  (stated in limitations).

## Verification

- Mocked: job-pack test (readiness values, pinned v2 + Studio href,
  notes, SKU, event, Print button).
- Real: drills run against existing endpoints (no new API surface).
