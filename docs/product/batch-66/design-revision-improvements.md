# Design Revision & Approval Improvements (3 Items, `CaseDetail.tsx`)

Verified baseline: pinned approval card, per-decision pills, bound-version file labels, revision thread with G45-F chained range-compare, resolve/reject gated to Open with dialog-text preservation on failure.

1. Approved-version markers in the approval file picker: options for asset versions already carrying an `Approved` decision are suffixed `· {t.approved}` (computed from the already-fetched approvals list). Prevents noisy duplicate approvals; behavior unchanged (server still authoritative).
2. Stale-revision warning: open revision requests whose bound `assetVersion` is older than the current file version show `t.newerVersionAvailable` (new key ×4 locales), so nobody closes review against superseded geometry. Purely derived from `files` + `list.data` already in scope.
3. Approval reason gating: the approve form now requires the server-side minimum (reason ≥ 3 chars, `DesignApprovalService:55-57`) before submit, with the existing `t.reasonTooShort` hint — previously the 422 surfaced only after a round trip.

No approval semantics changed; no version can be silently replaced; pin/unpin flows untouched.
