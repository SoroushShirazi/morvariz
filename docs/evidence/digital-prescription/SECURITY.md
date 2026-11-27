# Feature 38 — SECURITY.md

## Permission matrix (verified in code)

| Operation | Clinic user (`portal.orders.create`) | Lab (`cases.*`, `orders.approve`) |
| --- | --- | --- |
| Create/edit draft (own clinic) | allow (Draft only) | allow (`cases.create/update`) |
| Upload/list/download own-case files | allow (writable account; terminal cases refused) | allow via lab routes |
| Submit own draft | allow (idempotent) | n/a |
| Revise own Submitted/Accepted | allow (reason required) | allow (`cases.update` path) |
| Read own prescription history | allow (own reasons only) | allow (full, via lab routes) |
| Edit Submitted without revision | denied (409) | denied (must use revision path) |
| Mutate production/shipment/quality | denied (403/404 verified) | via owning workflows only |
| Other clinic's data | blind 404 (verified) | org-scoped + `cases.read` |

## Enforcement

- Server-side clinic scope on every call (`PortalClinicId` from
  `DentistPortalScope`, never client input); membership + org state rechecked
  per request; closed accounts deny reads, restricted/dormant deny writes.
- Per-line catalog items re-resolved org-side at write time (retired → 422);
  asset association requires existing own-case link; FDI validated
  server-side (`ToothNumbering.IsValidFdi`); notes length-capped; no HTML
  executed (plain-text render, `dir=auto`).
- IDOR tests: other-clinic history/revision → 404; dentist B cannot touch
  dentist A's prescription; anonymous/staff portal mutations denied.
- Privacy: opaque `PatientRef` only (no Patient PII store); no prices,
  assignees, staff identities, or storage keys in portal payloads; screenshots
  use synthetic `F38-*` refs.

## Audit

Draft create/update/submit/revision + file upload + clarification answers
write `case.*`/`portal.*` audit rows with actor + timestamp (existing
`IAuditWriter`). History itself is append-only (`CaseEvent`/`CaseRevision`).
