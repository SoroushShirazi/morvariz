# Critical Method & Call-Chain Audit (High-Risk Paths)

Classification: VERIFIED (signatures + guards traced; full suite green)

- Case intake (`CaseService.CreateAsync:54`): perm → writable → clinic → lines → UoW save → events → audit. Guards: FORBIDDEN (perm/suspended), NotFound (clinic), Validation (lines), Conflict (number race).
- Task + QC (`ProductionService.CreateTaskAsync:151` → Accepted-only; `RecordInspectionAsync:780` → verdict/reason rules; `CreateReworkAsync:838` → Fail-only + idempotent per inspection). Call chain: endpoint perm → service perm → writable → org/case checks → store add → UoW save → history + audit.
- Design approval (`DesignApprovalService.DecideAsync`): case+asset load → org/not-deleted → link-required → version snapshot → pin (separate explicit call). Revision parallel (`DesignRevisionService`).
- Payments (`FinanceService.RecordPaymentAsync`): perm → idempotency-key pre-check → race re-read → UQ save → audit. Concurrent overpay proven impossible by test.
- Inventory reserve (`InventoryService` serializable allocation): OpKey replay → race re-read → ledger moves with `ReservationId` → UQ save.
- Auth (`AuthService.LoginAsync/RefreshAsync`): generic failures (no oracle) → TokenVersion check → rotation with reuse→family-revoke; `AcceptAsync` invite flow with roster+ceiling re-validation.
- Upload (`DigitalAssetService.UploadAsync` → `LocalFileStore.StoreAsync`): perm → writable → allowlist → streaming cap → SHA → sniff → atomic move → version chain → attach → history + audit.
- Outbox/job (`OutboxWriter.EnqueueAsync` immediate save; `DbJobQueue.EnqueueAsync` UQ-dedupe; relay/runner claim+dispatch+dead-letter).
- AI (`LaboratoryCopilotService` 5 methods): perm+feature gates → org-scoped minimized reads → blind 404 → template → validator → audit metadata. No provider calls, no mutations.
- Portal order (`PortalService` → `CaseService` delegation with idempotent submit retry) — delegation, not duplication.
- No method bypasses tenant enforcement (filters + explicit `OrgId` checks + blind 404s throughout); transactions per-mutation via `IUnitOfWork`; unexpected persistence errors surface (no swallowing — `GlobalExceptionHandler` maps, never hides).
