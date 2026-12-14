# Batch84 — Security & Permissions

New surface, established conventions (tests: `DentalOperationsTests` 9/9
+ new HTTP matrix below):

- Operations: `perm:tasks.update` (lifecycle) / `tasks.read` (list);
  forged same-org task/case combos → blind 404 (case match enforced).
- Observations: `quality.inspect` / `quality.read`; evidence must be
  case-linked (404/422 matrix); suspended org blocks writes.
- Calibration: `equipment.manage`; cross-org equipment → 404.
- Inventory manufacturer/expiry: existing `inventory.*` perms; expiry is
  data, never a bypass.
- Prescription fields: intake perms unchanged; portal line fields ride
  existing `portal.orders.create` + server re-validation.
- Measurement tooth: `design.upload` + FDI validation (422, nothing
  stored); foreign asset stays blind 404.
- No new roles; no portal boundary change (dentist sees only own
  clinic's cases + new verbatim fields); suspended orgs blocked on all
  new writes; no patient data in URLs/logs beyond existing refs.
