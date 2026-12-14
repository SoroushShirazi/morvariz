# Batch75 — Equipment Search & Quick Access (T9)

## Palette equipment group
- `GET /equipment?q=` (new) feeds a palette group with serial sublabels;
  bare-array responses accepted by a hardened `get()` (also future-proofs
  members-style lists). `goFirst` routes to the filtered registry
  (`/equipment?eqq=`); item click routes with the serial as the query.
- Keyboard nav covers the new group automatically (`data-palette-option`).

## Copy-link (QR alternative)
No QR dependency exists in the repo; adding one for decoration is refused.
Instead: section-level copy-link (current filtered registry URL, share-safe)
with silent private-mode degradation, plus per-row audit deep-links. Mobile
detail works through the existing responsive layout; no camera permissions
requested. If product wants QR later: encode only `/org/{id}/equipment…`
routes (never tokens/PII) — destination stays behind normal authorization.

## Responsible users
`RegisteredBy` (equipment) + `Created by` (orders) + closer names, all
roster-resolved with ID-slice fallback when `users.read` is absent. No
technician/certification concepts invented (no such domain fields).
