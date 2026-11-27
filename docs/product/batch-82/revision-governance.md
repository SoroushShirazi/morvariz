# Batch82 — Revision Governance

Reuse, not rebuild: the M29 version chain, approval pins, and revision
requests are unchanged. The handoff adds the missing "which version went
to production" pointer.

- **Immutable source context**: `AssetVersion` is snapshotted at create
  and re-validated (`stored == requested`, else 422). The receiving task
  never sees a silent switch: inspecting the task's handoffs always shows
  the pinned `vN`.
- **New version after handoff**: uploading vN+1 changes nothing on existing
  handoffs (they still pin vN; list shows both). Studio compare + version
  badges (Batch80) make the newer version visible; the handoff list + a
  new handoff (optionally superseding) is the authorized path forward.
- **Superseding**: explicit `SupersedesHandoffId`, same-case + Active
  checks, self-supersede rejected, old row → Superseded in the same UoW.
  History preserves both (`case.handoff-created` ×2 +
  `case.handoff-superseded`).
- **Cancellation**: Active → Cancelled only; terminal rows are never
  deleted or edited. Nothing is ever overwritten: the unique index guards
  the active slot, history guards the narrative.
- **Review context at handoff time**: preflight returns `latestApproval`
  (latest decision for the asset, if any) + open revision-request count as
  *information* — the service does not gate on approval (no invented rule
  that production requires approval; the domain gate is Accepted case).
