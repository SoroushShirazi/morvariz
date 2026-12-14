# Case 360° — Design & Data Map (Verified Before Implementation)

Base: `CaseDetail.tsx` (3830 lines) is already a rich workspace: summary card (next-action + deep link + latest activity), scroll-spy nav, lifecycle labels, treatment tabs + odontogram tooth filter, preflight blockers, Timeline history with category filter + roster-resolved actors, notes with shared/internal marking, shipments, finance (pay/cancel/issue), support tickets, production tasks + QC inspections + rework creation, design approvals + pinned card + revisions + G45-F compare, files with versions + supersede chain + Studio link, audit-trail events. Blind-404, permission gates, append-only QC, and revision immutability verified in prior batches — untouched.

Verified gaps (each checked in source before building):
1. No lifecycle progress visualization (status known only via pill + next action).
2. Header shows generic Assigned/Unassigned (roster + `actorName` available in scope) and no created date (`createdAtUtc` in DTO, unused in header).
3. Fail inspection rows lack rework linkage: `tasks.data` (in scope) carries `kind`/`sourceInspectionId`; rows show only the create button.
4. Inspection rows lack inspected-task link (`taskId` in payload, tasks in scope).
5. No case↔procurement link exists anywhere (domain has no PO↔case reference — documented limitation, NOT built). Related inventory IS possible: `Reservation.CaseId` + `GET inventory/reservations?caseId=` (endpoint supports it, `perm:inventory.read`).
6. Studio accepts only `?caseId=`; per-file links don't pass `assetId` (Batch65 Studio supports models but no deep-link entry).
7. Clinic name not linked (`ClinicId` present in `CaseDetails` service record + HTTP payload; frontend interface omitted it — no backend change needed).
8. History Timeline dots uniform (shared `Timeline` had an unused `tone` prop).

Explicitly NOT gaps (verified present): next-action engine, scroll-spy, filters, notes visibility marking, version chains, revision compare, FinanceSection, shipments, feedback, assignment flow, stale-while-revalidate refresh.
