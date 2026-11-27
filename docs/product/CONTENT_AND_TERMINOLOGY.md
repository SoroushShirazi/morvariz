# Morvariz — Content & Terminology Guide (verified against `frontend/src/i18n/strings.ts`)

Authoritative product wording for fa/en/ar/de. All terms below are live dictionary
values (not aspirations). Machine-readable codes (statuses, actions, routes) are
never renamed for display; presentation mapping lives in `StatusText`
(`frontend/src/components/ui.tsx`) with raw-code fallback.

## Core domain terms (key → fa / en / ar / de)

| Concept (key) | fa | en | ar | de |
|---|---|---|---|---|
| cases | پرونده‌ها | Cases | الملفات ⚠️ | Fälle |
| clinics | کلینیک‌ها | Clinics | العيادات | Praxen |
| dentists | دندان‌پزشکان | Dentists | أطباء الأسنان | Zahnärzte |
| members | اعضا | Members | الأعضاء | Mitglieder |
| catalog | کاتالوگ | Catalog | الكتالوج | Katalog |
| shipments | مرسوله‌ها | Shipments | الشحنات | Sendungen |
| invoices | صورتحساب‌ها | Invoices | الفواتير | Rechnungen |
| inventory | انبار | Inventory | المخزون | Inventar |
| queue (work) | صف کار | Work queue | قائمة العمل | Arbeitsliste |
| audit | ممیزی | Audit | سجل التدقيق | Audit |

⚠️ Known inconsistency: ar `cases` renders الملفات ("files"), colliding with
attachment files. Kept deliberately pending native review — changing a nav-level
clinical term on non-native judgment risks worse harm. Tracked, not silently fixed.

## Status presentation (`StatusText`: code → key, fallback raw code)

Case: Draft→stDraft, Submitted→stSubmitted, Accepted→stAccepted,
Rejected→stRejected, Completed→taskCompleted, Cancelled→stCancelled.
Task: Open→taskOpen, InProgress→taskInProgress, Blocked→taskBlocked (+Completed/Cancelled above).
Ticket: Open/InProgress/…→ticketOpen/ticketInProgress/ticketWaiting/ticketResolved/ticketClosed/ticketCancelled;
categories→catRequest/catComplaint/catCorrection/catDeliveryFollowUp; priority→normal/rush.
Shipment: Draft/Ready(stReady)/HandedOver(stHandedOver)/Delivered/Failed/Returned.
Invoice: Draft/Issued(stIssued)/PartiallyPaid(stPartiallyPaid)/Paid/Cancelled.
Procurement: PR Draft/Submitted/Approved(stApproved)/Rejected/Cancelled;
PO Draft/Sent(stSent)/PartiallyReceived(stPartiallyReceived)/Received(stReceived)/Closed/Cancelled.
Reservation: Active(stActive)/Consumed(stConsumed)/Released(stReleased).
Import: Previewed(stPreviewed)/Executed(stExecuted)/Failed + outcomes
valid/invalid/duplicate/created/skipped-duplicate (stValid/stInvalid/stDuplicate/stCreated/stSkippedDuplicate).
Ops health: available/degraded/unavailable/unverified (stAvailable/stDegraded/stUnavailable/stUnverified).
Membership: Active/Suspended/Removed (memberActive/memberSuspended/memberRemoved).
Invitation: Pending/Accepted/Revoked (invitePending/inviteAccepted/inviteRevoked) + real expiry date.

Tones stay per-usage (Pill `tone`); labels carry meaning, never color alone.
Unknown future codes render raw (safe degradation, never blank).

## Directional language

- `FwdArrow` (inline-end) for progression, `BackArrow` (inline-start) for return;
  decorative `aria-hidden`; pagers carry `prevPage`/`nextPage` names.
- LTR date/value ranges (`from → to`) stay unmirrored inside `tnum` islands.

## Error language

Single localized message per failure via `interpretApiError` (stable problem
`code` → dictionary; backend titles/details never displayed). Transport failures
report honestly; anti-enumeration responses never confirm nor deny accounts.

## Known limitations (tracked, not hidden)

1. `.eyebrow` uppercase + 0.12em tracking applies to fa/ar labels (pre-existing;
   changing it touches every page — Batch G decision).
2. `st*` keys are consumed via data-driven lookup, so the static i18n checker
   lists them as unused; runtime wiring verified by E2E across locales.
3. ar clinical/atonal nuances (see ⚠️ above) need native review; recorded, not machine-fixed.
4. Bare `<Empty />` — CLOSED as a backlog (10 defensive sites remain, all
   intentional): Release 3 + Ops 1 + ClinicDetail intel/onboarding/statement
   nulls + CatalogItemDetail price null + Procurement intel + CaseDetail
   fallback are `!data` null-branches where specific text could lie about a
   transient state; each is documented at its call site context. Everything
   reachable now names its own emptiness: Cases/Clinics/Catalog lists +
   matches, Home activity/actions/commercial/prices, Finance forecast,
   Members/Roles/Branches/Invitations/Audit, Pricing lists/prices, CaseDetail
   history/lines/files/revisions, ClinicDetail dentists/overrides/
   statement-lines — all ×4 (fa/en/ar/de) with E2E cover on the high-traffic
   surfaces (cases, dashboard, ux-hardening specs).
