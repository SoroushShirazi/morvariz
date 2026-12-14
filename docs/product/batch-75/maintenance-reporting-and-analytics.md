# Batch75 — Maintenance Reporting & Analytics (T10)

## Reports additions (`Reports.tsx`, bounded, no new backend)
- Equipment by status: `ArrayCounts` over the registry array (Active/
  OutOfService/Retired + all), each cell drilling to the filtered registry.
- Maintenance queue by status: `ArrayCounts` over the bounded org queue
  (cap 200) with `queueTruncated` disclosure at the cap; cells drill to the
  filtered queue (`/equipment?qstatus=`).
- Counts are client-grouped from single bounded fetches; unknown statuses
  render through the existing `StatusText` path (no invented labels).

## CSV export
Registry export (`equipment-registry.csv`, BOM, `csvCell` formula guard):
name/model/serial/location/status/reason for the CURRENT filtered view.
Respects the same `equipment.read` gate as the page (client-side export of
already-authorized rows; cap = the unbounded registry list, disclosed in
reporting doc as bounded-by-org).

## Explicitly refused
Predictive failure forecasts, lifespan, efficiency scores, uptime %, SLA
deadlines, calibration/service pricing, warranty terms — no data, no domain
rules, no regulatory basis. No workbench/notification fan-out for maintenance
(no recipient rule; would spam every update to everyone).
