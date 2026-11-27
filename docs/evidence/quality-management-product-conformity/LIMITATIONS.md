# Phase 35 — Limitations

## Not implemented in this slice

- Sampling plans/AQL, sample identity and inspection frequency.
- Measurement instrument reference/calibration linkage and precision/resolution
  policy beyond the criterion unit/min/max.
- Customer-specific requirement conflict resolution and approved-source document
  workflow.
- Supplier quality profiles/NCRs/corrective-action requests.
- Customer complaints and returned-product inspection.
- Internal quality audits and findings.
- Quality risk assessment/scales.
- Deviation/concession and a complete disposition workflow.
- CAPA follow-up/reopen linkage for an Ineffective/PartiallyEffective result and
  recurrence-trend analytics (effectiveness review itself is implemented).
- Distinct preventive actions.
- Containment actions beyond existing QualityHolds.
- Quality events/outbox and notification expansion.
- Performance/concurrency/a11y automation.

## Release readiness gaps

- Only Case/Task holds are checked; Asset/Shipment/InventoryLot holds are not
  automatically traversed for the Case.
- Material lot recall/quality impact on previously consumed material is not part
  of release readiness.
- Equipment calibration/maintenance restrictions are not interpreted as quality
  release authority.
- Shipment dispatch gating is not implemented; release and dispatch stay separate.
- CAPA release gating uses the latest effectiveness result; there is no automatic
  effect threshold, recurrence rule or follow-up action. An Ineffective action
  stays unclosed and blocks release until a later independent review (or a
  separately created action) resolves it.

## Historical data

- Existing inspections default to `PendingReview` after M112. They cannot be
  used as final release evidence until reviewed. No legacy approval was invented.
- Existing templates may have legacy checklist items; numeric/categorical
  criteria are now supported but require a named source supplied by the user.
- A Pass inspection whose recorded values conflict with its criteria cannot be
  approved; the inspector must record a corrected inspection, preserving the old
  result.

## Authority

- Organization owner can self-review/self-approve; non-owner separation is
  enforced. This is a documented policy choice, not a claim of independent
  review for owners.
- `quality.override` remains a broad existing authority.

## Evidence/analytics

- No quality-cost, FPY, supplier score or predictive metric was added.
- Existing metrics are capped and state their basis.
