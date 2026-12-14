# Domain Model — Morvariz

**Authority:** this file owns *aggregate boundaries, IDs, uniqueness, relations, delete and concurrency
policy*. It cites INV ids (not redefines) and term definitions (`glossary.md`). All physical choices
below are **[P]** proposals for M02/M03 to lock; aggregate boundaries + snapshot/immutability rules are
**[C]** (Master Prompt). One rule: **no god-aggregate, no cross-module table joins** (INV-002).

## Global modeling decisions (proposed [P], M02 locks)
- **G-1 Identity type:** `Guid` (sequential/`NEWSEQUENTIALID`) PKs on aggregate roots; FKs same type.
  Rationale: safe IDs across outbox/events/imports, no sequential-ID enumeration. Cost: 16B keys + index
  care (covering indexes, M02). Alternative (bigint identity) recorded in `open-questions.md` OQ-01.
- **G-2 Concurrency:** `rowversion` on every AR (INV-011). **G-3 Time/money:** `datetime2` UTC + `decimal(19,4)`
  money (INV-015/016). **G-4 Tenancy:** non-nullable `tenantId UNIQUEIDENTIFIER` on every business row +
  filtered unique indexes (INV-001). **G-5 Cross-context refs:** `Guid` ID only, NO cross-schema FK; delete
  protection via reference-check service + domain events (INV-019). **G-6 History:** state changes append
  `*History` rows; financial/issued docs append-only (INV-014). **G-7 SQL 2019 only** (INV-VI).

## Aggregates by context (AR = aggregate root; VO = value object)
Conventions: `UQ(tenant,…)` = unique constraint scoped to tenant. `DEL:` delete policy.
`CC:` concurrency + notable invariant.

### C1 Identity & Access
- **AR User** (global, NO tenantId): `UserId, UserName(UQ global), Email(UQ global), Status`. DEL: deactivate only.
- **AR Membership** (`tenantId`): `MembershipId, UserId, OrgId, Roles[], BranchScope?, DeptScope?, Status`. UQ(tenant,user,org). DEL: suspend/remove (INV-021). CC: last-owner guard.
- **AR Role**: `RoleId, OrgId, Name UQ(tenant,org,name), Permission[]`. DEL: blocked if assigned → reassign first.
- **AR Invitation**: `InvitationId, OrgId, Email, TokenHash UQ, ExpiresAt, State`. DEL: purge after expiry+retention.
- VOs: `PermissionGrant("area.verb")`, `Scope(Branch?,Dept?)`.

### C2 Tenant & Organization
- **AR Organization**: `OrgId(=tenantId), LegalName, Status, TimeZone, SettingsId`. DEL: never physical (suspend/archive).
- **AR Branch / DepartmentRef**: `BranchId, OrgId, Name UQ(tenant,org,name), CalendarId`. DEL: deactivate if members/capacity refs exist.
- VOs: `OrgSettings(currency default, locale)`, `OwnershipRecord(ownerMembershipId, transferredAt)`.

### C3 CRM & Clinics
- **AR Clinic** (`tenantId`): `ClinicId, Code UQ(tenant,code), Name, Status, ContractId?, PricePrefs`. DEL: deactivate; blocked if open orders (ref-check on 4).
- **AR Dentist**: `DentistId, ClinicId, Name, LicenseNo? UQ(tenant,licenseno) [S: format per country]`, portal membership link. DEL: deactivate.
- **AR SupportTicket / Complaint**: `TicketId, ClinicId?, LinkedResource(kind+id), Severity, SLA, State`. DEL: retain per policy.
- VOs: `Contact(channel,value,consent)`, `ContractRef`.

### C4 Case Intake & Orders
- **AR Case** (`tenantId`): `CaseId, CaseNo UQ(tenant,caseNo) [P: human-readable seq per org+year]`, ClinicId→(C3), PatientRef(opaque), CaseStatus(SM-1), CurrentRevision, Priority, DueDate(biz date). DEL: cancel/archive only. CC: accept-guard + rowversion.
- **E CaseRevision** (immutable): `RevisionNo, SnapshotHash, ChangedBy/At/Reason`. DEL: never.
- **AR Order**: `OrderId, OrderNo UQ(tenant,orderNo), CaseId, OrderStatus(SM-2, separate field [C]), FinancialStatus(separate [C])`.
- **E OrderLine**: `ProductId(snapshot)+SpecSnapshot(JSON schema-versioned)+Qty+UnitPrice(snapshot)+ToothSelectionSnapshot`.
- **VO ToothSelection**: `{system:"FDI", teeth[11..48,51..85], regions[], bridgeLinks[]}` + validation rules **[S thresholds]**.
- UQ: (tenant,caseNo); (tenant,orderNo). Cross-refs to 3/5/6/7/9 by ID only.

