# Security and Tenant Verification (Batch 71)

## New gates (backend, tested)
- Suspended-org write blocks: MembershipService (invite/revoke/suspend/remove/reactivate/
  set-branch/set-roles + notification backfill trigger), RoleService (create/set-perms/
  rename/delete), LeaveService (create/submit/approve/reject/cancel). Reads unaffected.
- Duplicate pending invitation → `conflict` (revoke-first flow); no token pileup.

## Verified scenarios (tests below + existing suites)
1. Anonymous users: 401 on members/audit endpoints (new endpoint test).
2. Non-admin members: users.invite-gated invites hidden; 403 paths unchanged.
3. No self-grant vector: backfill runs only on privileged invite; SetRoles/Grant paths
   unchanged (non-owner grant limits + clinic ceiling re-verified by existing suites).
4. Portal roles unbroadened: Dentist ceiling untouched (backfill + coverage tests assert).
5. Cross-org: foreign ids blind-404 (existing), foreign org list → 403 (new test).
6. Audit access unchanged (`audit.read` list, `audit.export` export); no new audit writes.
7. Suspended orgs: governance writes 403, reads 200 (new tests).
8. Membership lifecycle valid (suspend→remove→no-reactivate; revoke only pending; idempotent
   re-invite after revoke path covered by backfill test).
9. No duplicate rows from retries (409 paths unchanged; re-invite conflict tested).
10. Role updates preserve protected perms (non-owner grant test pre-existing + green).

## Process safety
- Dev read-only; Test writes via isolated harness with synthetic `gov*` users; no manual cleanup.
- No destructive git ops, no commits/pushes; Batch65–70 preserved (narrow additive hunks;
  four Batch69 recovery sites re-verified intact — Workbench + notifications untouched).
- Only Batch71-owned background servers stopped at the end; foreign PIDs/`:5173` untouched.
