# Morvariz — Architecture & Product Decisions (log)

Normative records live in `docs/architecture/architecture-decisions/` (ADR-0001…0020).
This file logs product-level decisions taken during slice execution (newest first).

## 2026-10-21 — Landing hero: procedural tooth, no external model
Options: (a) download GLB, (b) procedural lathe incisor. Chosen (b): zero license
surface, deterministic, 7.5 kB lazy chunk. Consequence: stylized, not scan-grade.

## 2026-10-21 — Studio: no migration for scale/versioning
`ScaleIsMillimetres` boolean + asset immutability already encode unknown-vs-verified
and content identity; no face-index storage (volatile across re-parses). Rename added
without schema change. Delete/rename stay under `design.upload` (no finer perm exists;
adding one needs role-seed changes with no product requirement).

## 2026-10-21 — Persisted strings stay ASCII-only by convention
Unicode round-trips losslessly (proven by `UnicodePersistenceTests`), but
server-authored persisted prose uses the ASCII subset to avoid any pipeline surprise.

## 2026-10-21 — Finance/inventory balance rules
Balances always derived (invoice total − payments; onHand − reserved); never stored.
Overpayment rejected outright; paid invoices terminal; one live invoice per case;
negative available stock forbidden. See FIN-1/INV-1 checkpoint entries.

## 2026-10-21 — Transfer-ownership has no endpoint policy by design
Owner-only enforced by fresh-row check in `OrganizationService`; no perm string can
express it, so defense-in-depth policy is intentionally absent (AUD-005 closed).

## Open (need owner/expert input)
OQ-B03 commercial policy · OQ-B05 deployment target · OQ-B06 notification channels ·
OQ-B07 shifts · OQ-S1…S7 specialist-gated rules. Tracker: `docs/domain/open-questions.md`.
