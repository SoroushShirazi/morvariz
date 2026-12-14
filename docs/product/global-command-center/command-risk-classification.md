# Command Risk Classification (MP03)

- Level 0 — Navigation (SHIPPED): open page/record/module; no confirmation; no audit.
- Level 1 — Personal preference (NOT in palette): pins/landing/recents already exist as direct UI, not commands (no duplication).
- Level 2 — Business updates: NOT in palette (would need per-command forms + validation).
- Level 3 — Controlled business operations: NOT in palette (needs confirmation + audit + state checks).
- Level 4 — Destructive/high-impact: NOT in palette (explicit confirmation + governance flows required).
Rule enforced in code review: every registered command must be Level 0 (destination-only, zero params, zero side effects). The registry shape (`{id, label, to}`) makes higher levels inexpressible — a parameter-carrying command cannot be added without extending the type, which forces the confirmation/audit design to happen first.
