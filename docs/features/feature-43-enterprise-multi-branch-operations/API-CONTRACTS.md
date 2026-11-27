# Feature 43 — API Contracts

All routes are authenticated; path org ids must match the caller's membership
org (403 otherwise). Cross-org/foreign ids answer blind 404s. Errors are
problem+json (`code` + `correlationId`).

## New/changed endpoints

| Method | Route | Permission | Purpose |
|---|---|---|---|
| POST | `/api/v1/cases/{id}/branch-transfer` | `cases.assign` | Request an inter-branch transfer (Pending; case does not move) |
| GET | `/api/v1/orgs/{orgId}/enterprise/branch-transfers/pending` | `cases.read` | Pending inbox (scoped: own branch; org-wide: whole org) |
| POST | `/api/v1/branch-transfers/{id}/accept` | `cases.assign` | Accept + move the case (scoped: target branch only) |
| POST | `/api/v1/branch-transfers/{id}/decline` | `cases.assign` | Decline with reason (case stays) |
| GET | `/api/v1/orgs/{orgId}/enterprise/branch-finance` | `finance.read` | Consolidated branch statements + org totals (currency-separated) |
| GET | `/api/v1/orgs/{orgId}/enterprise/branch-capacity?from=&to=` | `tasks.read` | Per-branch active cases / workcells / scheduled allocations |

Existing routes now enforce branch scope: case list/detail/create/assign,
workcell search/detail/create, enterprise overview (branch rows filtered).

## DTOs

```jsonc
// POST /cases/{id}/branch-transfer  (AssignCaseBranchRequest reuse)
{ "branchId": "guid", "reason": "string (3-1000)" }

// POST /branch-transfers/{id}/decline
{ "reason": "string (3-1000)" }

// BranchTransferDetails
{ "transferId": "...", "caseId": "...", "fromBranchId": "...", "fromBranchName": "...",
  "toBranchId": "...", "toBranchName": "...", "status": "Pending|Accepted|Declined",
  "reason": "...", "actorMembershipId": "...", "decidedByMembershipId": null,
  "decidedAtUtc": null, "decisionReason": null, "createdAtUtc": "..." }

// BranchFinanceSummary
{ "branches": [{ "branchId": "...", "branchName": "...", "code": "...", "isActive": true,
    "currency": "USD", "invoiced": 0, "paid": 0, "outstanding": 0, "invoiceCount": 0 }],
  "orgTotals": [{ "currency": "USD", "invoiced": 0, "paid": 0, "outstanding": 0 }],
  "truncated": false, "asOfUtc": "...", "note": "..." }

// BranchCapacitySummary
{ "branches": [{ "branchId": "...", "branchName": "...", "code": "...",
    "activeCases": 0, "workcellCount": 0, "scheduledAllocations": 0,
    "noCapacity": false, "from": "2026-11-11", "to": "2026-12-11" }],
  "asOfUtc": "...", "note": "..." }
```

## Error semantics

- `validation` — reason length, window bounds (≤366 days), inactive target branch.
- `not-found` — foreign/missing case, transfer, workcell, or a scoped member
  probing another branch (no existence leak).
- `conflict` — accepting a non-pending transfer, double-accept (RowVersion),
  transferring to the current branch, accepting when the target branch went
  inactive.
- `forbidden` — missing permission, scoped member creating outside their branch,
  path org mismatch.
