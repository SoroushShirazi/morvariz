# Tenant Architecture Audit

Classification legend: VERIFIED | IMPLEMENTED | FIXED | PROPOSED | DECISION REQUIRED | EXTERNAL | UNSUPPORTED | ASSUMPTION

## 1. Ownership rule

- VERIFIED — Tenant == `Organization.OrgId` (`Domain/Organization/Organization.cs:15`). `Branch` is a sub-scope, never a boundary (`:26-27`). Platform rows use `TenantId` (`OutboxMessage:14`, `JobQueueItem:21`, `AuditEvent:10`).
- VERIFIED — Enforcement is 4-layer: (a) fail-closed `HasQueryFilter` ambient scope, (b) stores `IgnoreQueryFilters()+Where(OrgId==orgId)`, (c) service `ctx.OrgId` + `ctx.Has(perm)` + blind 404, (d) endpoint `RequireAuthorization("perm:*")` after `MembershipScopeMiddleware` opens scope from fresh DB state + `TokenVersion`.

## 2. Entity register (all VERIFIED from Domain + OperationsDbContext.cs:113-169)

| Area | Entities (all carry OrgId/TenantId) | Filter | Notes |
|---|---|---|---|
| Platform | OutboxMessage, JobQueueItem, AuditEvent | YES | Workers bypass via allowlisted `IgnoreQueryFilters`, re-scope by `job.TenantId` / event `TenantId` |
| Identity/Org | Membership, OrgRole, Invitation, MemberHomeLayout, LeaveRequest, Skill, MemberSkill, MemberCredential, Organization, Branch, Clinic, Dentist, CatalogItem, PriceList, ClinicPriceOverride | YES | |
| Cases/Production | Case(+ClinicId/DentistId), CaseLine, CaseRevision, CaseEvent, CaseNote, DesignApproval, DesignRevisionRequest, CaseDesignPin, ProductionTask, TaskChecklistItem, TaskDependency, TaskSavedView, QualityInspection, TaskComment | YES (TaskComment FIXED Batch 48) | TaskComment had OrgId but no filter; store predicate existed; direct DbSet reads were unguarded — now filtered |
| Assets/Studio | DigitalAsset (tenant-prefixed StorageKey), CaseAssetLink, CaseMeasurement | YES | Bytes never in SQL; `assets.download` gates bytes |
| Equipment | Equipment, MaintenanceOrder | YES | No clinic/branch scoping |
| Inventory/Procurement | InventoryItem, StockLocation, StockMovement, Reservation(+CaseId/TaskId refs), Supplier, PurchaseRequest, PurchaseOrder(+Line, +Receipt) | YES | Ledger append-only; receipts match posted movements |
| Finance/Dispatch | Invoice(+ClinicId), InvoiceLine, Payment, Shipment(+ClinicId) | YES | Lab A/R, not SaaS billing |
| Support/Feedback/Import | SupportTicket(+ClinicId), CaseFeedback, ImportJob | YES | |
| Deliberately unfiltered (by design, documented) | MembershipRoleGrant, RolePermission (org-checked service paths only), PriceListItem (via parent PriceList check), RefreshToken (hash lookup + membership validity), SecurityToken/OtpChallenge/LabUser (pre-org), DentistPortalScope (keyed by MembershipId; middleware needs it pre-scope) | NO | Direct unscoped reads banned by review; pre-org lookups are hash-capability + expiry checked |

## 3. Background-scope behavior

- VERIFIED — `DbJobQueue.Enqueue` rejects `TenantId==Empty`, dedupes `(TenantId,IdempotencyKey)`; `JobRunner` passes `job.TenantId` explicitly to `IJobHandler.ExecuteAsync` (no ambient `BeginScope` in runner; zero `IJobHandler` impls in tree — handlers must re-scope).
- VERIFIED — `OutboxRelay` sets no scope; tenant travels in event (`TenantId`, `Empty` only for pre-org `AuditRecorded`); poison → dead-letter, at-least-once.

## 4. Entity-relationship diagram (verified subset)

```
Organization(OrgId PK==tenant) 1──* Membership(UserId,OrgId,BranchId?,Status,TokenVersion)
  │ 1──* Branch │ 1──* Clinic(OrgId) 1──* Dentist │ 1──* CatalogItem/PriceList
  │ 1──* Case(OrgId,ClinicId) 1──* {CaseLine,CaseRevision,CaseEvent,CaseNote}
  │              1──* ProductionTask 1──* {Checklist,Dependency,Comment,Inspection}
  │              *──* DigitalAsset via CaseAssetLink │ 1──* DesignApproval/RevisionRequest
  │ 1──* {Equipment,Inventory*,Procurement*,Invoice*,Shipment*,SupportTicket,Feedback,ImportJob,Measurement}
  └── platform: OutboxMessage(TenantId) / JobQueueItem(TenantId) / AuditEvent(TenantId)
Portal: DentistPortalScope(MembershipId→OrgId+ClinicId), ceiling {portal.read,portal.orders.create}
```

No `ParentOrganization`/`OrganizationGroup`/`EnterpriseAccount` exists. No cross-tenant FKs (ADR-0008 Guid references, re-checked by services).
