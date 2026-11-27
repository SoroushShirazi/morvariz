# Method-Level Analysis — Tier 1: Critical Methods (Deep Dive)

Classification per method: HEALTHY | NEEDS IMPROVEMENT | DEFECT CONFIRMED | POTENTIAL. No P0/P1 defects found; one INFORMATIONAL reuse note. All flows verified against source in-batch or via cited prior-batch evidence (tree unchanged for these methods since).

## Identity & access

**AuthService.LoginAsync** (`Identity/AuthService.cs:52`) — HEALTHY. Purpose: credential → session. Flow: normalize identity → lockout check → password verify (constant-time, generic failure) → active-membership resolution (0/1/N → memberless token / direct tokens / requiresSelection+list) → audit `auth.login`. Tenant: pre-auth (user-level). No enumeration oracle (all failures identical). Tested: M04 + M36 suites.
**AuthService.RefreshWithReuseDetectionAsync** (`:290`) — HEALTHY. Single-use rotation; reused revoked token → `RevokeAllForUser` + `auth.refresh-reuse` audit → 401. Race fails closed.
**MembershipService.AcceptAsync** (`MembershipService.cs:97`) — HEALTHY. Token-hash lookup, expiry/single-use, user create-or-reuse, clinic+roster re-validation, ceiling re-check, `DentistPortalScope` creation, concurrency catch → 409 already-used.
**MembershipService.SetRolesAsync** (`:246`) / **RoleService.SetPermissionsAsync** (`RoleService.cs:39`) — HEALTHY. Non-owner cannot grant unheld perms; clinic-scoped grantees limited to ceiling; grantee `TokenVersion++` (session invalidation). Unknown permissions rejected via catalog.
**OrganizationService.TransferOwnershipAsync** (`:103`) — HEALTHY. Current-owner-only (fresh-row check), same-org active target, `RowVersion` race → 409. No `perm:` gate — service-level ownership check is the gate (documented, tested).

## Cases & design

**CaseService.CreateAsync** (`:54`) — HEALTHY. perm → writable → clinic/org check → validation (lines required) → number race retry (`ConcurrencyConflictException` → one retry) → event + audit. Idempotency: none beyond number retry (client retries create duplicates — known, acceptable; portal wizard reuses drafts).
**CaseService Submit/Accept/Reject/Revise/Complete** (`:157/:181/:244/:420/:562`) — HEALTHY. Each enforces exact-from-state transitions + terminal-state guards; accept binds `WorkflowVersion+AcceptedSnapshotJson`; post-accept edits via immutable revisions only.
**CaseService.AddNoteAsync** (`:762`) — FIXED Batch 57 (was missing suspension guard; now perm → writable → rest). Verified by new regression test.
**DesignApprovalService.DecideAsync** (`DesignApprovalService.cs:38`) — HEALTHY. Binds exact linked asset version (`AssetVersion = asset.Version`), never changes case status, pin is separate explicit action.
**StudioService.CreateAsync** (`StudioService.cs:56`) — HEALTHY. Finite + |p|≤1e6 validation, server-recomputed distance, asset-must-be-attached, append-only.

## Production & QC

**ProductionService transition family** (Start 449 / Block 533 / Complete 568 / etc.) — HEALTHY. Pattern: perm → writable → load+org → status-precondition → mutate → save → history + audit. Terminal guard central (`IsTerminal`). Bulk ops delegate per item (partial-failure-as-data, still safe under suspension since inner methods guard).
**RecordInspectionAsync** (`:780`) — HEALTHY. Accepted-only, fail-requires-reason, append-only, `InspectionVerdict` parse-validated.
**CreateReworkAsync** (`:838`) — HEALTHY. Fail-only, idempotent per `SourceInspectionId`.
**SupportDeskService transitions** (`CreateAsync:122`, Assign/Start/Wait/Resume/Resolve/Close/Cancel) — HEALTHY. Single funnel with reason requirements; suspension-guarded (Batch 52, tests green).

## Portal, finance, inventory, assets

**PortalService.CreateMyOrderAsync** (`:272`) / **PostMyNoteAsync** (`:221`) — HEALTHY. Server-side clinic scope (never trusts payload), delegates to `CaseService` for writes (inherits guards), note path directly guarded (Batch 52).
**FinanceService.RecordPaymentAsync** (`:180`) — HEALTHY. Idempotency-key pre-check + race re-read + filtered UQ → 200-replay vs 201-new; concurrent overpay proven impossible by test.
**ProcurementService.MatchReceiptAsync** (`:408`) — HEALTHY. Serializable tx, receipt-type/item/remaining checks, `FindByMovement` idempotency guard + `UX_POReceipt_Org_Movement`; matching never posts stock (by design, prevents double-count).
**InventoryService.ReserveAsync / TransferAsync** (`:456/:391`) — HEALTHY. OpKey idempotency + UQ, lot-must-be-received, serializable allocation, race re-read.
**DigitalAssetService.UploadAsync** (`:42`) — HEALTHY. perm → writable → allowlist → streaming cap → SHA → sniff → atomic move → version chain → link → history + audit. `AttachAsync` requires same-case link (blind 404 otherwise).

## Platform & AI

**OutboxWriter.EnqueueAsync** (`Infrastructure/Outbox/OutboxWriter.cs:13`) — HEALTHY (INFORMATIONAL: saves immediately rather than deferring to caller UoW — contradicts its own header comment; behavior correct and relay-drain tested, so docs-only note, no code change).
**JobRunner / OutboxRelay dispatch** (`Processing/JobRunner.cs:96`, `OutboxRelay.cs:46`) — HEALTHY. Optimistic claim, exactly-1 handler, exp backoff, dead-letter; unknown type/handler → visible dead-letter.
**LaboratoryCopilotService.ExplainCaseAsync** (`AI/.../LaboratoryCopilotService.cs:115`) — HEALTHY. ai.read + cases.read gates → single-entity minimized reads → blind 404 → validated grounded answer → metadata-only audit.
**AiAutomationAdvisor.AdviseAsync** (`AI/.../AiAutomationAdvisor.cs:40`) — HEALTHY (by construction: always `CanActivate:false`, empty catalog).

No method required a new fix in this batch. The single open method-level note is informational (OutboxWriter comment vs behavior).
