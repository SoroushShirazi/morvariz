# M01 Conformance Review — 2026-10-19 (pre-M02)

Method: full read of all 8 `docs/domain/` files + `docs/project/*` (not the M01 report alone).
Authority map respected: glossary→terms, bounded-contexts→ownership, state-machines→lifecycles,
invariants→rules, roles-and-permissions→permission strings, domain-model→aggregates, domain-events→events,
open-questions→undecided. C-1…C-6 kept separate from [P]/[S] throughout — no proposal promoted.

## Verified consistent (no action)
- INV-001…025: every cross-doc citation resolves; definitions unchanged.
- SM-1…11: every citation in domain-model resolves; statuses never merged (Case/Order/Financial/Shipment/Stage/Task/Inspection/Approval separate fields).
- Snapshots (INV-005), price window (INV-006), QC block (INV-007), scan gate (INV-008), version-bound approval (INV-009), opaque patient ref (INV-010), rowversion (INV-011), idempotency (INV-012), ledger (INV-013), issued-immutable (INV-014), decimal (INV-015), UTC (INV-016), version immutability (INV-017), hostile filenames (INV-018), retention refs (INV-019), honest states (INV-020), last-owner (INV-021), scoped exports (INV-022), platform blindness (INV-023), automation gates (INV-024), AI proposals (INV-025).
- Defaults aligned: sequential-Guid PK (G-1/OQ-01), `decimal(19,4)` (INV-015/OQ-03), 15-min grants (model/OQ-06), hold-as-credit (SM-7/OQ-04), reject-negative default (INV-013/OQ-05), portal partition, subscription≠org status, derived balance, CustomerAccount split (CRM profile / Finance balance).

## Real contradictions found → documented here FIRST, then minimally fixed
- **D-01 Dual producer of `ownership.transferred`.** bounded-contexts §1 AND §2 both list it under
  Publishes, but OwnershipRecord is owned by §2 (Tenant & Organization). Violates single-owner rule.
  FIX: §2 sole producer; §1 subscribes (re-scopes memberships). domain-events row updated to producer C2.
- **D-02 Wrong INV citation.** bounded-contexts §17 failure modes cites INV-021 for prompt injection;
  the AI rule is INV-025 (INV-021 is last-owner/suspension). FIX: citation → INV-025.
- **D-03 Permission used but not catalogued: `assets.retention-manage`.** §6 key permissions vs
  roles-and-permissions §1 assets row. FIX: added to catalog (Manage column) — catalog is the authority,
  usage was legitimate (retention is privileged and audited).
- **D-04 Permission used but not catalogued: `procurement.request`.** §11 key permissions vs catalog
  inventory row. FIX: added to catalog (Create column).
- **D-05 Permissions used but not catalogued: `messages.internal` / `messages.customer`.** §9 key
  permissions vs catalog design row. FIX: added to catalog (Manage column).
- **D-06 Permission without a flow: `production.override-block`.** §7 key permissions, but no state machine
  defines an override-unblock for non-QC blocks, and catalog lacks it (QC unblocks already covered by
  `quality.override`). FIX: removed from §7; non-QC reroute/unblock uses `production.assign`, QC unblocks
  use `quality.override`. Documented here so a future slice can propose a dedicated perm via ADR if needed.
- **D-07 Stale ADR path.** assumptions file + domain open-questions point to `docs/architecture/adr/`,
  but the owner-mandated M02 layout is `docs/architecture/architecture-decisions/`. FIX: refs updated to
  the canonical path. No duplication: exactly one ADR home.

## Gaps (not contradictions — scheduled, not fixed here)
- **G-01 Event catalogue incomplete by design.** Several Publishes (e.g. `message.posted`,
  `retention.executed`, `featureflag.changed`, `report.scheduled-run`, `branch.created`, `catalog.retired`,
  `case.closed`, refund flow) have no catalogue row yet. ADR-0010 defines the completion process;
  rows are added by owning slice milestones (M04–M22), each citing this review.
- **G-02 `design.upload` unmapped.** Catalogued but no context claims it as key perm; CAD submit path
  belongs to §9 — mapped in ADR-0017, enforced in M10.

## Verdict
After D-01…D-07 fixes: M01 set is internally consistent and M02-ready. No silent edits — every fix above
is the complete list; `git diff` (once committed, with approval) will show only these lines plus new
`docs/architecture/` files.
