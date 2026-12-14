# Feature 41 — API-CONTRACT.md

Base `/api/v1`. Errors follow the repository `problem+json` contract; org
mismatch → 403, unknown ids → blind 404, invalid filters → 422.

## Staff analytics (org-scoped, `perm:customer-success.read`)

| Method | Route | Query | Result |
|---|---|---|---|
| GET | `/orgs/{orgId}/analytics/customer-success/overview` | `from?`, `to?` (≤366d) | `CustomerSuccessOverview` (all twelve components + trend + follow-ups + data-quality) |
| GET | `.../clinics` | `from?`, `to?`, `segment?`, `page`, `pageSize` (≤200) | `CustomerSuccessClinicRow[]` (rank-desc, name) |
| GET | `.../clinics/{clinicId}` | `from?`, `to?` | `CustomerSuccessClinicDetail` (summary + trend + segment history + reasons) |
| GET | `.../segments` | `from?`, `to?` | `SegmentCount[]` |
| GET | `.../data-quality` | `from?`, `to?` | `DataQualityStatus` |

Validation: `from ≤ to`; window ≤366d; unknown segment → 422.
Authorization: membership active + org active + `customer-success.read`
(owners implicit). Portal-scoped memberships are rejected (403).

## Clinic feedback (portal, `perm:portal.read`)

`POST /api/v1/portal/cases/{caseId}/feedback`
`{score 1–5, comment? ≤1000, shipmentId?}` → 201 feedback.
Gates: own clinic (blind 404), writable customer account (403), case
`Completed` (409), shipment same case (422). Same append-only rows as staff
submissions — scores are recorded as given, never synthesized.

## Response hygiene

DTOs contain clinic ids/names, counts, segments and reason flags only.
Membership ids never leave the server; no patient/case PHI in analytics
payloads; challenge-free (no domain verification involved). Segment history
carries reason flags (human-readable), not raw actor data.
