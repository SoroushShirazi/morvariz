# Batch85 — Document Change Management (implemented + bounded)

When a new revision lands: previous revisions preserved (ordered
history + `SupersedesRevisionId` + reason), current pointer moved,
and docs in Approved/Released/InReview reopen to Draft so the change
must pass review again. Supersede links old → new across documents.
Affected records = explicit link sets; historical operations keep
their revision reference (immutable rows).

Not built (honest boundary): automatic technical-meaning inference,
change-category classification, auto-quarantine, or notification
fan-out. The service records the facts; humans decide the response
through existing workflows.
