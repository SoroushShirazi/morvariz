# Batch87 — Security & Permissions (implemented + tested)

Mapping onto the existing model (no new strings, no admin bypass):

- `quality.read`: genealogy, lists, metrics, impact, template/queue reads.
- `quality.inspect`: NCR create/transitions (except resolve/close),
  investigation start/update/close, template create/revision/submit/
  changes/supersede/archive, hold create, inspection recording.
- `quality.override` (audited gate): NCR resolve/close, template
  approve/release, hold release.
- `capa.manage`: corrective-action CRUD + verify + close (verify
  additionally requires a different person than the responsible).

Matrix (15 service facts + HTTP adversarial tests): anon 401 on all
quality routes; cross-org blind 404 (NCRs, templates, genealogy,
impact, packages); forged same-org references 404; read-only members
list but cannot write; inspect-without-override cannot resolve/
close/release; suspended orgs block writes, keep reads; portal
remains separated (no quality perm in dentist ceiling, unchanged
portal contracts).
