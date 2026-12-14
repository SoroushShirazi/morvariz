# Feature 38 — IMPLEMENTATION.md

## Purpose and exact scope

Group 5, Feature 38, **Digital Prescription Experience**: the clinic-facing
structured laboratory order form (patient → teeth → restorations → shade/
implant/material → instructions → files → validation → draft/submit →
revision/history) inside the existing Premium Clinic Portal. All 15 canonical
components implemented; Features 39/40/41 not touched.

## What changed (by layer)

**Backend (no new aggregate, no migration)**
- `CaseService.ReviseAsync`: portal-scoped clinic users (`portal.orders.create`
  + own clinic) may revise Submitted/Accepted prescriptions; reason mandatory.
- `PortalService`: per-line `Notes` passed through on create/update (was
  hardcoded `null`); `ReviseMyOrderAsync`; `GetMyPrescriptionHistoryAsync`
  (event whitelist + own revision reasons only).
- `PortalEndpoints`: `notes` added to `PortalOrderLineRequest` (+ validator
  max 2000); `POST /portal/orders/{id}/revision` (`PortalRevisionRequest`,
  reason 3–500); `GET /portal/cases/{id}/prescription-history`.
- `Program.cs`: `PortalRevisionValidator` registration.

**Frontend**
- `PortalOrder.tsx`: per-line `notes` field; `ToothPicker` (FDI permanent +
  deciduous, keyboard accessible, single-select per line, free-text FDI kept
  as the accessible alternative); conditional implant section (visible when
  catalog item matches implant, data present, or toggled); review summary
  shows unit notes.
- `Portal.tsx`: case lines show unit notes; new `PortalPrescriptionSection`
  (history + revision form) after intake clarifications.
- `PortalPrescription.tsx` (new): prescription history (localized lifecycle
  events, revision list with own reasons, submitted/decided timestamps) +
  revision form (reason/notes/due date/priority) gated to Submitted/Accepted
  + writable accounts.
- `portalPrescriptionStrings.ts` (new, fa/en/ar/de) wired into `strings.ts`.

**Domain rules reused (not duplicated)**
- FDI canonical identity + format validation (`ToothNumbering.IsValidFdi`);
  retired catalog rejection; shade required per line; length caps (shade 50,
  shade-system 32, material/implant 100, notes 2000, qty 1–32); opaque
  `PatientRef` (REQ-CSE-09, no Patient entity); price snapshots stay
  laboratory-internal; production/shipment state untouched.

## Lifecycle

Draft (editable, files attachable) → Submit (server-confirmed, idempotent
retry-safe) → Accepted/Rejected/Completed via existing lab workflow →
clinic revision (header fields only, mandatory reason → immutable
`CaseRevision`, accepted cases return to Submitted) → history preserves every
submitted state. Terminal cases refuse revision (409) and uploads (existing
rule).

## Permissions

Portal: `portal.read` + `portal.orders.create`, server-side clinic scope,
account write-gate, blind 404s. Lab: existing `cases.*`/`orders.approve`.
File association validated against own case; catalog items org-scoped.

## Localization/responsive/a11y

All new strings in 4 locales via `portalPrescriptionStrings`; RTL verified
(dir=rtl, Persian history + mobile 390px, no overflow); tooth chart is
keyboard-operable buttons with `aria-pressed`; free-text FDI input remains
the non-visual alternative; validation errors associated per unit.

## Known limitations

- No Patient entity (opaque ref by design); no shade-guide/implant/material
  catalogs (manual entry is the verified rule); per-line notes max 2000;
  revision covers header fields only (line changes stay in lab intake);
  notification of revision relies on existing tracking/in-app channels.
