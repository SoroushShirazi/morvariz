# Phase 35 — Quality governance

## Permissions reused

- `quality.read` — read templates, inspections, NCRs, holds, metrics, release
  readiness and release history.
- `quality.inspect` — record inspections/observations, create NCRs, start
  investigations, create holds, request a quality release.
- `quality.override` — approve/reject inspection results, approve/reject a
  release, restrict an approved release, release a hold, approve/release
  templates, resolve/close an NCR.

No new permission was invented. The universal `quality.override` bypass remains
the existing platform authority and is documented as a risk.

## Separation of duties implemented

- Non-owner inspectors cannot approve their own inspection result.
- Non-owner requesters cannot approve their own release.
- Existing corrective-action verification requires a verifier different from
  the responsible member.
- CAPA effectiveness review requires a reviewer different from both the
  responsible member and the implementation verifier.
- The organization owner may self-review/self-approve because the owner is the
  existing highest authority in this platform; this is explicit, audited, and
  not presented as independent review.

## Inspection approval rules

- Only `PendingReview` or `ChangesRequested` can be reviewed.
- Approve may be applied to Pass or Fail results; approval confirms the recorded
  result, not the product.
- Reject and ChangesRequested require a note.
- Pinned templates require evidence for each `requiresEvidence` checklist item.
- Review writes an audit event and a Case history event.

## Criteria governance

- Numeric and categorical criteria must name an approved source (`source`).
- The platform validates structure, units, min/max and allowed values; it does not
  validate that the source document is clinically appropriate or legally approved.
- Test fixtures used in E2E are labelled as non-laboratory values.
- Criteria are pinned by template revision; historical inspections keep their
  revision.

## Release decision rules

- Request requires `quality.inspect`; readiness must not be Blocked or Unknown.
- A verified or closed corrective action also blocks release unless its latest
  independent effectiveness result is `Effective`.
- Pending release requests are returned idempotently instead of duplicated.
- An existing Approved release blocks a new request.
- Approve re-evaluates live readiness; if it became Blocked or Unknown, approval
  is rejected.
- Reject requires a note.
- Restrict requires an Approved release and a reason; the original approval
  fields remain.
- Release never dispatches a shipment or completes a Case.

## Policy gaps

The following policies are not modelled because the repository has no verified
policy source: numeric tolerances, AQL/sampling plans, CAPA effectiveness
windows, escalation thresholds, retention periods, supplier scoring scales and
electronic-signature law. The UI and API do not invent them.
