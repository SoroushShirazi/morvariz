# Batch85 — Document Revision Management (implemented)

Revisions are append-only: `AddRevision` assigns `RevisionNumber =
max+1`, sets `SupersedesRevisionId` to the previous current, and
points `CurrentRevisionId` at the new row. Old rows are never edited
(except the verification decision, itself a recorded event) and never
deleted. The doc detail returns the full ordered history plus the
current pointer — any historical operation can cite its exact
revision.

Change semantics are honest: only `SupersedesRevisionId`,
`Reason`, and new source metadata are recorded. The system does not
infer technical meaning (no change-category engine, no auto quarantine
of linked records). Affected-record discovery is explicit via links
(inventory/equipment/catalog/procedure targets), and every link is
validated to exist in the same org at link time.
