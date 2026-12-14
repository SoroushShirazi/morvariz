# Batch87 — Audit & Evidence Integrity (reuse verified)

No new audit mechanism. Every state change writes the existing
pipeline: NCR opened/transitioned/linked, investigation
started/updated/closed, actions created/completed/verified/closed,
templates created/revised/submitted/approved/released/superseded/
archived, holds placed/released, plus the pre-existing inspection,
rework, and operation events. Reads (genealogy, metrics, impact,
lists) are never audited — audit stays a state-change log.

Portal privacy preserved: no quality endpoint is reachable with
portal permissions (dentist ceiling = portal.* only); no internal
notes, causes, or verification results leak to clinic surfaces
(tested by permission matrix + unchanged portal contracts).
