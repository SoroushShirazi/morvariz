# Batch84 — Deterministic Assistance (no new engine)

No new advisor was built. The Batch83 deterministic surface already
answers the non-clinical assistance cases with sourced records:
handoff/version mismatch (newer-version attention), missing material
references (movement without lot), incomplete records (preflight
blockers), file duplicates (identical-SHA rejection), authorized
destinations (permission-aware next actions). A separate assistant
would duplicate these paths for no gain. Forbidden outputs (diagnosis,
selection, compatibility, tolerances, auto-approval) remain forbidden
by architecture (no such code paths exist). Status: intentionally not
built; revisit only with a concrete unserved check.
