# Feature 42 — Approval Policies

## Dimensions

| Dimension | Meaning | Consumer |
|---|---|---|
| `price-change-percent` | max per-line increase % of a submitted change | `SubmitChangeRequestAsync` |
| `price-change-absolute` | absolute increase (reserved; threshold model ready) | `CommercialRules` |
| `negotiated-deviation-percent` | absolute deviation % of a submitted negotiation | `SubmitNegotiationAsync` |
| `discount-percent` | discount magnitude (reserved) | `CommercialRules` |

A change/negotiation **requires approval** when any enabled policy's threshold is exceeded; the strictest enabled threshold wins (`CommercialRules.RequiresApproval`). Below threshold, submissions auto-approve with an audited decision record ("Auto-approved by policy (below threshold).").

## Separation of duties

- The requester can never approve their own submission (`pricing.approve` + `RequestedByMembershipId != ctx.MembershipId` enforced in both negotiation and price-change approval) → 403.
- Policies themselves can only be created/updated with `pricing.approve`.
- A material modification after submission is impossible: drafts cannot be edited once submitted (status-gated), so approval always decides exactly what was submitted.

## Decision records

`CommercialApproval` rows carry target kind + id, requester, decider, reason, timestamps. Rejections require a reason (3–1000 chars) recorded on the approval and the request. Cancelling a submitted change cancels its pending approval. Concurrent double-approvals fail on the request's RowVersion → 409, never double-applied.

## Endpoints

- `GET/POST /orgs/{orgId}/commercial/approval-policies` — `pricing.approve` (read also `pricing.read`).
- `PUT /commercial/approval-policies/{id}` — dimension/threshold/enabled.
- `GET /orgs/{orgId}/commercial/approvals?status=` — pending inbox + decision history.
- Approve/reject per target: `/commercial/negotiations/{id}/approve|reject`, `/commercial/price-changes/{id}/approve|reject`.
