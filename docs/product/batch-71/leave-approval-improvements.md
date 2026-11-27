# Leave Approval Improvements (`Members.tsx` TimeOff section)

1. **Status + member search filters** (client-side over the scoped list the server already
   returns): Draft/Submitted/Approved/Rejected/Cancelled + member-name match, with clear.
2. **Submitted-first visibility**: pending approvals remain the actionable surface; approve
   (optional note) / reject (mandatory reason) keep existing Confirm/Reason dialogs and
   server-side SoD (self-approval impossible) plus suspended-org gates (new).
3. **Away-today strip reused unchanged** (device-local date, server-independent by design).

Unchanged: Draft→Submitted→Approved/Rejected/Cancel state machine, overlap conflicts,
audit entries, no auto-approval, no deadlines, no new states. Leave stays self-service +
manager-review exactly as specified; the UI only makes the queue filterable.
