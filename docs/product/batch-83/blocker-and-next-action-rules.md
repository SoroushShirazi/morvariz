# Batch83 — Blocker & Next-Action Rules

Rules live in `CaseOperationsService` (pure functions of rows + ctx);
the full table is in `case-operational-state-contract.md`. Principles:

- A blocker cites: code, severity, human message, source record (kind+id
  or null), required perm, whether *you* can resolve it
  (`ctx.Has(perm) && writable`), and a destination link.
- Permission failures are sections in `unavailable`, never blockers.
- Next actions are allowed iff perm ∧ state ∧ writable-org, with the
  exact failing reason otherwise. Start-task notes the
  assignee/dependency requirement (domain rule, not invented).
- Actions navigate; they do not execute. Execution stays in the owning
  section/endpoint (ProductionSection buttons, Studio confirm, etc.),
  preserving the single transition path + RowVersion handling.
- Explainability = the message + reason + record link. No scores, no
  urgency, no fabricated deadlines or percentages anywhere in this batch.
