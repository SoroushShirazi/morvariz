# Batch87 — Inspection Template Architecture (implemented)

`QualityTemplate` (identity + Draft→InReview→Approved→Released→
Superseded→Archived) + immutable `QualityTemplateRevision`
(checklist items as bounded JSON, ≤100 items, each with optional
code and evidence flag). Same lifecycle shape as controlled
documents, separate aggregate (different domain, different perms,
different stamping rule) — not a duplicate.

- Edits/steps land as new revisions; Approved/Released/InReview
  reopen to Draft on new revision; Superseded/Archived are frozen.
- Approve/release require `quality.override` (SoD-separated gate,
  audited); create/submit/changes/archive require `quality.inspect`.
- Selection is never automatic: inspections stamp an explicitly
  chosen, currently-released revision; stale revisions are rejected
  for new inspections and preserved on old ones.
- No external standard is referenced; a template is an internal
  workflow definition, never a certification claim.
