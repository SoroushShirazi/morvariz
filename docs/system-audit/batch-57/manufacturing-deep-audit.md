# Manufacturing Deep Audit

Classification: VERIFIED (manual-status scope, honestly bounded)

`EquipmentService` registry (unique serial per org) + status (Active/OutOfService/Retired with reason) + maintenance orders (Open→Done/Cancelled, overdue derived); `ShipmentService` single-funnel transitions with one-live-per-case UQ; `ProductionService` task↔manufacturing linkage via assignments/notes. No `ManufacturingJob`/`ManufacturingBatch` device tables, no work centers, no G-code/toolpaths/parameters, no machine connectivity — verified absent (not hidden gaps). Output evidence = status trail + handover records + linked assets; QC prerequisites enforced at status level where defined. No invented capacities, calendars, SLAs, or standards. Telemetry/device integration remains EXTERNAL + HARDWARE REQUIRED (correctly unclaimed).
