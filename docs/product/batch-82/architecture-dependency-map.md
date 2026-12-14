# Batch82 — Architecture Dependency Map

## New code (only additions, no modifications to existing flows)

```
Studio.tsx HandoffPanel
  │  GET /cases/{id}/handoffs (+?taskId=)          tasks.read
  │  GET /cases/{id}/handoffs/preflight?...        tasks.read
  │  POST /cases/{id}/handoffs                     tasks.create
  │  POST /cases/{id}/handoffs/{hid}/cancel        tasks.cancel
  ▼
CaseEndpoints (MapGet×2, MapPost×2 + DTO + FluentValidator)
  ▼
DesignHandoffService (Create|Preflight|List|Cancel)
  ├─reads: ICaseStore, IAssetStore, ICaseAssetLinkStore,
  │        IProductionTaskStore, IDesignApprovalStore (review ctx only),
  │        IDesignRevisionRequestStore (open-count only), IDesignHandoffStore
  ├─writes: IDesignHandoffStore.Add/Update, ICaseHistoryStore.AddEvent,
  │         IAuditWriter, IUnitOfWork (+ IOrganizationStore for suspend check)
  └─never calls: ProductionService, task mutations, file bytes, notifications
  ▼
DesignHandoffStore → cases.DesignHandoffs (EF config + filtered unique index)
CaseDetail history/timeline (existing events feed; 3 new labels + category)
```

Service-method contract (why / reads / writes / perms / scope / tests):
- `PreflightAsync`: why — show exact technical state before commit; reads
  case+asset+link+version+task+existing+approval+reviews; writes none;
  `tasks.read`; org+case blind-404; no side effects; tested HTTP (ready,
  stale, forged) + mocked UI (7 checks render).
- `CreateAsync`: why — durable transfer record; reads same + supersede
  row; writes handoff (+supersede flip) + 1-2 history events + audit,
  one UoW; `tasks.create` + writable org + Accepted case + exact version
  + same-case non-terminal task; tested HTTP ×6 incl. 409/422/404/403.
- `CancelAsync`: why — withdraw production input without deleting
  history; reads handoff; writes status + event + audit; `tasks.cancel`;
  tested HTTP (200 + 409 on repeat) + mocked UI.
- `ListAsync`: why — case/task traceability reads; `tasks.read`;
  case-scoped, newest-first; tested HTTP + real UI persistence.

No new notification events (assignee inbox already fires at task
creation; QC-fail path untouched). No workbench changes (read-only
composition; handoff has no assignee semantics).