### C5 Catalog & Pricing
- **AR ProductType/ServiceType**: `Id, Code UQ(tenant,code), Name, SchemaVersion, DefaultWorkflowId→(C7), DefaultChecklistId→(C10), StdDurationMin, State(Active/Retired)`. DEL: retire only (INV-017).
- **AR PriceList**: `PriceListId, Version, EffectiveFrom/To, Lines(ProductId,Price,ClinicScope?)`. UQ active window (INV-006). DEL: never if referenced by confirmed orders (lines immutable anyway).
- VOs: `Money(amount,currency)`, `OptionSchema(version, fields[])`, `DiscountRule(threshold, approverPerm)`.

### C6 Digital Assets
- **AR Asset** (`tenantId`): `AssetId, CaseId→(C4), Purpose(scan/design/photo/doc), CurrentVersion`. DEL: retention-gated (INV-019).
- **E AssetVersion** (immutable): `VersionNo, StorageKey, Size, Hash(SHA-256) UQ(tenant,hash)+version?, MediaType(sniffed), ScanState(SM-9), Uploader, UploadedAt`. DEL: superseded retained per policy.
- **E DownloadGrant**: `GrantId UQ, AssetVersionId, Grantee, ExpiresAt(≤15min [P])`. DEL: expire/purge.

### C7 Workflow & Production
- **AR WorkflowDefinition**: `DefinitionId, Name UQ(tenant,name), DraftBody`. DEL: allowed while draft-only.
- **AR WorkflowVersion** (immutable): `VersionNo UQ(tenant,definition,version), Graph(stages/transitions/guards/SLA), PublishedAt`. DEL: never (instances bound).
- **AR WorkflowInstance**: `InstanceId, CaseId UQ(tenant,caseId)→one active [P]`, BoundVersion, CurrentStage, State(SM-3). CC: transition guard + idempotency key.
- **E StageHistory**: `StageId, Entered/ExitedAt, Actor, From/To`. DEL: never.
- **AR ProductionBatch**: `BatchId, WorkCenterId, CapacitySlot, CaseIds[]` (links, identities preserved). DEL: cancel pre-start.
- VOs: `Skill(code,level)`, `CapacitySlot(date,workcenter,units)`, `SLA(stageId,duration,businessCalendar)`.

### C8 Tasks & Meetings
- **AR Task**: `TaskId, Title, Owner→membership, Collaborators[], Priority, TaskStatus(SM-4), Deadline, Est/ActualMin, Related(kind+id)`. DEL: cancel (history kept).
- **E Dependency** (`PredecessorId→TaskId`): cycle-checked at write. **E ChecklistItem, Comment, TimeEntry**(immutable-ish: correct via new entry).
- **AR Meeting**: `MeetingId, Tz, Start/End, Location/Link, State`. **E AgendaItem, Minutes(versioned), Attendance, ActionItem**(owner+due+state, task-linkable).

### C9 Design Collaboration
- **AR Approval**: `ApprovalId, Subject(designRevision+assetVersion — mandatory, INV-009), State(SM-5), Decisions[](actor,time,decision,reason)`. DEL: never (supersede creates new).
- **AR Conversation**: `ConversationId, CaseId, Messages[](visibility: Internal|Customer, bodyRef, attachments→C6)`. DEL: tombstone (audit keeps metadata).

### C10 Quality & CAPA
- **AR QCChecklist**: `ChecklistId, ProductTypeId→(C5), Version(immutable once published), Criteria[](id,text,critical?,method [S])`. DEL: never if inspections exist.
- **AR Inspection**: `InspectionId, CaseId+UnitRef, ChecklistVersion(bound), Results[](criterion,pass/fail,evidence→C6), Result, Inspector, At`. DEL: never.
- **AR NCR**: `NcrId, Severity, Category, RootCause?, State(SM-6)`. **AR CAPAAction**: linked, with verification. **AR Rework/RemakeLink**: `OriginalCaseId, NewCaseId?, CostSplit(policy,[S] amounts), Liability(recorded, never inferred)`.

