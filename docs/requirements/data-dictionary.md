# Data Dictionary (core entities) — Morvariz

Conventions: **M** mandatory · **O** optional · types are SQL-2019 logical types · sensitivity:
**PUB** internal-operational · **CLIN** clinic-visible · **SEN** sensitive (minimize/audit) ·
**SYS** system-only. Snapshots are full copies at confirm-time (INV-005), not references.
Field lists below are **[K]** (lab practice) for clinical/operational attributes — validate via OQ-B02
before M05/M06 lock; structural/governance columns are **[R]** (M01 model).

## Case (C4)
| Field | Type | M/O | Sens | Rule |
|---|---|---|---|---|
| CaseId / TenantId / CaseNo(org-year-seq) | Guid/Guid/text | M | SYS/PUB | UQ(tenant,caseNo) |
| ClinicId→C3 / PatientRef(opaque) | Guid/text(40) | M | CLIN/SEN | opaque only (INV-010) |
| CaseStatus (SM-1) / Priority / DueDate(biz) | text/text/date | M | PUB | transitions guarded |
| CurrentRevision / SnapshotHash | int/char(64) | M | SYS | append-only revisions |

## OrderLine (per work item — the heart of D)
| Field | Type | M/O | Sens | Rule |
|---|---|---|---|---|
| ProductId+Version / SpecSnapshot(JSON+schemaVer) | Guid+int / json | M | PUB | copied at confirm |
| ToothSelection snapshot (FDI teeth/regions/bridges) | json | M | CLIN | structural validation; plausibility = warning **[S]** |
| Material / Shade(system+code+method) / Brand | text | M* | CLIN | *per work-type checklist (OQ-B02) |
| Quantity / UnitPrice / LineTotal (decimal 19,4) | decimal/int | M | CLIN | from price snapshot |
| Instructions / Constraints / Notes | text(2000) | O | CLIN | customer-visible subset flagged |
| Rush flag / RequiredDate | bool/date | M | PUB | drives pricing+planning weight |

## Catalog / PriceList (C5)
| Field | Type | M/O | Sens | Rule |
|---|---|---|---|---|
| ProductCode UQ(tenant,code) / State / SchemaVersion | text | M | PUB | retire-not-delete |
| DefaultWorkflowId / DefaultChecklistId / StdMinutes | Guid/int | M | SYS | ID refs to C7/C10 |
| PriceList Version / EffectiveFrom-To / Lines / ClinicScope | mixed | M | PUB | single active window (INV-006) |

## Asset/Version/Grant (C6)
| Field | Type | M/O | Sens | Rule |
|---|---|---|---|---|
| AssetId / CaseId / Purpose / CurrentVersion | Guid/int | M | SYS | — |
| StorageKey(random) / Size / SHA-256 / SniffedType / ScanState | mixed | M | SYS | filename never stored as path |
| Uploader / UploadedAt / Grant{grantee,expiry≤15m} | mixed | M | SYS | grants re-check permission |

## Task/Meeting (C8) · Inspection/NCR (C10)
Task: owner, collaborators, priority, status(SM-4), deadline, est/actual min, checklist, deps
(acyclic), related(kind+id), history. Meeting: tz, start/end, attendance, agenda, minutes(versioned),
decisions, action items(owner+due+state). Inspection: checklist-version bound, per-criterion result +
evidence refs, inspector, timestamp — immutable once decided. NCR: severity/category/root cause/state;
CAPA: actions + verification. **[R structure; clinical criteria content = S]**.

## Finance (C13) · Shipment (C14)
Invoice: number UQ(tenant,no), clinic, lines FROM snapshots, tax lines, total(19,4), state(SM-7) —
immutable once issued. Payment: provider-event-id UQ, amount, state; Allocation(payment,invoice,amount)
UQ per pair. CreditNote/Refund with approval refs. CustomerAccount: clinic UQ, currency, terms;
balance DERIVED. Shipment: orders[], carrier ref, tracking; Package/items; POD(signer/time/evidence);
Claim/disposition; Return/condition. **[R]**.

## Cross-cutting columns (every business row)
`TenantId uniqueidentifier NOT NULL` · `RowVersion rowversion` on roots · `CreatedBy/At` ·
UTC `datetime2` · money `decimal(19,4)` · correlation ids on history rows. **[R]**.
