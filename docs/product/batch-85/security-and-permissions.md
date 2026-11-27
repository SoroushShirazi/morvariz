# Batch85 — Security & Permissions (implemented + tested)

New strings (`knowledge.read/manage/verify/approve`) reuse the dynamic
`perm:` policy provider — no new roles, no platform admin; dentist
portal ceiling untouched; Administrator role seeded with the four
strings (members keep read-only defaults; owners bypass by design).

Matrix (15 service facts + HTTP adversarial tests):

- Reads: `knowledge.read`; Restricted docs invisible to read-only
  members (blind 404 in get/search/context/queue).
- Writes: `knowledge.manage` (directory, docs, revisions, steps,
  links, lifecycle except approve/release).
- `knowledge.verify` for verification decisions (single-decision;
  re-decision conflicts); `knowledge.approve` for approve + release.
- Forged same-org targets (asset/equipment/item/reviewer) → 404;
  cross-org everything → blind 404 (manufacturers, products, docs,
  revisions, verify, links).
- Anon → 401 on all knowledge routes. Suspended orgs: reads OK,
  all writes forbidden.
- Downloads: file bytes only via the existing asset endpoints
  (existing authorization, hash, soft-delete). No doc endpoint
  streams bytes.
