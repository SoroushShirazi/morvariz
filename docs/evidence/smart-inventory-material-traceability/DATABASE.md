# Phase 33 — Database and migration record

## Migration

- Name: `M108_SmartInventory`
- File: `src/DentalLab.Infrastructure/Persistence/Migrations/20261109121957_M108_SmartInventory.cs`
- Snapshot: `OperationsDbContextModelSnapshot.cs` updated in the same change
- Project/startup: `DentalLab.Infrastructure` / `DentalLab.Api`
- Schema: `inventory` (existing)
- Nature: additive only. No table, column, movement or lot history is dropped or
  rewritten. No inventory data is truncated.

## Added columns on existing tables

### `inventory.InventoryItems`
| Column | Type | Default |
|---|---|---|
| `TrackingMode` | nvarchar(16) | `None` |
| `ItemStatus` | nvarchar(16) | `Active` |
| `Barcode` | nvarchar(64), null | null |
| `RequiresExpiry` | bit | 0 |
| `RequiresInspection` | bit | 0 |

Indexes: unique filtered `(OrgId, Barcode)` where Barcode is not null; existing
unique `(OrgId, Sku)` retained; `(OrgId, Category)`; new `(OrgId, TrackingMode)`.

### `inventory.StockLocations`
| Column | Type | Default |
|---|---|---|
| `ParentLocationId` | uniqueidentifier, null | null |
| `LocationType` | nvarchar(16) | `General` |
| `IsQuarantine` | bit | 0 |

Indexes: `(OrgId, ParentLocationId)`, `(OrgId, IsQuarantine)`; existing org/name,
org/code and org/branch indexes retained.

### `inventory.StockMovements`
| Column | Type | Notes |
|---|---|---|
| `LotId` | uniqueidentifier, null | null for legacy rows |
| `EnteredQuantity` | decimal(19,4), null | actor-entered quantity |
| `EnteredUnit` | nvarchar(16), null | actor-entered unit |
| `ConversionId` | uniqueidentifier, null | conversion used |

Index: `(OrgId, LotId, CreatedAtUtc)`.

### `inventory.Reservations`
| Column | Type |
|---|---|
| `LotId` | uniqueidentifier, null |

Index: `(OrgId, ItemId, LotId, Status)`.

## New tables

### `inventory.InventoryUnitConversions`
`ConversionId` PK, `OrgId`, `ItemId`, `FromUnit` nvarchar(16), `ToUnit`
nvarchar(16), `Factor` decimal(19,6), `Approved` bit, `EffectiveFrom` date,
`EffectiveTo` date null, `Note` nvarchar(500) null, `CreatedByMembershipId`,
`CreatedAtUtc`, `RowVersion`.

Unique `(OrgId, ItemId, FromUnit, ToUnit, EffectiveFrom)`; index
`(OrgId, ItemId, Approved, EffectiveFrom)`.

### `inventory.InventoryLots`
`LotId` PK, `OrgId`, `ItemId`, `LotNumber` nvarchar(50), `SupplierLot` (50),
`ManufacturerLot` (50), `SupplierId` null, `PurchaseOrderId` null,
`ReceiptMovementId` null, `InitialLocationId` null, `Status` nvarchar(24),
`InspectionRequired` bit, `ManufactureDate` date null, `ExpiryDate` date null,
`ReceivedAtUtc`, `Notes` nvarchar(1000), `CreatedByMembershipId`,
`CreatedAtUtc`, `RowVersion`.

Unique `(OrgId, ItemId, LotNumber)`; index `(OrgId, ItemId, Status, ExpiryDate)`;
`(OrgId, SupplierId)`; `(OrgId, PurchaseOrderId)`.

### `inventory.MaterialIssues`
`IssueId` PK, `OrgId`, `BranchId` null, `ItemId`, `LotId` null, `LocationId`,
`ReservationId` null, `CaseId` null, `TaskId` null, `Reference` (100),
`Quantity` decimal(19,4), `Unit` (16), `Status` (16), `Notes` (1000), `OpKey`
(100) null, `IssuedByMembershipId`, `IssuedAtUtc`, `RowVersion`.

Unique filtered `(OrgId, OpKey)` where not null; indexes `(OrgId, ItemId,
IssuedAtUtc)`, `(OrgId, LotId, Status)`, `(OrgId, CaseId)`, `(OrgId, TaskId)`,
`(OrgId, ReservationId)`.

