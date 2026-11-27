# Member Management Improvements (`Members.tsx`)

1. **Search + status filter + role filter + pagination** (URL-persisted `mq/mstatus/mrole/
   mpage/msize`, Batch67 pattern): name/email substring, Active/Suspended/Removed, any org
   role. Bounded page sizes (PAGE_SIZES, default 25); list stays bounded on large rosters.
2. **Remove-with-reason action** (previously endpoint-only): Suspended members show Remove
   (Active members must suspend first — UI mirrors the backend lifecycle); mandatory reason
   via the existing ReasonDialog; refresh on success, error surfaced, no false completion.
3. **Pending-invitation badges**: invited-but-not-joined emails show `invitePending` on the
   matching roster row (states only, tokens never leave the server).
4. **Draft-URL sync**: applied filters always reflect in the form (overview drill-downs and
   shared links never show stale drafts).

Unchanged: suspend/reactivate/roles/branch/capabilities flows (reused, verified intact);
server remains the authority (no client perm gates added).
