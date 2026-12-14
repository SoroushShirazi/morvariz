# Feature 38 — API.md

Base `/api/v1/portal` (auth; clinic scope server-derived). Existing portal
order routes reused; only additions/changes listed.

| Method | Route | Auth | Purpose / rules |
| --- | --- | --- | --- |
| POST | `/portal/orders` | `portal.orders.create` | Create draft. Body: `patientRef` 1–100, `priority` Normal/Rush, `dueDate`, `notes` ≤2000, `lines` 1–64. Per line: `catalogItemId` (active org item), `tooth` valid FDI, `shade` 1–50, `shadeSystem` ≤32, `material`/`implantSystem`/`implantComponentRef` ≤100, **`notes` ≤2000 (new)**, `quantity` 1–32. Returns `caseId` + `duplicateWarnings`. |
| PUT | `/portal/orders/{id}` | `portal.orders.create` | Replace draft lines/header (Draft only, 409 otherwise). Same validation. |
| POST | `/portal/orders/{id}/submit` | `portal.orders.create` | Submit draft → Submitted. Retry-safe: already-Submitted returns OK. |
| POST | `/portal/orders/{id}/revision` | `portal.orders.create` | **New.** Clinic revision of Submitted/Accepted: `reason` 3–500 required, `notes` ≤2000, `dueDate`, `priority`. Returns to Submitted + immutable revision. 409 on terminal states. |
| GET | `/portal/cases/{id}/prescription-history` | `portal.read` | **New.** `{caseId, caseNumber, status, submittedAtUtc, decidedAtUtc, events[{action, occurredAtUtc, isMine}], revisions[{revisionNumber, createdAtUtc, isMine, reason?}]}`. Events whitelisted; lab reasons hidden (null unless own). Blind 404 outside clinic. |

Unchanged but in-scope: `GET /portal/cases`, `GET /portal/cases/{id}`
(now includes per-line `notes`), `.../files` + `.../files/{asset}/content`
(upload/list/download), `.../notes`, `.../intake` + clarification respond,
`GET /portal/catalog/items`.

Error contract: problem+json (`code`, `correlationId`, `locale`); 422
validation, 404 blind (unknown/foreign/other-clinic), 403 scope/account,
409 state conflict. No endpoint accepts prices, production state, or
staff identities.