### C11 Inventory & Procurement
- **AR Material**: `MaterialId, Code UQ(tenant,code), UoM, Policy(allowNegative/backorder [P default reject])`. DEL: deactivate.
- **E StockTransaction** (ledger, append-only): `TxId, MaterialId, LotId?, Kind(receipt/issue/reserve/consume/release/transfer/adjust/return/scrap), Qty(signed), Ref(case/poId), Actor, At`. UQ idempotency key on Ref+Kind (INV-012/013).
- **AR Reservation**: `ReservationId, MaterialId, Qty, CaseId, State(active/consumed/released/expired)`.
- **AR Lot**: `LotId, MaterialId, LotNo UQ(tenant,material,lotno), Expiry?`. **AR Warehouse/Location**.
- **AR Supplier / PurchaseOrder / GoodsReceipt / Discrepancy** per SM-8; approval chain rows immutable once approved.

### C12 Equipment & Maintenance
- **AR Equipment**: `EquipmentId, Code UQ(tenant,code), Model, Serial UQ?, Location, Status`. DEL: retire.
- **AR MaintenanceWorkOrder**: `WoId, EquipmentId, Kind(preventive/corrective/calibration), ScheduleRef?, State, DowntimeRef?`. **E DowntimeRecord, PartUsage, CalibrationRecord**.

### C13 Finance
- **AR CustomerAccount**: `AccountId, ClinicId→(C3) UQ(tenant,clinic), Currency, Terms`. Balance DERIVED (no stored mutable balance — computed from docs; cached read-model allowed with rebuild rule **[P]**).
- **AR Invoice** (issued immutable): `InvoiceNo UQ(tenant,invoiceno), ClinicId, Lines(from order snapshots), TaxLines, Total, State(SM-7)`. DEL: void pre-issue only.
- **AR CreditNote, Payment, PaymentAllocation**(invoiceId+amount, UQ per payment+invoice), **Refund**. Idempotency: provider event ID UQ(tenant,provider,eventId) (INV-012/014).

### C14 Shipping & Delivery
- **AR Shipment**: `ShipmentId, OrderIds[], State(SM-10), CarrierRef`. **E Package/PackageItem, DispatchRecord, POD**(signer, timestamp, evidence→C6), **DamageClaim/ReturnRecord**.

### C15–C22 (service contexts, slim ARs)
- **Notification**(idempotencyKey UQ), **DeliveryAttempt**, **Template(+version,locale)**; **AutomationRule(+version)** + **RuleExecution**(idempotency, gate decisions); **AIExecution**(model/prompt version, cost, redaction refs) + **AIProposal**(state: proposed/approved/rejected/executed); **ReportDefinition/KPIEntry/ExportJob**; **Plan(+version)/Subscription/Entitlement/UsageMeter**; **ApiClient/ApiScope/WebhookEndpoint+Delivery(signatures, attempts)/ExternalIdMap(extSystem,kind,extId UQ)/ImportJob(dry-run report)**; **AuditEvent**(append-only, UQ eventId); **RetentionPolicy/FeatureFlag/BackupRecord**.

## Relations policy (normative [P])
Within context: real FKs + cascade restrict (never cascade-delete history/finance). Across contexts:
ID-only, enforced by application reference-checks + outbox events; DB-level cross-schema FKs forbidden
(keeps module ownership testable; revisit only via ADR).

## Examples
- **Success:** `OrderLine` stores `{"product":"ZIR-CR","price":61.5,"teeth":[26,27]}` + `priceListVersion:7`; v8 later changes price → invoice still 61.5 (INV-005).
- **Failure:** delete ProductType with confirmed orders → blocked; `catalog.retired` instead, history intact.
- **Edge:** same tooth in two lines of one order (e.g., crown + inlay same tooth) → structurally storable, flagged by validation warning **[S: clinical plausibility rules]**.
- **Concurrency:** two techs complete sibling stage exits → both append StageHistory; instance guard serializes current-stage pointer (one 409 retry, no lost exit).
