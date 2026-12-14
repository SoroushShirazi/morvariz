# Database Integrity Review

## Verified 2026-11-15

- Single dev DB (`DentalLabOs_Dev`): 3 real users/orgs after guarded scrub.
- Test DB lifecycle: create → EF migrate (M122–M126 applied) → seed → run → drop. Isolated Test_E2E running now.
- Additive-only migration convention intact; no destructive migration executed.
- Refresh/re-login persistence covered by reload e2e helpers.

## Checks queued for this pass

- Orphan audit: no memberships/users/orgs referencing missing rows after runs.
- Concurrency: refresh-token reuse race covered by design (tested); double-submit e2e where applicable.
- Financial precision: no float money paths introduced (grep touched files during fix loop).
- Timezone handling: UTC storage + locale display (verified in locale specs).
