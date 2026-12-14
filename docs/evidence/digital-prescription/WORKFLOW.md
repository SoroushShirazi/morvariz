# Feature 38 — WORKFLOW.md

Real clinic journey (all steps verified in browser + API):

1. Clinic user opens **New order** (`/portal/order`) → 4-step wizard
   (Patient & schedule → Restorations → Files → Review & submit).
2. Enters opaque `PatientRef` (+ priority/due date/order notes).
3. Adds restoration units: picks catalog item (real org catalog), tooth via
   **tooth chart or FDI text** (validated `IsValidFdi`), shade (+ system),
   material, conditional implant details, **unit instructions**, quantity.
   Units are independent; switching units never overwrites another.
4. Draft auto-persists per step into a real Draft `Case`
   (`POST /portal/orders`, `PUT /portal/orders/{id}`); resume via case page;
   duplicate-submission warnings shown from `FindDuplicatesAsync`.
5. Uploads files (existing Digital Asset pipeline, terminal-case upload
   refused server-side); files listed with authorized download.
6. Reviews summary (per-unit config + unit notes + file names + duplicates)
   → **Submit order** → server-confirmed `Submitted` (idempotent retry).
7. Case page shows lines incl. unit notes, tracking (Feature 37), files,
   notes, intake clarifications, **prescription history** and **revision**
   form (Submitted/Accepted only).
8. Revision with reason (+ optional notes/due date/priority) →
   `case.revised`, status back to Submitted, lab re-reviews; terminal cases
   locked (409). History shows the new revision; lab-authored reasons stay
   hidden from the clinic.
9. Laboratory intake: existing `/cases` queue + intake review + Feature 37
   tracking consume the exact submitted lines/files/notes. Nothing in the
   prescription writes production/shipment state.
