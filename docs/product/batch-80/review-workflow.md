# Batch80 — Review Workflow (reuse, not rebuild)

## Decision: reuse case notes, no new review domain

A dedicated review-comment entity, review-state machine, and
notification fan-out were evaluated and deliberately NOT built:

- Case notes already provide: asset anchoring (`AttachmentAssetId`
  must be linked to the case), kinds (Message/Decision/Approval),
  one-level threading (`ReplyToNoteId`), append-only history,
  author + timestamps, org/case scoping with blind 404s.
- A new state machine (Draft → Requested → Completed...) would invent
  lifecycle semantics no business rule defines, and a "completed"
  flag could be misread as clinical approval. Documented as D-item.

## What Batch80 ships instead

Studio "Review notes" panel: notes filtered to the loaded asset,
post Message/Decision with the asset pre-attached, reply threading,
append-only messaging in the UI. Same endpoint, service, permissions,
and audit as CaseDetail notes (`perm` inherited from the notes routes;
suspended-org and cross-tenant behavior identical).

## Notifications

No new notification rules: posting a case note does not fan out (no
existing per-note fan-out exists to reuse). Assignment/QC/rework
notifications from Batch68 remain the only producers. Rationale
recorded: notification spam from routine inspection chatter would
violate the no-spam rule without a defined recipient rule.

## History

Review history = case notes timeline (immutable, server-ordered),
surfaced per asset in Studio and per case in CaseDetail. No separate
review-history store; no audit exposure beyond existing permissions.
