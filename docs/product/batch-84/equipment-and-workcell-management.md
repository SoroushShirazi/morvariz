# Batch84 — Equipment & Workcell Management

Registry + maintenance orders + asset links existed. Added: recorded-only
`LastCalibrationAt`, `CalibrationDueAt` (explicit, null = unknown),
`CalibrationNote` (≤500, evidence reference) + `RecordCalibration`
endpoint (`equipment.manage`, future-date rejected, retired-equipment
rules reused). No enforcement, no automatic state changes, no
metrology claims, no workcell/capability model (no domain need
demonstrated), no live connectivity (not claimed anywhere).
