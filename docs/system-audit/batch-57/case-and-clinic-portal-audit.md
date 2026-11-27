# Case & Clinic Portal Audit

Classification: VERIFIED (backend + frontend contracts match)

Case: intake→submit→accept/reject→revise→complete/cancel with snapshots, immutable revisions, blind-404 tenant checks, suite-green (M06 + flow tests + 366 full run). Portal: server-side `PortalClinicId` on every op (no route orgId), ceiling perms, field-redacted DTOs (no price/snapshot/assignee/identity leaks — asserted in tests), dentist-by-email roster resolution, own-clinic notes/files/orders, approve/request-revision against exact versions. Frontend: portal routes + order wizard + file upload UI map 1:1 to these contracts; error shapes (`code`-keyed) and empty states verified in e2e history. Permitted actions are visible and understandable to the correct role; staff cannot reach portal surfaces (403, suite-proven) and vice versa.
