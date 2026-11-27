# Domain & Data Model Review (Verified Against Domain + Configurations + Migrations)

Classification: VERIFIED (all statements checked against source in-batch)

- Root: `Organization{OrgId PK==tenantId}`, `Branch` sub-scope (never a boundary). No `TenantId` on Domain entities (platform rows only).
- Identity: `Membership{UserId,OrgId,BranchId?,Status,TokenVersion}`; `MembershipRoleGrant/RolePermission` intentionally OrgId-less (org-checked service paths only); `Invitation{OrgId,ClinicId?}`; `DentistPortalScope{OrgId,ClinicId}` keyed by `MembershipId`, deliberately unfiltered (middleware loads it pre-scope — verified `MembershipScopeMiddleware.cs:77-83`).
- Cases: `Case(+ClinicId/DentistId)` + Line/Revision/Event/Note; production: Task/Checklist/Dependency/Comment/Inspection + Rework via `SourceInspectionId`; design: Approval (immutable, version snapshot) + Pin (≤1/case) + RevisionRequest (terminal states).
- Money: `decimal(19,4)`; snapshots immunize cases against later catalog edits (REQ-CSE-04).
- Inventory/procurement ledger: append-only movements + reservations + PO receipts; receipts never post stock (no double-count by construction + UQ).
- Filtered UQs and IXs per hot path (verified `Configurations/*.cs`): org-scoped uniques, conditional uniques (active tooth/item, live shipment, non-cancelled invoice), `UX_CaseDesignPin_Case` on global CaseId (fine — CaseIds globally unique), `UX_Organization_Name` global (display-label constraint, INFORMATIONAL).
- Migrations: 38 + snapshot, compat 150, additive history (no destructive migration); Test DB extra M44–M59 rows are orphan history for unmapped tables (documented, no runtime effect).
