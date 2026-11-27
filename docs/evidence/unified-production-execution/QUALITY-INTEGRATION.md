# Quality integration

Status: **operational and tested (holds only; read-only).**

Phase 34 reads active `QualityHold` rows for `Case` and `Task` scopes through
`IQualityHoldStore`.

- Any active hold → quality dimension Blocked; overall decision Blocked.
- Hold id/reason/timestamp are shown in the workspace and timeline.
- Phase 34 has no quality release/approval route.
- A warehouse user cannot bypass a quality hold by changing inventory status.

## Not implemented

- Lot-level quality is reflected only through Inventory lot status/active holds
  when computing eligible material; Phase 34 has no lot selection or quality
  disposition command.
- No inspection creation, NCR/CAPA mutation, disposition or equipment quality
  restriction commands.
- No quality event consumer; holds are read live.
- Quality inspection history is shown from the existing case inspection store.
