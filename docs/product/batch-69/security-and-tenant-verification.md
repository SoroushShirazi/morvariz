# Security and Tenant Verification (Batch 69)

## Workbench-specific (proven by `WorkbenchTests`, 6/6 + endpoint cases)
- Recipient binding: every bucket pins assignee/owner = `ctx` (`me` semantics server-side);
  no user/org id in any path to tamper with.
- Cross-org blindness: org B sees zeros/empties for org A's work (tenant pins inherited).
- Permission gates per bucket at service level (forbidden without the module perm; sections
  hidden via null counts); endpoint layer adds authenticated-only + bucket allowlist + paging
  clamps. Route group intentionally carries no module perm (a gate would lock out legitimately
  scoped users); clinic users get the honest empty state.
- Validation: unknown bucket → 422; page/size clamped; no unbounded result sets (caps:
  100/source merge, 200 reviews, pageSize ≤ 200).
- No new tables/columns; no writes at all (read-only service — suspended orgs unaffected for
  reads; start actions inherit existing write gates).

## Regression (Batch68 surface re-verified)
- `MemberPermissions`/`AdministratorPermissions` seed change: least-privilege shape kept
  (inbox-read only; no staff perms added to Member, no portal expansion). Dentist ceiling
  asserted untouched by test.
- `EnsureMemberNotificationAccessAsync`: additive-only, privileged-path trigger, tested
  idempotent; no self-grant vector (requires `users.invite`).

## Process safety
- `DentalLabOs_Dev` read-only (never migrated/written); Test writes via isolated harness
  (`DentalLabOs_Test` + Respawn) with synthetic `wb*`/`hard*` users; no prod/customer data.
- No destructive git ops, no commits/pushes; Batch65–68 docs and code preserved (narrow
  additive hunks; four Batch68 recovery sites re-verified intact before editing).
- Only Batch69-owned background servers stopped at the end; foreign PIDs/`:5173` untouched.