### `inventory.MaterialIssueTransactions`
`TransactionId` PK, `OrgId`, `IssueId`, `Kind` (24), `Quantity` decimal(19,4),
`Unit` (16), `DestinationLocationId` null, `MovementId` null, `Reason` (1000),
`Note` (1000), `Source` (24), `OpKey` (100) null, `ActorMembershipId`,
`CreatedAtUtc`.

Unique filtered `(OrgId, OpKey)`; indexes `(OrgId, IssueId, CreatedAtUtc)`,
`(OrgId, MovementId)`.

## Migration `M109_CycleCount`

- File: `src/DentalLab.Infrastructure/Persistence/Migrations/<timestamp>_M109_CycleCount.cs`
- Additive only; no existing row is modified.
- New table `inventory.InventoryCounts`:
  `CountId` PK, `OrgId`, `BranchId` null, `LocationId`, `ItemId` null, `LotId` null,
  `Scope` nvarchar(16), `BlindCount` bit, `Status` nvarchar(16), `Notes` nvarchar(1000),
  `CreatedByMembershipId`, `CreatedAtUtc`, `StartedAtUtc` null, `SubmittedAtUtc` null,
  `CompletedAtUtc` null, `CompletedByMembershipId` null, `RowVersion`.
  Indexes `(OrgId, Status, CreatedAtUtc)`, `(OrgId, LocationId)`.
- New table `inventory.InventoryCountLines`:
  `LineId` PK, `OrgId`, `CountId`, `ItemId`, `LotId` null, `LocationId`,
  `ExpectedQuantity` decimal(19,4), `CountedQuantity` null, `Variance` null,
  `Unit` nvarchar(16), `Reason` nvarchar(500), `CountedByMembershipId` null,
  `CountedAtUtc` null, `AdjustmentMovementId` null, `RowVersion`.
  Indexes `(OrgId, CountId)`, `(OrgId, CountId, ItemId, LotId)`.
- No stored balance is created. `ExpectedQuantity` is an immutable snapshot;
  approved variances post `StockMovement(Type = Adjust)` rows.

## Migration `M110_InventoryDisposal`

- Additive table `inventory.InventoryDisposals`:
  `DisposalId` PK, `OrgId`, `ItemId`, `LotId` null, `LocationId`,
  `Quantity` decimal(19,4), `Unit` nvarchar(16), `Reason` nvarchar(1000),
  `ProcessReference` nvarchar(100), `Notes` nvarchar(1000), `MovementId` null,
  `OpKey` nvarchar(100) null, `ActorMembershipId`, `CreatedAtUtc`, `RowVersion`.
- Unique filtered `(OrgId, OpKey)`; indexes `(OrgId, LotId, CreatedAtUtc)`,
  `(OrgId, ItemId, LocationId)`.
- Disposal posts a negative `Waste` movement in the existing ledger. No balance
  is stored or directly edited.

## Integrity and ownership

- All tables carry `OrgId`; EF global query filters are configured for every new
  entity, with explicit org checks in stores/services as defense in depth.
- No cross-schema foreign keys were added (ADR-0008). Item, lot, location,
  reservation, case, task, supplier and purchase-order references are Guid
  references validated in application services.
- `Quantity` is decimal; no floating point is used for stock.
- Posted movements remain append-only.
- Enum columns are stored as strings through explicit conversions.

## Legacy and unknown provenance

Existing receipts/movements may carry a free-text `Lot` but no `LotId`. The
migration does not invent internal lots for those rows. They remain visible in
movement history and are reported as legacy/unverified provenance. New receipts
always populate `LotId`.

No opening balance was created for legacy stock. No historical cost, expiry,
supplier or manufacturer data was fabricated.

## Verified database targets

| Database | Environment | Migration | Action |
|---|---|---|---|
| `DentalLabOs_Test_Mp26` | isolated integration test | `M110_InventoryDisposal` | migration applied; full integration suite executed |
| `DentalLabOs_Test_Mp33_E2E` | isolated browser E2E | `M110_InventoryDisposal` | created empty, migrated, E2E executed |
| `DentalLabOs_Dev` | development | `M103_UniqueEmail` | **not modified** |
| any production DB | production | n/a | **never touched** |

No database was dropped, recreated or truncated. The E2E database is a fresh
isolated database, not a copy of production.

## Migration safety notes

- Default values are additive; existing rows read as `None`/`Active`/`General`
  and null optional columns.
- The `LocationType`, `ItemStatus` and `TrackingMode` defaults were corrected
  from empty strings to valid enum names in the generated migration before it
  was applied.
- `--migrate` remains the only supported migration entry point and never seeds
  or reseeds data.
- Rollback would drop Phase 33 tables/columns; this is not recommended after
  operational data exists.
