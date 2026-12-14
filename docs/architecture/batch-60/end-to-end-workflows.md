# End-to-End Workflows (Traced Against Source)

Classification: VERIFIED (each step cites the enforcing code; suites green)

## W1 — Authentication & session (`AuthEndpoints.cs:39` → `AuthService.LoginAsync:52`)

```mermaid
sequenceDiagram
    participant UI as Frontend (Login.tsx)
    participant API as POST /auth/login
    participant S as AuthService
    participant DB as SQL Server
    UI->>API: {userOrEmail, password, orgId?}
    API->>S: LoginAsync (validation filter first)
    S->>DB: user lookup + lockout check + hash verify (generic failure either way)
    S->>DB: active memberships (0/1/N → memberless / tokens / requiresSelection+list)
    S-->>API: LoginOutcome + IAuditWriter (same UoW)
    API-->>UI: tokens (memory only) or org picker; refresh via HttpOnly cookie + CSRF
```

Enforcement points: validation filter → generic auth errors (no oracle) → TokenVersion stamped in JWT → membership middleware re-validates per request.

## W2 — Clinic order intake (`PortalOrder.tsx` → `POST /portal/orders` → `PortalService.CreateMyOrderAsync:272` → `CaseService.CreateAsync:54`)

Portal scope from server context (never payload) → dentist roster match → draft Case (Draft) → submit → accept (`orders.approve`) → snapshot. Tenant: forced `clinicId`; blind 404 cross-org/clinic.

## W3 — Task lifecycle (`Queue.tsx` → `ProductionService` + `/tasks/*`)

```mermaid
sequenceDiagram
    participant UI as Queue/Production UI
    participant API as POST /cases/{id}/tasks, /tasks/{id}/{start,block,complete}
    participant S as ProductionService
    participant DB as SQL Server
    UI->>API: create/transition + reason/note
    API->>S: perm check → EnsureWritableAsync → case/org check
    S->>DB: status-precondition → update → SaveChanges (RowVersion race → 409)
    S->>DB: CaseEvent + audit record
```

## W4 — QC + rework (`RecordInspectionAsync:780` → `CreateReworkAsync:838`)

Accepted-only → verdict enum + fail-needs-reason → append-only row; rework requires Fail + idempotent per `SourceInspectionId`.

## W5 — Design approval (`DesignApprovalService.DecideAsync`)

`cases.update` → asset org/not-deleted/linked checks → bind `AssetVersion = asset.Version` → row; pin is a separate explicit call.

## W6 — Procurement match (`MatchReceiptAsync:408`)

Serializable tx → order/line/movement same-org checks → type/item/remaining validation → idempotent `FindByMovement` guard → receipt row + `QuantityReceived` → status recompute → commit → audit. Matching never posts stock.

## W7 — Inventory reserve/consume (`InventoryService.ReserveAsync:456`)

OpKey idempotency → lot-must-be-received → serializable allocation → ledger `Reserve` row → consume writes linked movement. Concurrent over-allocation proven impossible by test.

## W8 — Outbox + jobs (`OutboxWriter` / `DbJobQueue` → `OutboxRelay` / `JobRunner`)

Same-UoW enqueue (EventId/IdempotencyKey UQ) → relay/runner claim (`RowVersion` / `DispatchedAtUtc is null` index) → exactly-1 handler → success/dead-letter → audit sink (`AuditLogHandler`, duplicate EventId → detach).

Failure handling everywhere: validation 422 with field errors, conflicts 409 with retry guidance, blind 404s, truncation flags, dead-letter triage. No path trusts client-supplied tenant IDs.
