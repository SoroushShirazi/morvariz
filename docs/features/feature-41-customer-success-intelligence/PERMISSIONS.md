# Feature 41 — PERMISSIONS.md

New permission: `customer-success.read` (in `PermissionCatalog.All`,
outside the portal ceiling — clinic users can never hold it).

## Matrix

| Actor | Overview/clinics/detail/segments/data-quality | Portal feedback |
|---|---|---|
| Owner | ✅ (implicit all) | n/a |
| Staff with `customer-success.read` | ✅ | n/a |
| Staff without the permission | 403 | n/a |
| Clinic user (own org) | 403 | ✅ own clinic, completed case, writable account |
| Clinic user (other clinic's case) | 403 | blind 404 |
| Anonymous | 401 | 401 |
| Other-org member (any role) | 403 | 403/404 |
| Revoked membership / disabled org | 401 / 403 | 401 / 403 |

## Enforcement

- Endpoints: `RequireAuthorization("perm:customer-success.read")` + service
  revalidation (active membership, token version, active org).
- Org match: route orgId vs membership org → 403 (no enumeration).
- Portal feedback: portal scope + account gates in `FeedbackService
  .SubmitPortalAsync` (same pattern as F38/F39 portal writes).
- Frontend: analytics nav remains `reports.view`-gated; the workspace shows
  the localized 403 state when the user lacks the permission; a clinic user
  navigating directly sees the error box, never data.
- Segment history writes are server-side and idempotent — no client input.

## Boundaries preserved

Internal assessments (at-risk, follow-up ranks, complaint analysis) never
reach portal users; clinic users keep only their own case feedback path.
Feature 36 portal ceiling untouched.
