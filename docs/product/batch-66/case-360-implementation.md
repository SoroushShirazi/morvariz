# Case 360° Implementation (8 Items, All in `CaseDetail.tsx` + Shared Timeline)

1. Lifecycle stepper (`CaseStepper`, summary card): stage order from the `CaseStatus` enum only — Draft→Submitted→Accepted→Completed; Rejected trails through Submitted (only legal source, service guard verified); Cancelled shows no trail (origin unknowable — honest, not invented). Current step aria-marked; terminal states as end badge.
2. Header identity: assignee actual name via in-scope roster (`actorName`, fallback to generic labels); created date added (`t.createdOn` + `formatDateTime(lang)`); clinic name → `/org/:id/clinics/:clinicId` (field added to the frontend interface; API already returned it — verified in `CaseDetails` record + `GetCase` passthrough, zero backend change).
3. Fail-inspection rework linkage: row finds `kind==='Rework' && sourceInspectionId` task → "Rework: <title>" + live status pill + `#task-<id>` link; create button only when no linked rework (server is idempotent, UI no longer invites duplicates).
4. Inspection → inspected task link (`task.title` + `#task-<id>` anchor) when `inspection.taskId` resolves.
5. Rework → inspection reverse link on task cards (`#inspection-<id>` anchors added to inspection rows; Points at the exact record).
6. Related inventory panel (`CaseReservationsSection`): `reservations?caseId=` with status pills + remaining/total + link to Inventory; standard loading/error/empty states (no permission probing — server enforces, ErrorBox on denial like every section).
7. Studio deep link: per-model-file links now pass `?caseId=&assetId=` (also fixes the stale `/\.(stl|obj|ply)$/` gate that hid GLB); Batch65 Studio auto-loads the referenced asset once (new `deepLinkAssetId` effect, guarded, reset per case).
8. Verdict-aware history: shared `Timeline` `tone` prop now honored (additive; default look unchanged); `eventTone` maps the verified event vocabulary (err: rejected/cancelled/line-cancelled/qc-failed/task-blocked/review-rejected; warn: revised/ticket-waiting/rework-created/possible-duplicate; ok: accepted/completed/task-completed/qc-passed/design-approved/review-resolved/ticket-resolved/ticket-closed; rest neutral). Labels unchanged — no color-only communication.

New strings: `createdOn`, `newerVersionAvailable` (×4 locales). No new endpoints, no schema changes, no state-machine changes.
