# Batch 71 Baseline & Governance Inventory

HEAD `bacb410` detached, 106 entries (pre-existing Batch47–70 stack). `:5173` foreign
(untouched), `:5190`/`:5199` free. No commits/push/clean; narrow patches; Dev read-only;
Test via isolated harness. Batch70 (13 docs) + Batch69 (13 docs) reconciled — PDF helper
trio verified intact (`downloadInvoicePdf(line)`, ledger `downloadPdf(row)`, detail
`downloadPdf()`), workbench/notification systems preserved, no overwrites.

## Governance contracts (verified from source)
- **Membership**: invite (users.invite, clinic+roster+ceiling checks) / anonymous accept
  (rate-limited, expiry/replay guards) / revoke pending / suspend|remove|reactivate
  (users.manage, self-change blocked, owner protected, idempotent same-status, token bump).
- **Roles**: create/rename/delete/set-permissions (roles.manage; unknown-perm rejection;
  delete requires zero grants; non-owner cannot grant unheld perms; clinic-ceiling enforced).
- **Leave**: create/submit/approve/reject/cancel (SoD: never own request; overlap conflicts).
- **Audit**: `IAuditReader.QueryAsync(org, action?, from?, to?, page, pageSize)` + `AuditExportService`
  (cap 2000, formula guard, `audit.export` perm). Endpoints: list (`audit.read`) + export.
- **Guards present**: self-modification, owner-protection, non-owner grant limits, ceiling,
  SoD. **Gaps closed this batch**: no suspended-org write gate existed on any of the three
  services — added `EnsureWritableAsync` to all privileged mutations (mirroring saved-view/
  notification precedent); AcceptAsync deliberately ungated (join ≠ org mutation, documented).
- No last-admin guard exists (owner-transfer flow is the protection) — documented, not invented.
- No `platform.admin` effectiveness; `MemberDetails` (Email/Roles/Status/Branch), `RoleDetails`
  (incl. server-computed MemberCount), `InvitationDetails` (State/Expires/ClinicId), `OrgDetails`.

## Build order
Overview page (`/overview`, counts + nav) → member directory (search/filter/paging + remove) →
roles matrix (counts + coverage) → invitations (filters) → leave (filters) → audit (dates +
resources) → org profile card → suspended-gate tests + mocked specs → docs → suite → report.
