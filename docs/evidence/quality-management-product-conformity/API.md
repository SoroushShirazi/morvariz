# Phase 35 — API

All routes require authentication. Organization path `orgId` must match the
caller's server-side membership context.

## Inspection review

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/orgs/{orgId}/quality/inspections/pending-review?limit=50` | `quality.read` | Pending/changes-requested review queue |
| POST | `/api/v1/quality/inspections/{inspectionId}/review` | `quality.override` | Approve, reject or request changes |

Request:

```json
{ "decision": "Approve", "note": "Result and evidence verified" }
```

`decision` is `Approve`, `Reject` or `ChangesRequested`. Reject/Changes require a
note of at least 3 characters. Approve checks required checklist evidence when
the inspection is pinned to a template revision.

## Inspection execution workspace

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/cases/{caseId}/inspections/{inspectionId}/workspace` | `quality.read` | Pinned criteria, observations, evaluations and review state |

Existing routes reused:
- `GET /api/v1/quality/templates` and revision routes for released plans.
- `GET /api/v1/cases/{caseId}/inspections`.
- `POST /api/v1/cases/{caseId}/inspections`.
- `POST /api/v1/cases/{caseId}/inspections/{inspectionId}/observations`.

Template revision `itemsJson` may include `resultType`, `unit`, `min`, `max`,
`allowedValues`, `method`, `source`, `required`. Numeric/categorical criteria
require a named source. Observations against a pinned plan must match a
characteristic; numeric results require the criterion unit and receive a computed
Pass/Fail.

## CAPA effectiveness

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/quality/actions/{actionId}` | `quality.read` | Corrective action and latest effectiveness state |
| GET | `/api/v1/quality/actions/{actionId}/effectiveness` | `quality.read` | Append-only effectiveness review history |
| POST | `/api/v1/quality/actions/{actionId}/effectiveness` | `capa.manage` | Record an independent effectiveness review |

Body:

```json
{
  "method": "User-supplied method, 3-1000 chars",
  "windowStart": "2026-10-01",
  "windowEnd": "2026-10-31",
  "result": "Effective | PartiallyEffective | Ineffective | Inconclusive",
  "evidenceAssetId": null,
  "note": "User-supplied effectiveness note, 3-2000 chars"
}
```

Rules: the action must be `Verified`; the reviewer must differ from the
responsible person **and** the implementation verifier; the window must already
have ended; evidence, when supplied, must be a case-linked asset. The platform
does not supply an effectiveness threshold, sampling rule or window. Prior
reviews are never overwritten.

Closing an action now additionally requires its latest effectiveness result to
be `Effective`. The product release readiness check `capa-effectiveness` is
blocked for any verified/closed action whose latest result is missing or not
`Effective`.

## Product quality release

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/orgs/{orgId}/quality/releases/readiness?caseId={caseId}` | `quality.read` | Live release readiness checks |
| GET | `/api/v1/cases/{caseId}/quality-releases` | `quality.read` | Release history |
| POST | `/api/v1/cases/{caseId}/quality-releases` | `quality.inspect` | Request release |
| POST | `/api/v1/quality/releases/{releaseId}/decision` | `quality.override` | Approve or reject |
| POST | `/api/v1/quality/releases/{releaseId}/restrict` | `quality.override` | Restrict an approved release |

Request/decision bodies:

```json
{ "note": "Final quality release approved" }
{ "decision": "Approve", "note": "..." }
{ "reason": "Post-release complaint under investigation" }
```

## Response semantics

- Readiness `decision`: `Ready`, `ReadyWithWarnings`, `Blocked`, `Unknown`.
- Check `status`: `Pass`, `Warning`, `Blocked`, `Unknown`.
- Checks carry source domain, optional source reference and detail lines.
- Release status: `Pending`, `Approved`, `Rejected`, `Restricted`.
- Snapshot JSON is stored server-side; it is not exposed as a raw API field.
- Approval re-evaluates live readiness; a stale approval cannot succeed.

## Errors

| Situation | HTTP |
|---|---|
| Missing/invalid auth | 401 |
| Org or branch mismatch | 403 |
| Missing permission | 403 |
| Foreign inspection/case/release | 404 |
| Invalid decision/note | 400 validation |
| Already reviewed/decided | 409 |
| Readiness Blocked/Unknown at request or approval | 409 |
| Concurrent modification | 409 |

No route releases a quality hold, dispatches a shipment, completes a Case or
changes inventory/equipment state.
