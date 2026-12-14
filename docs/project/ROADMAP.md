# Morvariz — Execution Roadmap (pointer)

The machine-checked roadmap lives in `docs/roadmap/` (`PHASE_STATUS.md`,
`PHASE_INDEX.jsonl`, `PHASE_DEPENDENCIES.md`, `epics/E01–E10`, `VALID` via
`node scripts/validate-roadmap.mjs`). Milestone states live in
`docs/project/milestone-status.md`. Per-slice evidence log:
`docs/roadmap/EXECUTION_CHECKPOINT.md`.

## Priority order (evidence-based, 2026-10-21)
1. **INV-1 follow-ups / SHIP-1** — dispatch + POD to complete bill-to-cash (F7).
2. **PORTAL-1** — external dentist portal (needs external-auth design first).
3. **RPT-1** — historical reports/exports (needs dispatch + finance depth).
4. **AI** — Blocked: no provider/config in repo (never mocked).
5. **Hardening** — CI/Docker, backup drills, load evidence, OQ-B03/B05 decisions.

## Status vocabulary
`Planned | In Progress | Blocked | Done` — Done only with the slice checklist:
domain + persistence + API + auth + UI + i18n + tests green + docs updated.
