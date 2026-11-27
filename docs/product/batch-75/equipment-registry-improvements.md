# Batch75 — Equipment Registry Improvements (T1)

## 1. Server-side search (`SearchAsync` + `GET /equipment?q&status&location`)
Before: full unfiltered list, client could not narrow. After: name/serial/
model substring + status enum + location substring, all optional, combined;
q≤100 / location≤200 / unknown status → 422; unfiltered callers keep the
legacy full list. Files: `EquipmentStores.cs` (ports+EF), `EquipmentService`
, `EquipmentEndpoints.cs`. Tests: `Batch75EquipmentTests` (match/miss/combined
+ validation).

## 2. URL-persisted registry filters (eqq/eqstatus/eqloc + Apply/reset)
Share-safe, refresh-safe (Cases/Queue/Desk pattern). Includes status pills
that commit the filter on click, and a device-local saved-views block
(`FilterViews scope=equipment`, per-account localStorage).

## 3. Status counts + overdue pill
Active/OutOfService/Retired counts from the loaded page + overdue count,
clickable into the filtered registry. No invented availability %.

## 4. Creator attribution + audit deep-link
`EquipmentDetails.CreatedByMembershipId` added (additive contract change);
row shows "Registered by <name>" (roster-resolved, ID fallback without
users.read) and an audit link (`/audit?resourceKind=equipment&resourceId=…`,
Batch72 audit filters). No internal data exposed beyond the existing roster.

## 5. Copy-link + CSV export
Section-level copy-link (current filtered URL, clipboard-denied silent),
registry CSV (`equipment-registry.csv`, BOM, `csvCell` formula guard).

## 6. Palette equipment group (see search-and-quick-access doc)
`get()` accepts bare-array lists; equipment group deep-links to the filtered
registry; goFirst covers it.
