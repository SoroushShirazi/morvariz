# Phase 32 — Equipment Intelligence Center: database changes

Migration: `20261109101113_M107_EquipmentIntelligence`
Assembly: `src/DentalLab.Infrastructure/Persistence/Migrations`
Schema: `equipment`

## Reused tables

- `equipment.Equipment`
- `equipment.MaintenanceOrders`
- `equipment.Workcells`
- `equipment.WorkcellEquipmentLinks`
- `equipment.EquipmentAssetLinks`
- Inventory, quality, asset and identity tables are unchanged.

## Extended columns

### `equipment.Equipment`

`BranchId`, `Category`, `Manufacturer`, `AssetTag`, `Lifecycle`,
`Criticality`, `CalibrationApplicability`, `CommissionedAtUtc`,
`CommissionedByMembershipId`, `Vendor`, `WarrantyEndDate`,
`RequiresReturnToService`, `UpdatedAtUtc`, `UpdatedByMembershipId`.

Indexes:
- `IX_Equipment_Org_Branch`
- `IX_Equipment_Org_Lifecycle`
- `UX_Equipment_Org_AssetTag` (filtered: `AssetTag IS NOT NULL`)
- existing `UX_Equipment_Org_Serial` retained.

Legacy rows receive safe migration defaults:
- `Lifecycle = 'Registered'` (no commissioning evidence is invented),
- `Criticality = 'Normal'`,
- `CalibrationApplicability = 'NotAssessed'`.

### `equipment.MaintenanceOrders`

`Kind`, `Priority`, `PolicySource`, `AssignedMembershipId`,
`RelatedIncidentId`, `StartedAtUtc`, `CompletedAtUtc`, `WorkPerformed`,
`BlockedReason`, `RequiresReturnToService`, `UpdatedAtUtc`,
`UpdatedByMembershipId`.

- `Status` widened from `nvarchar(16)` to `nvarchar(32)` for
  `AwaitingReturnToService`.
- `Kind` legacy default is `Unspecified`; the product does not relabel legacy
  orders as preventive without a policy source.
- `IX_Maintenance_Org_Assignee` added.

## New tables

| Table | Key / indexes |
|---|---|
| `EquipmentLocationHistory` | PK `HistoryId`; `IX_EquipLocation_Org_Equipment_At` |
| `EquipmentCapabilities` | PK `CapabilityId`; `IX_EquipCapability_Org_Equipment_Operation`, `IX_EquipCapability_Org_Effective`; rowversion |
| `EquipmentIncidents` | PK `IncidentId`; `IX_EquipIncident_Org_Equipment_Reported`, `IX_EquipIncident_Org_Status_Severity`; rowversion |
| `EquipmentDowntimeIntervals` | PK `DowntimeId`; `IX_EquipDowntime_Org_Equipment_Start`, `IX_EquipDowntime_Org_Equipment_End`; rowversion |
| `EquipmentDowntimeAdjustments` | PK `AdjustmentId`; `IX_EquipDowntimeAdj_Org_Downtime_At` |
| `EquipmentCalibrationRecords` | PK `CalibrationId`; `IX_EquipCalibration_Org_Equipment_Performed`, `IX_EquipCalibration_Org_Equipment_Review_Due`; rowversion |
| `EquipmentRestrictions` | PK `RestrictionId`; `IX_EquipRestriction_Org_Equipment_Active`; rowversion |
| `EquipmentReturnToServiceDecisions` | PK `DecisionId`; `IX_EquipRts_Org_Equipment_Decided`; rowversion |
| `EquipmentMaintenanceChecklistItems` | PK `ChecklistItemId`; `IX_EquipChecklist_Org_Order_Sequence`; rowversion |
| `EquipmentMaintenanceParts` | PK `PartUsageId`; `UX_EquipPart_Org_Order_Movement`; `IX_EquipPart_Org_Item`; `Quantity decimal(19,4)` |

No cross-schema FKs were introduced (existing ADR-0008 convention). All
references are Guid values re-checked by the application service.

## Tenant filters

Every new entity has the existing tenant query filter
`OrgId == ITenantScope.CurrentTenantId` in `OperationsDbContext`. Read stores
use `IgnoreQueryFilters()` plus explicit `OrgId` predicates (existing
defense-in-depth convention).

## Database targets verified

| Target | Starting state | Result |
|---|---|---|
| `DentalLabOs_Test_Mp26` | `M106_ProductionScheduling` | `M107` applied successfully; all 12 equipment tables/indexes present |
| `DentalLabOs_Test_Mp32_E2E` | empty test DB | migrated from zero to `M107`; E2E evidence ran against it |
| `DentalLabOs_Dev` | `M103_UniqueEmail` | **not modified** |
| Production databases | unknown/unapproved | **not touched** |

## Upgrade and rollback notes

- The migration is additive except the `MaintenanceOrders.Status` widening.
  Widening a string column is non-destructive.
- Legacy equipment defaults intentionally avoid claiming commissioning or
  calibration compliance. Operators must explicitly commission legacy rows and
  assess calibration applicability.
- No destructive down-migration was executed. The generated `Down` removes only
  Phase 32 columns/tables; it is not part of any production rollback plan
  because data loss would be unacceptable after records exist.
