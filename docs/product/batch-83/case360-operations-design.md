# Batch83 — Case360 Operations Design

CaseDetail grows two sections; nothing existing moves.

## Operations overview (`#case-operations`, first in nav)

Single `GET /cases/{id}/operations/overview` (perm `cases.read`).
Renders: stage pill, writes-suspended notice, blockers (severity pill +
message + authorized link), next actions (allowed → link, else label +
reason), unavailable-sections footnote. Failed fetch → ErrorBox + retry,
never a partial fabrication. i18n ×4 (`ops*` keys).

## Handoffs (`#case-handoffs`, after reviews)

`GET /cases/{id}/handoffs`: version, status, timestamp, note, task anchor
(`#task-`), cancel button for Active (existing endpoint, `tasks.cancel`).
Creation stays in Studio (deep link "Open in Studio"). Cancel refreshes
the case (`onChanged`) so history + overview update together.

## Navigation integrity

- All section links are same-case anchors or existing routes
  (`/studio?caseId=&assetId=`, `#task-`, `#inspection-`, `#case-files`).
- No link resolves to "current" state: handoffs name `vN`, tasks name
  ids, inspections name ids.
- Workbench handoff items land on `#case-handoffs` (the record list),
  not the case header.
- Auth: overview endpoint requires `cases.read`; case mismatch is blind
  404 (inherited from `CaseService.GetAsync`).

## Activity

Unchanged feed (`events`); handoff events already categorized production
(Batch82). No new event stream, no reconstructed snapshots.
