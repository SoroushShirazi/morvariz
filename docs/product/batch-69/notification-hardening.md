# Notification Hardening (Batch68 §14 — closed with evidence)

## 14.1 Existing-organization permission upgrade — RESOLVED
- Finding: `notifications.read` was seeded only on new orgs; pre-Batch68 orgs kept old sets.
- Mechanism (existing pattern, not a new subsystem): `MembershipService.EnsureMemberNotificationAccessAsync`
  mirrors `EnsureDentistRoleAsync` — idempotent, additive-only (grants to Administrator/Member
  roles when missing; never removes, never creates roles, never touches Dentist/portal ceiling).
- Trigger: privileged `InviteAsync` path (inviter holds `users.invite` — no self-grant possible).
  Roles UI remains the manual fallback for dormant orgs.
- Regression tests (`NotificationHardeningTests`): new orgs seed all three staff roles correctly
  (Dentist excluded); simulated old org gains the perm on invite; re-invite is a no-op;
  the invited non-owner member can actually list the inbox. 4/4 green.

## 14.2 Read/unread contract — VERIFIED + covered
Backend `SetReadAsync(read)` ↔ endpoint `PATCH {read}` ↔ both UI buttons ↔ nullable `ReadAtUtc`
all agree. Added explicit round-trip test (read→unread restores count and null stamp). No mismatch.

## 14.3 Dedupe concurrency — PROVEN (isolated Test DB, real SQL Server)
Two overlapping UoWs stage the same key; both pass the check; A commits; B gets a unique
violation translated by `EfUnitOfWork` into `ConcurrencyConflictException` (SQL 2601/2627) —
exactly 1 row exists; the loser fails closed (GlobalExceptionHandler → 409, never raw).
Test asserts type + message + row count. No multi-instance claim beyond the proven path.

## 14.4 Recipient isolation — RE-RUN GREEN
Batch68's 7 tests re-pass on the final tree (full suite 382+ below): per-user inboxes,
blind-404 ID guessing, cross-org blindness, permissionless forbidden.
