# Invitation Management (`InvitationsPage`)

1. **Status filter + email search** (URL-persisted `ivstate/ivq`, Batch67 pattern): Pending /
   Accepted / Revoked + case-insensitive email match, client-side over the bounded org list
   (single endpoint, no paging contract to preserve).
2. **Revoke honestly gated**: the Cancel (revoke) button renders ONLY on Pending rows;
   accepted/revoked rows show state without a dead action (server still enforces).
3. **Duplicate-invitation prevention (backend, new)**: re-inviting a pending email now fails
   with `conflict` ("revoke first, then re-invite") instead of silently creating a second
   pending row + second token email. Revoke-then-invite remains the supported resend path
   (audited, explicit, no token reuse).
4. **Pending badges on the roster** (Members page): invitees visible before acceptance,
   states only, never secrets.

Unchanged: create flow (stays on Members), anonymous accept + roster/ceiling validation,
expiry semantics, audit writes (`membership.invited`, `invitation.revoked`).
