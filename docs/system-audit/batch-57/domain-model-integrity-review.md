# Domain Model Integrity Review

Classification: VERIFIED (all entities inventoried with ownership)

Tenant rule: every business entity carries `OrgId` (Domain has NO `TenantId` — platform rows in Infrastructure do). 6 OrgId-less classes are correctly non-tenant by construction: `RefreshToken` (user-scoped hash lookup + membership validity), `MembershipRoleGrant`/`RolePermission` (org-checked service paths only), `SecurityToken`/`OtpChallenge` (pre-auth capability rows), `PriceListItem` (via parent `PriceList` service check).

Lifecycles verified: Organization Active/Suspended/Archived; Membership Active/Suspended/Removed (+`UX_Membership_Active_User_Org`); Case 6 terminal states; Task/Inspection/Ticket/Shipment/PO/Invoice/Leave lifecycles single-owned; assets version-chained + soft-deleted; audit append-only (`UX_Audit_Event`); outbox/job rows with dead-letter terminals. Invariants: one-live-shipment-per-case (filtered UQ), one-active-line-per-tooth-item (filtered UQ), idempotent rework per inspection, exact-version approval snapshots, reservation-linked ledger moves, receipt-movement UQ.

Retention/deletion: `DEL: never physical` (suspend/archive/deactivate/soft-delete throughout); no purge jobs (decision open). No duplicate-domain concepts; no new entities proposed.
