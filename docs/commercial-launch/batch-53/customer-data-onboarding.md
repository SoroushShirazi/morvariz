# Customer Data Onboarding

Classification: VERIFIED (import paths) | DECISION REQUIRED (authorization + provenance) — no imports performed

| Category | Supported format | Required fields | Validation | Ownership mapping | Duplicates | History limits | Errors/rollback |
|---|---|---|---|---|---|---|---|
| Clinics/dentists | UI + CSV (catalog items only for goods) | name (+email for roster match) | email format, roster match for portal | `OrgId` forced server-side | code/UQ conflicts → 409 | none carried | 422 with reasons; delete/deactivate per guards |
| Users | invite flow (no bulk import) | email, roles, clinic scope | ceiling + roster | per-org membership | active-membership conflict → 409 | none | revoke + re-invite |
| Catalog items | CSV import (2MiB/1000/32/2000, RFC-4180 subset) | code, name, category, unit, price | mapping JSON validated | `OrgId` forced | in-file + live `CodeExists` | none | row-level 422; no partial commit ambiguity (validated before write) |
| Open cases | manual intake (no case import) | clinic, lines, tooth/shade | tooth pattern, catalog refs | `OrgId+ClinicId` forced | duplicate-suspicion warnings | prior transitions NOT reconstructed (do not invent) | cancel/revise paths |
| Digital assets | upload (9 types, sniffed) | file bytes + case link | allowlist+size+sniff+SHA | tenant-prefixed keys | SHA duplicate → 409 | version chain from first upload (no backdated versions) | temp deleted on reject; soft-delete |
| Approvals/QC records | manual re-record | asset version, verdict+reason | exact-version binding | org + case link | idempotent rework per inspection | provenance = migration record or nothing (do not claim migrated approvals) | append-only (no edit/delete) |
| Inventory/suppliers | UI create + receipts | item/location/lot, supplier fields | UQ + lot-received checks | `OrgId` forced | OpKey/IdempotencyKey replays | opening balances as `Opening` movements (marked as such) | release/adjust paths |

Rollback: per-object cancel/deactivate/release (no bulk undo); recovery via audit trail. Any actual import needs data-owner authorization + a separate controlled execution plan with synthetic-data rehearsal first.
