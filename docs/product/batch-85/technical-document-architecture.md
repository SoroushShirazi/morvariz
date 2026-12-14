# Batch85 — Technical Document Architecture (implemented)

`TechDocument` (identity + lifecycle `Status` + `Access`) →
`TechDocRevision` (immutable snapshot: file **xor** external URL +
provenance + verification) → `TechDocStep` (per-revision numbered
steps) → `TechDocLink` (doc → inventory | equipment | catalog |
procedure-doc, existence-validated same-org, unique per pair).

- One migration `M78_KnowledgePlatform`: 6 tables in new `knowledge`
  schema + 14 indexes; no FKs (ADR-0008); no data changes.
- Upload never implies verification: revisions start `Unverified`;
  only `knowledge.verify` moves them to `Verified`/`Rejected`.
- Lifecycle: Draft → InReview → Approved → Released (approve/release
  need `knowledge.approve` and a verified current revision) →
  Superseded (via a same-org successor) or Archived.
  New revisions reopen Approved/Released/InReview docs to Draft —
  history is never rewritten.
- No deletion path: archive hides, revisions stay retrievable.
- Files live in `DigitalAsset`/file store (hash, soft-delete,
  tenant isolation reused); URLs are reference-only, never fetched.
- UI: Knowledge Center documents tab + detail (status actions,
  revisions, steps editor, links), verification queue.
